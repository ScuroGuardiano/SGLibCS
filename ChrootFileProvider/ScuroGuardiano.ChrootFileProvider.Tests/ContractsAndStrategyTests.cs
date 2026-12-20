// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

public sealed class ContractsAndStrategyTests
{
    public static TheoryData<ChrootRootDirectoryStrategy> Strategies => TestSandbox.BothStrategies();

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Create_WithInvalidRootPath_ThrowsExpectedException(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var regularFile = sandbox.CreateInsideFile("regular.txt");
        var danglingLink = sandbox.CreateRawSymlink(Path.Combine(sandbox.BaseDir, "dangling_root"), "nowhere");
        var loopLink = sandbox.CreateRawSymlink(Path.Combine(sandbox.BaseDir, "loop_root"), Path.Combine(sandbox.BaseDir, "loop_root"));

        Assert.Throws<ArgumentNullException>(() => TestSandbox.CreateProvider(null!, strategy));
        Assert.Throws<ArgumentException>(() => TestSandbox.CreateProvider("", strategy));
        Assert.Throws<ArgumentException>(() => TestSandbox.CreateProvider("/tmp\0evil", strategy));

        Assert.Throws<FileNotFoundException>(() => TestSandbox.CreateProvider(Path.Combine(sandbox.BaseDir, "missing_dir"), strategy));
        Assert.Throws<DirectoryNotFoundException>(() => TestSandbox.CreateProvider(regularFile, strategy));
        Assert.ThrowsAny<IOException>(() => TestSandbox.CreateProvider(danglingLink, strategy));
        Assert.Throws<FileNotFoundException>(() => TestSandbox.CreateProvider(danglingLink, strategy, o => o.AllowSymlinkForRootDirectory = true));
        Assert.ThrowsAny<IOException>(() => TestSandbox.CreateProvider(loopLink, strategy));
        Assert.Throws<IOException>(() => TestSandbox.CreateProvider(loopLink, strategy, o => o.AllowSymlinkForRootDirectory = true));
        Assert.Throws<PathTooLongException>(() => TestSandbox.CreateProvider(Path.Combine(sandbox.BaseDir, new string('a', 5000)), strategy));
    }

