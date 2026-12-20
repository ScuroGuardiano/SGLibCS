using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.ChrootFileProvider.Internal;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// Linux-only file provider that uses `openat2` syscall to force path traversal protection at the kernel level!
/// <remarks>
/// <para>
/// Currently only <see cref="IFileProvider.GetFileInfo"/> is implemented, so it will only work in <c>.UseStaticFiles</c> middleware.
/// </para>
/// <para>
/// Maybe in future version <see cref="IFileProvider.GetDirectoryContents"/> will be implemented.
/// There are no plans to implement <see cref="IFileProvider.Watch"/> at all.
/// </para>
/// </remarks>
/// </summary>
public closed class ChrootFileProvider : IFileProvider, IDisposable
{
    /// <summary>
    /// Creates <see cref="ChrootFileProvider"/> with default options
    /// </summary>
    /// <param name="rootDirectory">File system path to directory that shall be root of this file provider</param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"><c>rootDirectory</c> is null</exception>
    public static ChrootFileProvider Create(string rootDirectory)
        => Create(rootDirectory, ReadonlyOptions.Default);

    /// <summary>
    /// Creates <see cref="ChrootFileProvider"/> with provided root directory path and options
    /// </summary>
    /// <param name="rootDirectory">File system path to directory that shall be root of this file provider</param>
    /// <param name="options"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"><c>rootDirectory</c> or <c>options</c> are null</exception>
    public static ChrootFileProvider Create(string rootDirectory, ChrootFileProviderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Create(rootDirectory, new ReadonlyOptions(options));
    }

    private static ChrootFileProvider Create(string rootDirectory, ReadonlyOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(rootDirectory);
        var fileOpener = new TinCanOpener(options.RetriesOnEgain, options.DelayBetweenRetries);

        return options.Strategy switch
        {
            ChrootRootDirectoryStrategy.ResolveAtOperation
                => new ChrootFileProviderDirFdLifetimePerOperation(rootDirectory, options, fileOpener),

            ChrootRootDirectoryStrategy.ResolveOncePerInstance
                => new ChrootFileProviderDirFdLifetimePerInstance(rootDirectory, options, fileOpener),

            _ => throw new ArgumentOutOfRangeException(nameof(options.Strategy), options.Strategy, null)
        };
    }

    private protected ChrootFileProvider(ReadonlyOptions options, TinCanOpener fileOpener)
    {
        Options = options;
        FileOpener = fileOpener;
    }

    /// <summary>
    /// Not supported.
    /// </summary>
    /// <param name="subpath"></param>
    /// <returns>Plot twist: does not return</returns>
    /// <exception cref="NotSupportedException">Not supported</exception>
    [DoesNotReturn]
    public IDirectoryContents GetDirectoryContents(string subpath) => throw new NotSupportedException();

    /// <inheritdoc/>
    public abstract IFileInfo GetFileInfo(string subpath);

    /// <summary>
    /// Not supported.
    /// </summary>
    /// <param name="filter"></param>
    /// <returns><see cref="NullChangeToken.Singleton"/></returns>
    public IChangeToken Watch(string filter)
    {
        return NullChangeToken.Singleton;
    }

    /// <inheritdoc/>
    public abstract void Dispose();

    private protected ReadonlyOptions Options { get; }
    private protected TinCanOpener FileOpener { get; }

    private IFileInfo HandleError(int errorCode, string subpath)
    {
        // Clanker (Claude) wrote wrapper for a libc in a way that FUCKS ME IN THE ASS
        // and I can't use it in a switch statement or expression in a normal way
        // Thanks fucking clankers, my god
        // TODO: fix this shit after clanker makes changes in LibC wrapper

        if (errorCode == ENOENT || errorCode == ENOTDIR || errorCode == EACCES || errorCode == EPERM)
        {
            return new NotFoundFileInfo(subpath);
        }

        if (errorCode == ENAMETOOLONG)
        {
            // Alright, here we also return not found file info, the reason is that this method will
            // be used against user input. On any invalid path sent by them we want always to return
            // them 404.
            return new NotFoundFileInfo(subpath);
        }

        if (errorCode == ENXIO || errorCode == ELOOP || errorCode == EXDEV)
        {
            // File at given path was either device, magic link or looped symbolic link
            return new NotFoundFileInfo(subpath);
        }

        if (Options.ReturnNotFoundAfterFailedEgainRetries && errorCode == EAGAIN)
        {
            return new NotFoundFileInfo(subpath);
        }

        ErrnoToException.ThrowErrnoException(errorCode);
        throw new UnreachableException();
    }

    private protected bool ValidateSubpathAndConvertToNullTerminatedByteArray(string subpath, [NotNullWhen(true)] out byte[]? subpathBytes)
    {
        // This method does 2 things - performance reason
        // In this way I need only to call .GetByteCount once in a chain
        // and I can check if path exceeds back segment limit on utf8 byte path
        // which could be more efficient

        const int maxFilePathLength = 4095; // <- without null terminator, so 4095 for path itself
        subpathBytes = null;

        if (string.IsNullOrEmpty(subpath) || subpath.Contains('\0') || subpath.Length > maxFilePathLength)
        {
            return false;
        }

        var utf8ByteCount = Encoding.UTF8.GetByteCount(subpath);
        if (utf8ByteCount > maxFilePathLength)
        {
            return false;
        }

        subpathBytes = new byte[utf8ByteCount + 1];
        var encoded = Encoding.UTF8.GetBytes(subpath, subpathBytes);
        subpathBytes[encoded] = 0;
        if (
            ExceedsBackSegmentsLimit(subpathBytes.AsSpan(0, encoded))
            || AnySegmentDotPrefixed(subpathBytes.AsSpan(0, encoded))
        )
        {
            subpathBytes = null;
            return false;
        }
        return true;
    }

    private bool ExceedsBackSegmentsLimit(ReadOnlySpan<byte> subpath)
    {
        if (Options.MaxDirectoryUpSegments < 0)
        {
            return false;
        }

        const byte pathSeparator = (byte)'/';
        using var subpathEnumerator = subpath.Split(pathSeparator);
        int c = 0;
        foreach (var segmentRange in subpathEnumerator)
        {
            var segment = subpath[segmentRange];
            c += segment.SequenceEqual(".."u8) ? 1 : 0;
            if (c > Options.MaxDirectoryUpSegments)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// This method assumes subpath has already been validated against invalid character (`\0`)
    /// </summary>
    private bool AnySegmentDotPrefixed(ReadOnlySpan<byte> subpath)
    {
        if (!Options.ExcludeDotPrefixed)
        {
            return false;
        }

        const byte pathSeparator = (byte)'/';
        const byte dot = (byte)'.';

        using var subpathEnumerator = subpath.Split(pathSeparator);

        foreach (var segmentRange in subpathEnumerator)
        {
            var segment = subpath[segmentRange];
            if (!segment.StartsWith(dot))
            {
                continue;
            }

            switch (segment.Length)
            {
                case 1: // `.` -> current dir, legit
                case 2 when segment[1] == dot: continue; // `..` -> updir, legit
                default: return true; // Starts with `.` and continues with legit file path characters
            }
        }

        return false;
    }

    private protected IFileInfo GetFileInfoCore(SafeFileHandle rootDirHandle, string subpath, byte[] subpathBytes)
    {
        int fileFd = FileOpener.UnsafeOpenAt2(rootDirHandle, subpathBytes, Options.CreateOpenHowForFileInfo());

        try
        {
            if (fileFd < 0)
            {
                return HandleError(-fileFd, subpath);
            }

            unsafe
            {
                byte zero = 0; // empty path xd
                statx fileStats = new statx();
                var ret = statx(fileFd, &zero, AT_EMPTY_PATH, STATX_TYPE | STATX_MTIME | STATX_SIZE, &fileStats);

                var error = errno; // next function call can change errno

                if (ret < 0)
                {
                    return HandleError(error, subpath);
                }

                if ((fileStats.stx_mode & S_IFMT) != S_IFREG)
                {
                    return new NotFoundFileInfo(subpath);
                }

                return CreateFileInfoCore(subpath, subpathBytes, ref fileStats);
            }
        }
        finally
        {
            if (fileFd >= 0)
            {
                close(fileFd);
            }
        }
    }

    private protected abstract IFileInfo CreateFileInfoCore(string subPath, byte[] subpathBytes, ref readonly statx fileStats);

    private protected string ValidateAndNormalizeRootPath(string rootPath)
    {
        // In theory empty path should point to PWD buuut developer can just pass '.'
        if (string.IsNullOrEmpty(rootPath) || rootPath.Contains('\0'))
        {
            throw new ArgumentException("Path is invalid", nameof(rootPath));
        }

        return Path.GetFullPath(rootPath);
    }
}
