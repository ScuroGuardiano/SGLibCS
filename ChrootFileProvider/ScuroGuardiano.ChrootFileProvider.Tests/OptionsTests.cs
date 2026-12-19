// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Collections.Concurrent;
using Microsoft.Extensions.FileProviders;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

public sealed class OptionsTests
{
    public static TheoryData<ChrootRootDirectoryStrategy> Strategies => TestSandbox.BothStrategies();

    [Fact]
    public void Create_WithDefaultOverload_Works()
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("hello.txt", "DEFAULT_OVERLOAD_OK");

        using var provider = ChrootFileProvider.Create(sandbox.RootDir);
        var info = provider.GetFileInfo("hello.txt");

        Assert.True(info.Exists);
        Assert.Equal("DEFAULT_OVERLOAD_OK", TestSandbox.ReadAllText(info));
    }

    [Fact]
    public void Create_WithNullArguments_ThrowsArgumentNullException()
    {
        using var sandbox = new TestSandbox();
        Assert.Throws<ArgumentNullException>(() => ChrootFileProvider.Create(null!));
        Assert.Throws<ArgumentNullException>(() => ChrootFileProvider.Create(sandbox.RootDir, null!));
        Assert.Throws<ArgumentNullException>(() => ChrootFileProvider.Create(null!, new ChrootFileProviderOptions()));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Create_WithNegativeDelayBetweenRetries_ThrowsArgumentOutOfRangeException(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();

        // TimeSpan.FromMilliseconds(-1) is Timeout.InfiniteTimeSpan -> would hang Thread.Sleep forever on EAGAIN!
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.DelayBetweenRetries = TimeSpan.FromMilliseconds(-1)));

        // TimeSpan.FromMilliseconds(-5) -> would throw ArgumentOutOfRangeException inside Thread.Sleep during GetFileInfo!
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.DelayBetweenRetries = TimeSpan.FromMilliseconds(-5)));

        // > 1 second is also rejected as unreasonable
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.DelayBetweenRetries = TimeSpan.FromSeconds(2)));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Create_WithNegativeRetriesOnEagain_ThrowsArgumentOutOfRangeException(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.RetriesOnEagain = -1));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void MutatingOptionsAfterCreate_DoesNotAffectProvider(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("sub/target.txt", "TARGET");
        sandbox.CreateInsideSymlink("link.txt", "sub/target.txt");

        var options = new ChrootFileProviderOptions
        {
            Strategy = strategy,
            ResolveNoSymlinks = false,
            MaxDirectoryUpSegments = 8
        };

        using var provider = ChrootFileProvider.Create(sandbox.RootDir, options);

        // Mutate original options object after Create()
        options.ResolveNoSymlinks = true;
        options.MaxDirectoryUpSegments = 0;

        Assert.True(provider.GetFileInfo("link.txt").Exists);
        Assert.True(provider.GetFileInfo("sub/../sub/target.txt").Exists);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void AllowSymlinkForRootDirectory_FalseByDefault_RejectsSymlinkRoot(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ok.txt", "OK");
        var rootSymlink = sandbox.CreateRawSymlink(Path.Combine(sandbox.BaseDir, "root_sym"), sandbox.RootDir);

        // Linux openat2(O_DIRECTORY | O_NOFOLLOW) on a symlink returns ENOTDIR -> DirectoryNotFoundException
        Assert.ThrowsAny<IOException>(() =>
            TestSandbox.CreateProvider(rootSymlink, strategy, o => o.AllowSymlinkForRootDirectory = false));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ResolveNoSymlinks_True_BlocksEvenValidInternalSymlinks(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("sub/target.txt", "TARGET");
        sandbox.CreateInsideSymlink("file_link.txt", "sub/target.txt");
        sandbox.CreateInsideSymlink("dir_link", "sub");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.ResolveNoSymlinks = true);

        Assert.True(provider.GetFileInfo("sub/target.txt").Exists);
        Assert.IsType<NotFoundFileInfo>(provider.GetFileInfo("file_link.txt"));
        Assert.IsType<NotFoundFileInfo>(provider.GetFileInfo("dir_link/target.txt"));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void DisallowCrossMounts_False_AllowsCrossingIntoProcWhileStillBlockingMagicLinks(ChrootRootDirectoryStrategy strategy)
    {
        using var provider = TestSandbox.CreateProvider("/", strategy, o => o.DisallowCrossMounts = false);

        // Crossing into /proc mount should now succeed for a regular proc file
        var procVersion = provider.GetFileInfo("proc/version");
        Assert.True(procVersion.Exists);

        // Magic links MUST STILL be blocked by RESOLVE_NO_MAGICLINKS!
        Assert.IsType<NotFoundFileInfo>(provider.GetFileInfo("proc/self/root/etc/passwd"));
        Assert.IsType<NotFoundFileInfo>(provider.GetFileInfo("proc/self/exe"));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void MaxDirectoryUpSegments_EnforcesLimitIncludingTrailingDotDot(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("a/b/c/d/file.txt", "OK");

        // Limit = 1: one ".." allowed, two ".." rejected
        using var limitOne = TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.MaxDirectoryUpSegments = 1);
        Assert.True(limitOne.GetFileInfo("a/../a/b/c/d/file.txt").Exists);
        Assert.IsType<NotFoundFileInfo>(limitOne.GetFileInfo("a/b/../../a/b/c/d/file.txt"));

        // Limit = 8 (default): 8 ".." allowed, 9 ".." rejected
        using var limitEight = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var eightUp = "a/b/c/d/../../../../a/b/c/d/../../../../a/b/c/d/file.txt";
        var nineUp = "a/b/c/d/../../../../a/b/c/d/../../../../a/../a/b/c/d/file.txt";
        Assert.True(limitEight.GetFileInfo(eightUp).Exists);
        Assert.IsType<NotFoundFileInfo>(limitEight.GetFileInfo(nineUp));

        // Limit = -1 (disabled): 20 ".." allowed
        using var unlimited = TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.MaxDirectoryUpSegments = -1);
        var twentyUp = string.Concat(Enumerable.Repeat("a/b/c/d/../../../../", 5)) + "a/b/c/d/file.txt";
        Assert.True(unlimited.GetFileInfo(twentyUp).Exists);
    }

    [Fact]
    public void ExceedsBackSegmentsLimit_TrailingDotDot_MustBeCountedDespiteNullTerminator()
    {
        // Regression test for null-terminator bug in ExceedsBackSegmentsLimit(subpathBytes):
        // subpathBytes has a trailing 0x00, so the final segment for "a/.." is "..\0" instead of ".."!
        // We verify via a file named "file.txt" accessed through a directory symlink or by testing
        // that "a/b/.." with MaxDirectoryUpSegments = 0 does not bypass validation.
        // Better yet: with MaxDirectoryUpSegments = 0 and a file we can't reach via trailing "..",
        // test via reflection / or directly observe that ".." with ReturnNotFoundAfterFailedEgainRetries=false
        // still gets blocked BEFORE openat2!
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ok.txt", "OK");

        // When MaxDirectoryUpSegments = 0, a path ending in ".." like "../a/.." has TWO ".." segments,
        // and "a/.." has ONE ".." segment. If the last segment isn't counted due to '\0':
        // With MaxDirectoryUpSegments = 1, "a/../b/.." has 2 ".." segments (must be rejected before openat2!).
        // Even more directly: create an unreadable dir "locked" (0000) and check via reflection or symlink?
        // Actually: test ExceedsBackSegmentsLimit directly via a path whose LAST segment is ".." while
        // rootDir is disposed/deleted or check directly:
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveOncePerInstance, o => o.MaxDirectoryUpSegments = 0);

        var method = typeof(ChrootFileProvider).GetMethod(
            "ValidateSubpathAndConvertToNullTerminatedByteArray",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);

        bool IsValid(ChrootFileProvider p, string subpath)
        {
            object?[] args = [subpath, null];
            return (bool)method.Invoke(p, args)!;
        }

        // With MaxDirectoryUpSegments = 0, both ".." and "a/.." contain 1 ".." segment and MUST be rejected!
        Assert.False(IsValid(provider, ".."), "'..' must be rejected when MaxDirectoryUpSegments=0 (trailing '\\0' bug!)");
        Assert.False(IsValid(provider, "a/.."), "'a/..' must be rejected when MaxDirectoryUpSegments=0 (trailing '\\0' bug!)");

        using var limitOne = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveOncePerInstance, o => o.MaxDirectoryUpSegments = 1);
        Assert.False(IsValid(limitOne, "../.."), "'../..' has 2 '..' segments and must be rejected when MaxDirectoryUpSegments=1 (trailing '\\0' bug!)");
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task EagainWhenReturnNotFoundIsFalse_ThrowsFileSystemBusyException(ChrootRootDirectoryStrategy strategy)
    {
        // ChrootFileProviderOptions XML doc explicitly promises:
        // "When set to false it throws FileSystemBusyException"
        // Force EAGAIN by setting RetriesOnEgain = 0, DelayBetweenRetries = 0, MaxDirectoryUpSegments = -1
        // and running a concurrent directory rename storm against a 60x ".." lookup.
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("a/b/c/d/target.txt", "TARGET_OK");
        var renameDir = Path.Combine(sandbox.BaseDir, "rename_storm");
        Directory.CreateDirectory(renameDir);

        var dotDotPath = string.Concat(Enumerable.Repeat("a/b/c/d/../../../../", 60)) + "a/b/c/d/target.txt";

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy, o =>
        {
            o.MaxDirectoryUpSegments = -1;
            o.RetriesOnEagain = 0;
            o.DelayBetweenRetries = TimeSpan.Zero;
            o.ReturnNotFoundAfterFailedEagainRetries = false;
        });

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(3);
        var ct = TestContext.Current.CancellationToken;
        var exceptions = new ConcurrentBag<Exception>();

        var renamers = Enumerable.Range(0, 4).Select(id => Task.Factory.StartNew(() =>
        {
            var d1 = Path.Combine(renameDir, $"dir_{id}_1");
            var d2 = Path.Combine(renameDir, $"dir_{id}_2");
            Directory.CreateDirectory(d1);
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                Directory.Move(d1, d2);
                Directory.Move(d2, d1);
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        var readers = Enumerable.Range(0, 4).Select(readerId => Task.Factory.StartNew(() =>
        {
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                try
                {
                    _ = provider.GetFileInfo(dotDotPath);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        await Task.WhenAll(renamers.Concat(readers).ToArray());

        Assert.NotEmpty(exceptions);
        Assert.All(exceptions, ex => Assert.IsType<FileSystemBusyException>(ex));
    }
}
