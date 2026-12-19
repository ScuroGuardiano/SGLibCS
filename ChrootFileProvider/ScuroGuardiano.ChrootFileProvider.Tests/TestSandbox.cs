// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.FileProviders;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

internal sealed class TestSandbox : IDisposable
{
    public const string OutsideCanaryContent = "TOP_SECRET_OUTSIDE_CANARY_DO_NOT_LEAK_9f8e7d6c";
    public const string SiblingCanaryContent = "TOP_SECRET_SIBLING_PREFIX_CANARY_1a2b3c4d";
    public const string InsideDefaultContent = "SAFE_INSIDE_CONTENT_hello_world";

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly List<string> _restrictedPaths = [];
    private readonly List<Socket> _sockets = [];

    public string BaseDir { get; }
    public string RootDir { get; }
    public string OutsideSecretFile { get; }
    public string SiblingPrefixDir { get; }
    public string SiblingSecretFile { get; }

    public TestSandbox()
    {
        BaseDir = Path.Combine(Path.GetTempPath(), $"chroot-fp-test-{Guid.NewGuid():N}");
        RootDir = Path.Combine(BaseDir, "root");
        SiblingPrefixDir = Path.Combine(BaseDir, "root_secret");

        Directory.CreateDirectory(RootDir);
        Directory.CreateDirectory(SiblingPrefixDir);

        OutsideSecretFile = Path.Combine(BaseDir, "secret.txt");
        File.WriteAllText(OutsideSecretFile, OutsideCanaryContent, Utf8NoBom);

        SiblingSecretFile = Path.Combine(SiblingPrefixDir, "flag.txt");
        File.WriteAllText(SiblingSecretFile, SiblingCanaryContent, Utf8NoBom);
    }

    public string CreateInsideFile(string relativePath, string content = InsideDefaultContent)
    {
        var fullPath = Path.Combine(RootDir, relativePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(fullPath, content, Utf8NoBom);
        return fullPath;
    }

    public static void ForceDeleteEntry(string fullPath)
    {
        var pathBytes = ToNullTerminatedUtf8(fullPath);
        unsafe
        {
            fixed (byte* ptr = pathBytes)
            {
                if (unlink(ptr) != 0)
                {
                    _ = rmdir(ptr);
                }
            }
        }
    }

    public string CreateInsideBinaryFile(string relativePath, byte[] bytes)
    {
        var fullPath = Path.Combine(RootDir, relativePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllBytes(fullPath, bytes);
        return fullPath;
    }

    public string CreateInsideDirectory(string relativePath)
    {
        var fullPath = Path.Combine(RootDir, relativePath);
        Directory.CreateDirectory(fullPath);
        return fullPath;
    }

    public string CreateRawSymlink(string linkFullPath, string target)
    {
        var dir = Path.GetDirectoryName(linkFullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var targetBytes = ToNullTerminatedUtf8(target);
        var linkBytes = ToNullTerminatedUtf8(linkFullPath);

        unsafe
        {
            fixed (byte* tPtr = targetBytes)
            fixed (byte* lPtr = linkBytes)
            {
                if (symlink(tPtr, lPtr) != 0)
                {
                    throw new IOException($"symlink({target} -> {linkFullPath}) failed with errno {errno}");
                }
            }
        }

        return linkFullPath;
    }

    public string CreateInsideSymlink(string relativeLinkPath, string rawTarget)
        => CreateRawSymlink(Path.Combine(RootDir, relativeLinkPath), rawTarget);

    public string CreateInsideFifo(string relativePath)
    {
        var fullPath = Path.Combine(RootDir, relativePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var pathBytes = ToNullTerminatedUtf8(fullPath);
        unsafe
        {
            fixed (byte* ptr = pathBytes)
            {
                if (mkfifo(ptr, 0x1B6) != 0) // 0666
                {
                    throw new IOException($"mkfifo({fullPath}) failed with errno {errno}");
                }
            }
        }

        return fullPath;
    }

    public string CreateInsideUnixSocket(string relativePath)
    {
        var fullPath = Path.Combine(RootDir, relativePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Bind(new UnixDomainSocketEndPoint(fullPath));
        socket.Listen(1);
        _sockets.Add(socket);
        return fullPath;
    }

    public void Chmod(string fullPath, uint mode)
    {
        _restrictedPaths.Add(fullPath);
        var pathBytes = ToNullTerminatedUtf8(fullPath);
        unsafe
        {
            fixed (byte* ptr = pathBytes)
            {
                if (chmod(ptr, (mode_t)mode) != 0)
                {
                    throw new IOException($"chmod({fullPath}, 0x{mode:X}) failed with errno {errno}");
                }
            }
        }
    }

    public static void SetMtime(string fullPath, long tvSec, long tvNsec)
    {
        var pathBytes = ToNullTerminatedUtf8(fullPath);
        unsafe
        {
            timespec* ts = stackalloc timespec[2];
            ts[0].tv_sec = tvSec;
            ts[0].tv_nsec = (long_t)tvNsec;
            ts[1].tv_sec = tvSec;
            ts[1].tv_nsec = (long_t)tvNsec;

            fixed (byte* ptr = pathBytes)
            {
                if (utimensat(AT_FDCWD, ptr, ts, 0) != 0)
                {
                    throw new IOException($"utimensat({fullPath}, {tvSec}, {tvNsec}) failed with errno {errno}");
                }
            }
        }
    }

    public static string ReadAllText(IFileInfo fileInfo)
    {
        using var stream = fileInfo.CreateReadStream();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static int CountOpenFileDescriptors()
    {
        return Directory.GetFileSystemEntries("/proc/self/fd").Length;
    }

    public static byte[] ToNullTerminatedUtf8(string value)
    {
        var bytes = new byte[Encoding.UTF8.GetByteCount(value) + 1];
        var written = Encoding.UTF8.GetBytes(value, bytes);
        bytes[written] = 0;
        return bytes;
    }

    public static ChrootFileProvider CreateProvider(
        string rootDir,
        ChrootRootDirectoryStrategy strategy,
        Action<ChrootFileProviderOptions>? configure = null)
    {
        var options = new ChrootFileProviderOptions
        {
            Strategy = strategy
        };
        configure?.Invoke(options);
        return ChrootFileProvider.Create(rootDir, options);
    }

    public static TheoryData<ChrootRootDirectoryStrategy> BothStrategies() =>
    [
        ChrootRootDirectoryStrategy.ResolveAtOperation,
        ChrootRootDirectoryStrategy.ResolveOncePerInstance
    ];

    public void Dispose()
    {
        foreach (var socket in _sockets)
        {
            try
            {
                socket.Dispose();
            }
            catch
            {
                // Best-effort cleanup
            }
        }

        // Restore permissions in reverse order so nested paths can be removed cleanly
        for (int i = _restrictedPaths.Count - 1; i >= 0; i--)
        {
            var path = _restrictedPaths[i];
            var pathBytes = ToNullTerminatedUtf8(path);
            unsafe
            {
                fixed (byte* ptr = pathBytes)
                {
                    _ = chmod(ptr, 0x1FF); // 0777
                }
            }
        }

        try
        {
            if (Directory.Exists(BaseDir))
            {
                Directory.Delete(BaseDir, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup
        }
    }
}
