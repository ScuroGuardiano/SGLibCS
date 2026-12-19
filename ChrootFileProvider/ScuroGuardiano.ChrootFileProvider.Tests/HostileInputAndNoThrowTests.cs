// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Text;
using Microsoft.Extensions.FileProviders;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

public sealed class HostileInputAndNoThrowTests
{
    public static TheoryData<ChrootRootDirectoryStrategy> Strategies => TestSandbox.BothStrategies();

    [Theory]
    [MemberData(nameof(Strategies))]
    public void NullEmptyAndWhitespaceInputs_ReturnNotFoundWithoutThrowing(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string?[] inputs =
        [
            null,
            "",
            " ",
            "   ",
            "\t",
            "\r",
            "\n",
            "\r\n",
            "\v",
            "\f",
            "\u00A0", // NBSP
            "\u2000", // En quad
            "\u2003", // Em space
            "\u3000", // Ideographic space
            "\uFEFF"  // BOM
        ];

        foreach (var input in inputs)
        {
            var info = provider.GetFileInfo(input!);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void NullByteInjections_ReturnNotFoundWithoutThrowing(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");
        sandbox.CreateInsideFile("sub/file.txt");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] inputs =
        [
            "\0",
            "\0\0\0",
            "inside.txt\0",
            "\0inside.txt",
            "inside.txt\0.jpg",
            "inside.txt\0/../../etc/passwd",
            "sub/\0/file.txt",
            "sub/file.txt\0",
            " \0 ",
            "/\0",
            "../\0secret.txt"
        ];

        foreach (var input in inputs)
        {
            var info = provider.GetFileInfo(input);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void DotsSlashesDirectoriesAndTrailingSlashesOnFiles_ReturnNotFoundWithoutThrowing(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");
        sandbox.CreateInsideDirectory("sub/nested");
        sandbox.CreateInsideSymlink("link_to_file", "inside.txt");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] inputs =
        [
            ".",
            "..",
            "...",
            "/",
            "//",
            "///",
            "////",
            "/.",
            "/..",
            "./",
            "../",
            "./././.",
            "../../../../..",
            "sub",
            "/sub",
            "sub/",
            "sub///",
            "sub/.",
            "sub/..",
            "sub/nested",
            "sub/nested/",
            "inside.txt/",
            "inside.txt///",
            "inside.txt/.",
            "inside.txt/..",
            "inside.txt/child",
            "link_to_file/",
            "link_to_file/."
        ];

        foreach (var input in inputs)
        {
            var info = provider.GetFileInfo(input);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Expected NotFoundFileInfo for '{input}'");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ExtremeAndBoundaryPathLengths_ReturnNotFoundWithoutThrowing(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] inputs =
        [
            new string('a', 254),
            new string('a', 255), // NAME_MAX
            new string('a', 256), // NAME_MAX + 1
            new string('a', 512),
            new string('a', 4094),
            new string('a', 4095),
            new string('a', 4096), // PATH_MAX
            new string('a', 4097),
            new string('a', 8192),
            new string('a', 65536),
            new string('a', 1_000_000),
            string.Concat(Enumerable.Repeat("a/", 2048)) + "file.txt",
            string.Concat(Enumerable.Repeat("a/", 3000)) + "file.txt",
            string.Concat(Enumerable.Repeat("../", 5000)) + "inside.txt",
            new string('/', 10_000),
            new string('/', 10_000) + "inside.txt",
            // Multi-byte UTF-8 expanding past 255 bytes NAME_MAX even though char count < 255
            string.Concat(Enumerable.Repeat("🔥", 100)), // 200 UTF-16 chars, 400 UTF-8 bytes
            new string('ą', 200),  // 200 UTF-16 chars, 400 UTF-8 bytes
            string.Concat(Enumerable.Repeat("🔥/", 1500)) + "x"
        ];

        foreach (var input in inputs)
        {
            var info = provider.GetFileInfo(input);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ControlCharsLoneSurrogatesUnicodeAndShellMetachars_NeverThrow(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        var inputs = new List<string>
        {
            // Lone UTF-16 surrogates (invalid Unicode scalar values)
            "\uD800",
            "\uDBFF",
            "\uDC00",
            "\uDFFF",
            "\uDC00\uD800",
            "inside\uD800.txt",
            "sub/\uDC00/file.txt",
            "\uD800" + new string('a', 5000),

            // RTL overrides, combining marks, zero-width chars, BOM
            "\u202Etxt.edisni",
            "\u200B",
            "\u200C",
            "\u200D",
            "\uFEFFinside.txt",
            "e\u0301",
            "é",
            "zażółć gęślą jaźń.txt",
            "日本語/テスト/ファイル.txt",
            "🔥🚀💀/file.txt",

            // Shell / glob / URI / Windows device names
            "; rm -rf /",
            "$(whoami)",
            "`id`",
            "*.txt",
            "?",
            "[a-z]*",
            "~root/.ssh/id_rsa",
            "file:///etc/passwd",
            @"C:\Windows\System32\cmd.exe",
            @"\\server\share\file.txt",
            "CON",
            "NUL",
            "PRN",
            "AUX",
            "COM1",
            "LPT1",
            "-rf",
            "--help"
        };

        // Every ASCII control character 0x01..0x1F and 0x7F
        for (int c = 1; c <= 0x1F; c++)
        {
            inputs.Add(((char)c).ToString());
            inputs.Add($"file{(char)c}name.txt");
        }
        inputs.Add("\x7F");
        inputs.Add("file\x7Fname.txt");

        foreach (var input in inputs)
        {
            var info = provider.GetFileInfo(input);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task SpecialLinuxFilesystemObjects_InsideRoot_ReturnNotFoundWithoutHangingOrThrowing(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("regular.txt");

        // Named pipe (FIFO) — MUST NOT block waiting for a writer!
        sandbox.CreateInsideFifo("my_fifo");
        sandbox.CreateInsideSymlink("link_to_fifo", "my_fifo");

        // Unix domain socket
        sandbox.CreateInsideUnixSocket("my_socket");
        sandbox.CreateInsideSymlink("link_to_socket", "my_socket");

        // Dangling symlink
        sandbox.CreateInsideSymlink("dangling_link", "does_not_exist.txt");

        // Self-referencing symlink loop
        sandbox.CreateInsideSymlink("self_loop", "self_loop");

        // Mutual 2-cycle symlink loop
        sandbox.CreateInsideSymlink("loop_a", "loop_b");
        sandbox.CreateInsideSymlink("loop_b", "loop_a");

        // Symlink chain exceeding Linux MAXSYMLINKS (40)
        for (int i = 0; i < 45; i++)
        {
            var target = i == 44 ? "regular.txt" : $"chain_{i + 1}";
            sandbox.CreateInsideSymlink($"chain_{i}", target);
        }

        // Symlink to directory
        sandbox.CreateInsideDirectory("real_dir");
        sandbox.CreateInsideSymlink("link_to_dir", "real_dir");

        // Unaccessible directory (chmod 0000) containing a file
        var lockedDir = sandbox.CreateInsideDirectory("locked_dir");
        sandbox.CreateInsideFile("locked_dir/hidden.txt", "LOCKED");
        sandbox.Chmod(lockedDir, 0);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] specialPaths =
        [
            "my_fifo",
            "link_to_fifo",
            "my_socket",
            "link_to_socket",
            "dangling_link",
            "self_loop",
            "loop_a",
            "loop_b",
            "chain_0",
            "real_dir",
            "link_to_dir",
            "locked_dir",
            "locked_dir/hidden.txt"
        ];

        // Wrap in timeout to guarantee FIFO never blocks
        var ct = TestContext.Current.CancellationToken;
        var task = Task.Run(() =>
        {
            foreach (var path in specialPaths)
            {
                var info = provider.GetFileInfo(path);
                Assert.IsType<NotFoundFileInfo>(info);
                Assert.False(info.Exists, $"Special fs entry '{path}' must return NotFoundFileInfo!");
            }
        }, ct);

        await task.WaitAsync(TimeSpan.FromSeconds(5), ct);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ExtremeFileTimestamps_DoNotThrowInGetFileInfo(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        var f1 = sandbox.CreateInsideFile("epoch_zero.txt");
        var f2 = sandbox.CreateInsideFile("before_epoch.txt");
        var f3 = sandbox.CreateInsideFile("y2038.txt");
        var f4 = sandbox.CreateInsideFile("very_old.txt");
        var f5 = sandbox.CreateInsideFile("far_future.txt");

        TestSandbox.SetMtime(f1, 0, 0);
        TestSandbox.SetMtime(f2, -1, 500_000_000);
        TestSandbox.SetMtime(f3, 2_147_483_648L, 123_456_789); // Y2038+
        // Note: ext4/tmpfs may clamp extreme timestamps to filesystem min/max;
        // either way GetFileInfo MUST NOT throw ArgumentOutOfRangeException!
        TestSandbox.SetMtime(f4, -100_000_000_000L, 0);
        TestSandbox.SetMtime(f5, 300_000_000_000L, 0);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(0), provider.GetFileInfo("epoch_zero.txt").LastModified);
        Assert.Equal(
            DateTimeOffset.FromUnixTimeSeconds(-1).AddTicks(500_000_000 / TimeSpan.NanosecondsPerTick),
            provider.GetFileInfo("before_epoch.txt").LastModified);
        Assert.Equal(
            DateTimeOffset.FromUnixTimeSeconds(2_147_483_648L).AddTicks(123_456_789 / TimeSpan.NanosecondsPerTick),
            provider.GetFileInfo("y2038.txt").LastModified);

        var oldInfo = provider.GetFileInfo("very_old.txt");
        var futureInfo = provider.GetFileInfo("far_future.txt");
        Assert.True(oldInfo.Exists);
        Assert.True(futureInfo.Exists);
        Assert.Equal(TimeSpan.Zero, oldInfo.LastModified.Offset);
        Assert.Equal(TimeSpan.Zero, futureInfo.LastModified.Offset);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ValidWhitespaceFilename_AtRootVsSubdirectory_IsConsistent(ChrootRootDirectoryStrategy strategy)
    {
        // Edge-case probe: Linux allows files named " " (single space).
        // ValidateSubpath rejects string.IsNullOrWhiteSpace(subpath), so " " fails while "./ " and "sub/ " succeed!
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile(" ", "SPACE_AT_ROOT");
        sandbox.CreateInsideFile("sub/ ", "SPACE_IN_SUB");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        var viaSubdir = provider.GetFileInfo("sub/ ");
        var viaDotSlash = provider.GetFileInfo("./ ");
        var direct = provider.GetFileInfo(" ");

        Assert.True(viaSubdir.Exists);
        Assert.True(viaDotSlash.Exists);
        // If "./ " finds the file " ", then " " should behave consistently (this exposes the ValidateSubpath bug!)
        Assert.Equal(viaDotSlash.Exists, direct.Exists);
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void RandomizedAdversarialFuzzing_5000Inputs_NeverThrowsAndNeverEscapes(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ok.txt", TestSandbox.InsideDefaultContent);
        sandbox.CreateInsideSymlink("bad_link", "../secret.txt");
        sandbox.CreateInsideSymlink("loop", "loop");
        sandbox.CreateInsideFifo("pipe");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        var rng = new Random(133742);
        string[] tokens =
        [
            "/", "\\", ".", "..", "...", "\0", " ", "\t", "\n",
            "ok.txt", "secret.txt", "etc", "passwd", "proc", "self", "root", "fd", "0",
            "bad_link", "loop", "pipe", "root_secret", "flag.txt",
            "\uD800", "\uDC00", "\uFEFF", "\u202E", "🔥", "ą", "%2e%2e",
            new string('x', 300)
        ];

        for (int i = 0; i < 5000; i++)
        {
            string input;
            if (i % 5 == 0)
            {
                // Pure random UTF-16 characters including surrogates, nulls, control chars
                int len = rng.Next(0, 600);
                var chars = new char[len];
                for (int j = 0; j < len; j++)
                {
                    chars[j] = (char)rng.Next(0, 0xFFFF);
                }
                input = new string(chars);
            }
            else
            {
                // Token-assembled path mutation
                int parts = rng.Next(1, 25);
                var sb = new StringBuilder();
                for (int j = 0; j < parts; j++)
                {
                    sb.Append(tokens[rng.Next(tokens.Length)]);
                }
                input = sb.ToString();
            }

            var info = provider.GetFileInfo(input);
            Assert.NotNull(info);

            if (info.Exists)
            {
                // Any file that resolved MUST be inside root and NEVER the outside canary
                var content = TestSandbox.ReadAllText(info);
                Assert.Equal(TestSandbox.InsideDefaultContent, content);
                Assert.NotEqual(TestSandbox.OutsideCanaryContent, content);
                Assert.NotEqual(TestSandbox.SiblingCanaryContent, content);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public async Task ConcurrentDirectoryRenameStorm_WithDotDotLookup_NeverThrowsEagainFromGetFileInfo(ChrootRootDirectoryStrategy strategy)
    {
        // Linux openat2(RESOLVE_IN_ROOT) returns -EAGAIN when ".." resolution races with concurrent
        // directory renames (rename_lock seqlock). UnsafeOpenAt2Core only retries 3 times, and
        // HandleError does NOT map EAGAIN to NotFoundFileInfo — if >3 consecutive EAGAINs happen,
        // GetFileInfo throws IOException on a valid rootDir & valid user input!
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("a/b/c/d/target.txt", "TARGET_OK");
        var renameDir = Path.Combine(sandbox.BaseDir, "rename_storm");
        Directory.CreateDirectory(renameDir);

        // Long path with many ".." bounces maximizes the window inside openat2's LOOKUP_IN_ROOT walk
        var dotDotPath = string.Concat(Enumerable.Repeat("a/b/c/d/../../../../", 60)) + "a/b/c/d/target.txt";

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy, o => o.MaxDirectoryUpSegments = -1);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var duration = TimeSpan.FromSeconds(3);
        var ct = TestContext.Current.CancellationToken;

        var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();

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

        var readers = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
        {
            while (sw.Elapsed < duration && !ct.IsCancellationRequested)
            {
                try
                {
                    var info = provider.GetFileInfo(dotDotPath);
                    Assert.NotNull(info);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }
        }, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

        await Task.WhenAll(renamers.Concat(readers).ToArray());

        Assert.Empty(exceptions);
    }
}
