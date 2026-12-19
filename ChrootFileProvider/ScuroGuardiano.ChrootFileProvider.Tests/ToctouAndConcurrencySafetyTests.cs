// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.FileProviders;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

public sealed class ToctouAndConcurrencySafetyTests
{
    public static TheoryData<ChrootRootDirectoryStrategy> Strategies => TestSandbox.BothStrategies();

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Toctou_FileReplacedWithSymlinkToOutside_CannotReadOutsideFile(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var filePath = sandbox.CreateInsideFile("victim.txt", "SAFE_INITIAL");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var info = provider.GetFileInfo("victim.txt");
        Assert.True(info.Exists);

        // Swap with absolute symlink to /etc/passwd
        File.Delete(filePath);
        sandbox.CreateInsideSymlink("victim.txt", "/etc/passwd");

        Assert.Throws<FileNotFoundException>(() => info.CreateReadStream());

        // Swap with relative symlink to outside canary
        File.Delete(filePath);
        sandbox.CreateInsideSymlink("victim.txt", "../secret.txt");

        Assert.Throws<FileNotFoundException>(() => info.CreateReadStream());
    }

    [Fact]
    public void Toctou_ResolveAtOperation_RootSwappedWithSymlinkBetweenGetFileInfoAndCreateReadStream_DoesNotLeakEtcPasswd()
    {
        // TOCTOU attack against ChrootFileInfoDirFdLifetimePerOperation:
        // GetFileInfo("passwd") succeeds against valid rootDir, then rootDir is swapped
        // with a symlink to /etc before CreateReadStream() is invoked.
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("passwd", "SAFE_LOCAL_PASSWD");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveAtOperation);
        var info = provider.GetFileInfo("passwd");
        Assert.True(info.Exists);

        Directory.Move(sandbox.RootDir, Path.Combine(sandbox.BaseDir, "old_root"));
        sandbox.CreateRawSymlink(sandbox.RootDir, "/etc");