    [Fact]
    public void Create_WithInvalidStrategyEnum_ThrowsArgumentOutOfRangeException()
    {
        using var sandbox = new TestSandbox();
        Assert.Throws<ArgumentOutOfRangeException>(() => TestSandbox.CreateProvider(sandbox.RootDir, (ChrootRootDirectoryStrategy)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestSandbox.CreateProvider(sandbox.RootDir, (ChrootRootDirectoryStrategy)(-1)));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Create_WithRelativeRootPath_WorksCorrectly(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("rel_test.txt", "RELATIVE_ROOT_OK");

        var relativePath = Path.GetRelativePath(Environment.CurrentDirectory, sandbox.RootDir);
        using var provider = TestSandbox.CreateProvider(relativePath, strategy);

        var info = provider.GetFileInfo("rel_test.txt");
        Assert.True(info.Exists);
        Assert.Equal("RELATIVE_ROOT_OK", TestSandbox.ReadAllText(info));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Create_WithUnicodeAndSpecialCharsInRootPath_WorksCorrectly(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var weirdRoot = Path.Combine(sandbox.BaseDir, "zażółć gęślą #1 %20 'root' 🚀");
        Directory.CreateDirectory(weirdRoot);
        File.WriteAllText(Path.Combine(weirdRoot, "hello.txt"), "WEIRD_ROOT_OK");

        using var provider = TestSandbox.CreateProvider(weirdRoot, strategy);

        var info = provider.GetFileInfo("hello.txt");
        Assert.True(info.Exists);
        Assert.Equal("WEIRD_ROOT_OK", TestSandbox.ReadAllText(info));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void IFileProviderContract_UnsupportedAndWatchMethods(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        Assert.Throws<NotSupportedException>(() => provider.GetDirectoryContents(""));
        Assert.Throws<NotSupportedException>(() => provider.GetDirectoryContents("/"));

        var token = provider.Watch("**/*");
        Assert.Same(NullChangeToken.Singleton, token);
        Assert.False(token.HasChanged);
        Assert.False(token.ActiveChangeCallbacks);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void IFileInfoContract_PropertiesAndStreamSemantics(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var content = "Hello ChrootFileProvider! 🚀 Zażółć gęślą jaźń.";
        var bytes = Encoding.UTF8.GetBytes(content);
        sandbox.CreateInsideBinaryFile("sub/dir/test.txt", bytes);
        sandbox.CreateInsideBinaryFile("empty.bin", []);
        sandbox.CreateInsideSymlink("sym.txt", "sub/dir/test.txt");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        // Regular nested file
        var info = provider.GetFileInfo("/sub/dir/test.txt");
        Assert.True(info.Exists);
        Assert.False(info.IsDirectory);
        Assert.Null(info.PhysicalPath);
        Assert.Equal("test.txt", info.Name);
        Assert.Equal(bytes.Length, info.Length);
        Assert.Equal(TimeSpan.Zero, info.LastModified.Offset);
        Assert.InRange(info.LastModified, DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddMinutes(2));

        // Multiple independent streams on same IFileInfo
        using (var s1 = info.CreateReadStream())
        using (var s2 = info.CreateReadStream())
        {
            Assert.True(s1.CanRead);
            Assert.False(s1.CanWrite);
            Assert.True(s1.CanSeek);
            Assert.Equal(bytes.Length, s1.Length);
            Assert.Throws<NotSupportedException>(() => s1.WriteByte(0x41));

            var buf1 = new byte[bytes.Length];
            var buf2 = new byte[bytes.Length];
            s1.ReadExactly(buf1);
            s2.ReadExactly(buf2);
            Assert.Equal(bytes, buf1);
            Assert.Equal(bytes, buf2);

            // Seek back to start
            s1.Seek(0, SeekOrigin.Begin);
            Assert.Equal(bytes[0], s1.ReadByte());
        }

        // Fresh stream: Seek(4) BEFORE any Read() (regression test for O_NONBLOCK -> SafeFileHandle.IsAsync bug,
        // which breaks HTTP Range / 206 Partial Content requests!)
        using (var sSeek = info.CreateReadStream())
        {
            Assert.Equal(4, sSeek.Seek(4, SeekOrigin.Begin));
            var slice = new byte[5];
            sSeek.ReadExactly(slice);
            Assert.Equal(bytes.AsSpan(4, 5).ToArray(), slice);
        }

        // Empty 0-byte file
        var empty = provider.GetFileInfo("empty.bin");
        Assert.True(empty.Exists);
        Assert.Equal(0, empty.Length);
        using (var es = empty.CreateReadStream())
        {
            Assert.Equal(-1, es.ReadByte());
        }

        // Name extraction for various subpath styles
        Assert.Equal("test.txt", provider.GetFileInfo("sub/dir/test.txt").Name);
        Assert.Equal("test.txt", provider.GetFileInfo("///sub//dir/./test.txt").Name);
        Assert.Equal("test.txt", provider.GetFileInfo("../../../sub/dir/test.txt").Name);
        Assert.Equal("sym.txt", provider.GetFileInfo("sym.txt").Name);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task LargeAndSparseFiles_LengthAndAsyncStreamReadAreAccurate(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();

        // 2 MiB binary file with deterministic pattern
        var payload = new byte[2 * 1024 * 1024];
        new Random(42).NextBytes(payload);
        sandbox.CreateInsideBinaryFile("large.bin", payload);

        // 100 MiB sparse file (uses almost zero disk blocks)
        var sparsePath = Path.Combine(sandbox.RootDir, "sparse.bin");
        using (var fs = File.Create(sparsePath))
        {
            fs.SetLength(100L * 1024 * 1024);
        }

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        var largeInfo = provider.GetFileInfo("large.bin");
        Assert.True(largeInfo.Exists);
        Assert.Equal(payload.Length, largeInfo.Length);

        await using (var stream = largeInfo.CreateReadStream())
        using (var ms = new MemoryStream())
        {
            await stream.CopyToAsync(ms, TestContext.Current.CancellationToken);
            Assert.Equal(payload, ms.ToArray());
        }

        var sparseInfo = provider.GetFileInfo("sparse.bin");
        Assert.True(sparseInfo.Exists);
        Assert.Equal(100L * 1024 * 1024, sparseInfo.Length);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void SpecialValidLinuxFilenames_AreResolvedAndReadable(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        string[] validNames =
        [
            "hello world.txt",
            " leading_space.txt",
            "trailing_space.txt ",
            "zażółć_gęślą_jaźń.txt",
            "日本語ファイル.txt",
            "🔥🚀.txt",
            "a#b?c%20d&e=f.txt",
            "quotes'and\"double.txt",
            "semi;colon$var.txt",
            @"literal\backslash.txt",
            ".hidden",
            "..double_dot_prefix",
            "...triple_dots",
            "line\nbreak.txt",
            "tab\tname.txt",
            new string('a', 255) // Exact NAME_MAX on ext4/tmpfs
        ];

        foreach (var name in validNames)
        {
            sandbox.CreateInsideFile(name, $"CONTENT_OF_{name}");
        }

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.ExcludeDotPrefixed = false);

        foreach (var name in validNames)
        {
            var info = provider.GetFileInfo(name);
            Assert.True(info.Exists, $"Valid Linux filename '{name}' should be found!");
            Assert.Equal(name, info.Name);
            Assert.Equal($"CONTENT_OF_{name}", TestSandbox.ReadAllText(info));
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void PermissionsEdgeCases_ExecuteOnlyDirAndUnreadableFileAndLockedRoot(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();

        // Execute-only (0111) directory: cannot list, CAN traverse to known file
        var execOnlyDir = sandbox.CreateInsideDirectory("exec_only");
        sandbox.CreateInsideFile("exec_only/known.txt", "TRAVERSED_OK");
        sandbox.Chmod(execOnlyDir, 0x49); // 0111

        // Unreadable regular file (0000): O_PATH succeeds on GetFileInfo, O_RDONLY fails on CreateReadStream
        var unreadableFile = sandbox.CreateInsideFile("noperm.txt", "CANNOT_READ");
        sandbox.Chmod(unreadableFile, 0);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        var knownInfo = provider.GetFileInfo("exec_only/known.txt");
        Assert.True(knownInfo.Exists);
        Assert.Equal("TRAVERSED_OK", TestSandbox.ReadAllText(knownInfo));

        var noPermInfo = provider.GetFileInfo("noperm.txt");
        Assert.True(noPermInfo.Exists);
        Assert.Throws<UnauthorizedAccessException>(() => noPermInfo.CreateReadStream());

        // Locked root directory (chmod 0000): O_PATH opens dir, GetFileInfo gets EACCES -> NotFoundFileInfo
        var lockedRoot = Path.Combine(sandbox.BaseDir, "locked_root");
        Directory.CreateDirectory(lockedRoot);
        File.WriteAllText(Path.Combine(lockedRoot, "a.txt"), "LOCKED");
        sandbox.Chmod(lockedRoot, 0);

        using var lockedProvider = TestSandbox.CreateProvider(lockedRoot, strategy);
        var info = lockedProvider.GetFileInfo("a.txt");
        Assert.IsType<NotFoundFileInfo>(info);
        Assert.False(info.Exists);
    }

    [Fact]
    public void Strategy_RootRenamedAndRecreated_DiffersBetweenPerOperationAndPerInstance()
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("version.txt", "OLD_VERSION");

        using var perOp = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveAtOperation);
        using var perInstance = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveOncePerInstance);

        Assert.Equal("OLD_VERSION", TestSandbox.ReadAllText(perOp.GetFileInfo("version.txt")));
        Assert.Equal("OLD_VERSION", TestSandbox.ReadAllText(perInstance.GetFileInfo("version.txt")));

        // Rename root -> root.old and recreate root with new content
        var oldRoot = Path.Combine(sandbox.BaseDir, "root.old");
        Directory.Move(sandbox.RootDir, oldRoot);
        Directory.CreateDirectory(sandbox.RootDir);
        File.WriteAllText(Path.Combine(sandbox.RootDir, "version.txt"), "NEW_VERSION");

        Assert.Equal("NEW_VERSION", TestSandbox.ReadAllText(perOp.GetFileInfo("version.txt")));
        Assert.Equal("OLD_VERSION", TestSandbox.ReadAllText(perInstance.GetFileInfo("version.txt")));
    }

    [Fact]
    public void Strategy_ResolveAtOperation_RootDeletedOrReplacedWithFile_ReturnsNotFoundOnGetFileInfo()
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("file.txt", "HELLO");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveAtOperation);
        var fetchedBeforeDelete = provider.GetFileInfo("file.txt");

        // Delete root directory
        Directory.Delete(sandbox.RootDir, recursive: true);

        Assert.IsType<NotFoundFileInfo>(provider.GetFileInfo("file.txt"));
        Assert.Throws<FileNotFoundException>(() => fetchedBeforeDelete.CreateReadStream());

        // Replace root directory with a regular file (ENOTDIR)
        File.WriteAllText(sandbox.RootDir, "I AM A FILE NOT A DIR");
        Assert.IsType<NotFoundFileInfo>(provider.GetFileInfo("file.txt"));
        Assert.Throws<DirectoryNotFoundException>(() => fetchedBeforeDelete.CreateReadStream());
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Dispose_IsIdempotent(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        provider.Dispose();
        provider.Dispose();
        provider.Dispose();
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void AfterDispose_GetFileInfoThrowsObjectDisposedExceptionConsistently(ChrootRootDirectoryStrategy strategy)
    {
        // Contract consistency check:
        // ResolveOncePerInstance throws ObjectDisposedException on valid paths after Dispose()
        // (but returns NotFoundFileInfo on invalid paths like ""!),
        // while ResolveAtOperation's Dispose() is a no-op and continues serving files after Dispose()!
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("a.txt", "HELLO");

        var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        provider.Dispose();

        Assert.Throws<ObjectDisposedException>(() => provider.GetFileInfo("a.txt"));
        Assert.Throws<ObjectDisposedException>(() => provider.GetFileInfo(""));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void LastModified_PreservesSubSecondPrecision(ChrootRootDirectoryStrategy strategy)
    {
        // Contract check vs PhysicalFileProvider:
        // NativeExtensions.ToDateTimeOffset() ignores ts.tv_nsec and truncates to whole seconds.
        using var sandbox = new TestSandbox();
        var file = sandbox.CreateInsideFile("subsec.txt", "SUBSEC");
        const long Sec = 1_700_000_000L;
        const long Nsec = 500_000_000L; // 0.5 seconds
        TestSandbox.SetMtime(file, Sec, Nsec);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var info = provider.GetFileInfo("subsec.txt");

        var expected = DateTimeOffset.FromUnixTimeSeconds(Sec).AddTicks(Nsec / 100);
        Assert.Equal(expected, info.LastModified);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Create_WithTrailingSlashesAndDotSegmentsInRootPath_WorksCorrectly(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ok.txt", "NORMALIZED_OK");

        string[] rootVariants =
        [
            sandbox.RootDir + "/",
            sandbox.RootDir + "///",
            Path.Combine(sandbox.RootDir, "."),
            Path.Combine(sandbox.RootDir, "..", "root")
        ];

        foreach (var root in rootVariants)
        {
            using var provider = TestSandbox.CreateProvider(root, strategy);
            var info = provider.GetFileInfo("ok.txt");
            Assert.True(info.Exists);
            Assert.Equal("NORMALIZED_OK", TestSandbox.ReadAllText(info));
        }
    }

    [Fact]
    public void Strategy_ResolveAtOperation_RootReplacedWithSymlinkLoop_ReturnsNotFoundOrThrowsIoException()
    {
        // Note: SafeFileHandle.Open(..., throwOnNotFound: false) suppresses ENOENT and ENOTDIR,
        // but NOT ELOOP when rootDir is replaced with a symlink loop.
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("file.txt", "HELLO");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveAtOperation);

        Directory.Delete(sandbox.RootDir, recursive: true);
        sandbox.CreateRawSymlink(sandbox.RootDir, sandbox.RootDir);

        var info = provider.GetFileInfo("file.txt");
        Assert.IsType<NotFoundFileInfo>(info);
    }
}