        try
        {
            var content = TestSandbox.ReadAllText(info);
            Assert.DoesNotContain("root:", content);
        }
        catch (IOException)
        {
            // Throwing IOException / FileNotFoundException is safe
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Toctou_FileReplacedWithDirectory_ThrowsFileNotFoundWithoutLeakingFd(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var filePath = sandbox.CreateInsideFile("victim.txt", "SAFE");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var info = provider.GetFileInfo("victim.txt");
        Assert.True(info.Exists);

        File.Delete(filePath);
        Directory.CreateDirectory(filePath);

        int fdsBefore = TestSandbox.CountOpenFileDescriptors();
        for (int i = 0; i < 100; i++)
        {
            Assert.Throws<FileNotFoundException>(() => info.CreateReadStream());
        }
        int fdsAfter = TestSandbox.CountOpenFileDescriptors();

        Assert.True(fdsAfter - fdsBefore < 10, $"FD leak detected on TOCTOU directory swap: before={fdsBefore}, after={fdsAfter}");
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task Toctou_FileReplacedWithFifo_DoesNotHangAndThrowsFileNotFound(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var filePath = sandbox.CreateInsideFile("victim.txt", "SAFE");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var info = provider.GetFileInfo("victim.txt");
        Assert.True(info.Exists);

        File.Delete(filePath);
        sandbox.CreateInsideFifo("victim.txt");

        var ct = TestContext.Current.CancellationToken;
        var task = Task.Run(() =>
        {
            Assert.Throws<FileNotFoundException>(() => info.CreateReadStream());
        }, ct);

        await task.WaitAsync(TimeSpan.FromSeconds(3), ct);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task Toctou_FileReplacedWithUnixSocket_DoesNotHangOrCrash(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var filePath = sandbox.CreateInsideFile("victim.txt", "SAFE");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var info = provider.GetFileInfo("victim.txt");
        Assert.True(info.Exists);

        File.Delete(filePath);
        sandbox.CreateInsideUnixSocket("victim.txt");

        var ct = TestContext.Current.CancellationToken;
        var task = Task.Run(() =>
        {
            Assert.ThrowsAny<IOException>(() => info.CreateReadStream());
        }, ct);

        await task.WaitAsync(TimeSpan.FromSeconds(3), ct);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void Toctou_FileDeletedOrLoopedOrChmod000_ThrowsExpectedManagedExceptions(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var fDeleted = sandbox.CreateInsideFile("deleted.txt", "SAFE");
        var fLoop = sandbox.CreateInsideFile("looped.txt", "SAFE");
        var fChmod = sandbox.CreateInsideFile("chmodded.txt", "SAFE");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var infoDeleted = provider.GetFileInfo("deleted.txt");
        var infoLooped = provider.GetFileInfo("looped.txt");
        var infoChmod = provider.GetFileInfo("chmodded.txt");

        File.Delete(fDeleted);
        Assert.Throws<FileNotFoundException>(() => infoDeleted.CreateReadStream());

        File.Delete(fLoop);
        sandbox.CreateInsideSymlink("looped.txt", "looped.txt");
        Assert.Throws<IOException>(() => infoLooped.CreateReadStream());

        sandbox.Chmod(fChmod, 0);
        Assert.Throws<UnauthorizedAccessException>(() => infoChmod.CreateReadStream());
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ContinuousConcurrentToctouRace_NeverEscapesNeverHangsNeverCrashes(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var targetPath = Path.Combine(sandbox.RootDir, "race_target");
        sandbox.CreateInsideFile("race_target", TestSandbox.InsideDefaultContent);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(2);
        var ct = TestContext.Current.CancellationToken;

        var getFileInfoExceptions = new ConcurrentBag<Exception>();
        var escapedContents = new ConcurrentBag<string>();

        var mutator = Task.Factory.StartNew(() =>
        {
            int state = 0;
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                // Always unlink/rmdir cleanly (File.Exists returns false on FIFOs!)
                TestSandbox.ForceDeleteEntry(targetPath);

                try
                {
                    switch (state++ % 5)
                    {
                        case 0:
                            sandbox.CreateInsideFile("race_target", TestSandbox.InsideDefaultContent);
                            break;
                        case 1:
                            sandbox.CreateRawSymlink(targetPath, "/etc/passwd");
                            break;
                        case 2:
                            sandbox.CreateRawSymlink(targetPath, "../secret.txt");
                            break;
                        case 3:
                            Directory.CreateDirectory(targetPath);
                            break;
                        case 4:
                            sandbox.CreateInsideFifo("race_target");
                            break;
                    }
                }
                catch
                {
                    // Ignore transient race errors
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        var readers = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
        {
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                IFileInfo info;
                try
                {
                    info = provider.GetFileInfo("race_target");
                }
                catch (Exception ex)
                {
                    getFileInfoExceptions.Add(ex);
                    continue;
                }

                if (info.Exists)
                {
                    try
                    {
                        var content = TestSandbox.ReadAllText(info);
                        if (content != TestSandbox.InsideDefaultContent && content.Length > 0)
                        {
                            escapedContents.Add(content);
                        }
                    }
                    catch (IOException)
                    {
                        // Expected under TOCTOU deletion/type-change
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // Expected if transiently inaccessible
                    }
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        await Task.WhenAll(readers.Append(mutator).ToArray()).WaitAsync(TimeSpan.FromSeconds(10), ct);
        Assert.Empty(escapedContents);
        Assert.Empty(getFileInfoExceptions);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ConcurrentFileTruncationAndRewrite_NeverCrashes(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var filePath = sandbox.CreateInsideFile("mutating.bin", new string('A', 64 * 1024));

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(2);
        var ct = TestContext.Current.CancellationToken;

        var errors = new ConcurrentBag<Exception>();

        var writer = Task.Factory.StartNew(() =>
        {
            var buf = new byte[64 * 1024];
            Array.Fill(buf, (byte)'B');
            int i = 0;
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                try
                {
                    using var fs = new FileStream(filePath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
                    if (i++ % 2 == 0)
                    {
                        fs.SetLength(0);
                    }
                    else
                    {
                        fs.Write(buf, 0, buf.Length);
                    }
                }
                catch
                {
                    // Best-effort mutation
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        var readers = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
        {
            var readBuf = new byte[4096];
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                try
                {
                    var info = provider.GetFileInfo("mutating.bin");
                    if (info.Exists)
                    {
                        using var stream = info.CreateReadStream();
                        while (stream.Read(readBuf, 0, readBuf.Length) > 0)
                        {
                        }
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(ex);
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        await Task.WhenAll(readers.Append(writer).ToArray());
        Assert.Empty(errors);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ConcurrentDisposeRace_NeverCrashesOrCorruptsForeignFileDescriptors(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("data.txt", "DATA_OK");
        var canaryPath = Path.Combine(sandbox.BaseDir, "fd_canary.txt");
        File.WriteAllText(canaryPath, "CANARY_FD_INTACT");

        // Run 100 rapid dispose-vs-access races while another thread opens/reads/closes a canary file
        // to detect any FD double-close or recycled-FD corruption.
        var unexpectedExceptions = new ConcurrentBag<Exception>();
        var ct = TestContext.Current.CancellationToken;

        for (int iter = 0; iter < 100; iter++)
        {
            var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
            var preFetchedInfo = provider.GetFileInfo("data.txt");

            using var startGate = new ManualResetEventSlim(false);

            var workers = Enumerable.Range(0, 4).Select(idx => Task.Factory.StartNew(() =>
            {
                startGate.Wait(ct);
                for (int i = 0; i < 25; i++)
                {
                    try
                    {
                        if (idx == 0)
                        {
                            provider.Dispose();
                        }
                        else if (idx == 1)
                        {
                            var info = provider.GetFileInfo("data.txt");
                            if (info.Exists)
                            {
                                _ = TestSandbox.ReadAllText(info);
                            }
                        }
                        else if (idx == 2)
                        {
                            _ = TestSandbox.ReadAllText(preFetchedInfo);
                        }
                        else
                        {
                            // Open/read/close unrelated file to detect FD double-close bugs
                            using var fs = File.OpenRead(canaryPath);
                            using var sr = new StreamReader(fs, Encoding.UTF8);
                            var text = sr.ReadToEnd();
                            if (text != "CANARY_FD_INTACT")
                            {
                                unexpectedExceptions.Add(new InvalidOperationException($"Canary FD corrupted: '{text}'"));
                            }
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        // Acceptable when racing with Dispose()
                    }
                    catch (Exception ex)
                    {
                        unexpectedExceptions.Add(ex);
                    }
                }
            }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

            startGate.Set();
            await Task.WhenAll(workers);
            provider.Dispose();
        }

        Assert.Empty(unexpectedExceptions);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task HighConcurrencyAndAggressiveGcPinningStress_NeverCrashesOrCorruptsMemory(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        for (int i = 0; i < 20; i++)
        {
            sandbox.CreateInsideFile($"file_{i}.txt", $"CONTENT_{i}");
        }
        sandbox.CreateInsideSymlink("escape_link", "../secret.txt");
        sandbox.CreateInsideSymlink("loop_link", "loop_link");
        sandbox.CreateInsideFifo("stress_fifo");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(2);
        var ct = TestContext.Current.CancellationToken;
        var errors = new ConcurrentBag<Exception>();

        // Aggressive compacting GC thread to catch any unpinned managed pointer in unsafe code
        var gcThread = Task.Factory.StartNew(() =>
        {
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                Thread.Sleep(15);
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        var workers = Enumerable.Range(0, 8).Select(workerId => Task.Factory.StartNew(() =>
        {
            var rng = new Random(workerId * 997 + 1);
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                try
                {
                    int pick = rng.Next(8);
                    switch (pick)
                    {
                        case 0:
                            int idx = rng.Next(20);
                            // Dynamically allocate fresh string every iteration
                            var name = string.Concat("file_", idx.ToString(), ".txt");
                            var info = provider.GetFileInfo(name);
                            if (!info.Exists || TestSandbox.ReadAllText(info) != $"CONTENT_{idx}")
                            {
                                errors.Add(new InvalidOperationException($"Corrupted read for {name}"));
                            }
                            break;
                        case 1:
                            Assert.False(provider.GetFileInfo("../secret.txt").Exists);
                            break;
                        case 2:
                            Assert.False(provider.GetFileInfo("escape_link").Exists);
                            break;
                        case 3:
                            Assert.False(provider.GetFileInfo("loop_link").Exists);
                            break;
                        case 4:
                            Assert.False(provider.GetFileInfo("stress_fifo").Exists);
                            break;
                        case 5:
                            Assert.False(provider.GetFileInfo(new string('z', 5000)).Exists);
                            break;
                        case 6:
                            Assert.False(provider.GetFileInfo("file_0.txt\0.jpg").Exists);
                            break;
                        case 7:
                            Assert.False(provider.GetFileInfo($"missing_{rng.Next()}.txt").Exists);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(ex);
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        await Task.WhenAll(workers.Append(gcThread).ToArray());
        Assert.Empty(errors);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void RepeatedOperations_DoNotLeakFileDescriptors(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("exists.txt", "HELLO");
        sandbox.CreateInsideDirectory("subdir");
        sandbox.CreateInsideSymlink("loop", "loop");
        sandbox.CreateInsideFifo("fifo");
        sandbox.CreateInsideUnixSocket("sock");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        // Warm up JIT / runtime FDs
        for (int i = 0; i < 20; i++)
        {
            using var s = provider.GetFileInfo("exists.txt").CreateReadStream();
            _ = s.ReadByte();
        }

        int fdsBefore = TestSandbox.CountOpenFileDescriptors();

        for (int i = 0; i < 1500; i++)
        {
            var hit = provider.GetFileInfo("exists.txt");
            Assert.True(hit.Exists);

            if (i % 3 == 0)
            {
                using var stream = hit.CreateReadStream();
                Assert.Equal((byte)'H', stream.ReadByte());
            }

            Assert.False(provider.GetFileInfo("does_not_exist.txt").Exists);
            Assert.False(provider.GetFileInfo("subdir").Exists);
            Assert.False(provider.GetFileInfo("loop").Exists);
            Assert.False(provider.GetFileInfo("fifo").Exists);
            Assert.False(provider.GetFileInfo("sock").Exists);
            Assert.False(provider.GetFileInfo("../secret.txt").Exists);
            Assert.False(provider.GetFileInfo(new string('a', 5000)).Exists);
        }

        int fdsAfter = TestSandbox.CountOpenFileDescriptors();

        // Allow small runtime noise (e.g. threadpool), but 1500+ iterations would blow up by thousands if leaking.
        Assert.True(fdsAfter - fdsBefore < 15, $"File descriptor leak detected! before={fdsBefore}, after={fdsAfter}");
    }
}
