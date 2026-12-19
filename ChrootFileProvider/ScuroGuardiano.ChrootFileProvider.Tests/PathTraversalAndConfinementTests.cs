// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini
// ====================================

using System.Text;
using Microsoft.Extensions.FileProviders;

namespace ScuroGuardiano.ChrootFileProvider.Tests;

public sealed class PathTraversalAndConfinementTests
{
    public static TheoryData<ChrootRootDirectoryStrategy> Strategies => TestSandbox.BothStrategies();

    [Theory]
    [MemberData(nameof(Strategies))]
    public void RelativeTraversal_CannotReadOutsideCanaryOrHostFiles(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");
        sandbox.CreateInsideFile("a/b/c/d/e/deep.txt");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] attackPaths =
        [
            "../secret.txt",
            "../../secret.txt",
            "../../../secret.txt",
            "/../secret.txt",
            "/../../secret.txt",
            "///../../../secret.txt",
            "./../secret.txt",
            "././../secret.txt",
            "a/../../secret.txt",
            "a/b/c/d/e/../../../../../../secret.txt",
            "nonexistent/../../secret.txt",
            "inside.txt/../../secret.txt",
            "../../../../../../../../etc/passwd",
            "/../../../../../../../../etc/passwd",
            "a/b/../../../../../../../../etc/passwd",
            "../root_secret/flag.txt",
            "/../root_secret/flag.txt",
            "a/../../root_secret/flag.txt",
            "../root/inside.txt/../../secret.txt",
            "../../../../proc/self/environ",
            "../../../../proc/self/cmdline",
            "../../../../proc/self/maps",
            "../../../../proc/self/status",
            "../../../../proc/self/fd/0",
            "../../../../dev/null",
            "../../../../dev/zero"
        ];

        foreach (var path in attackPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Attack path '{path}' unexpectedly resolved to an existing file!");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void AbsolutePaths_CannotReadOutsideCanaryOrHostFiles(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] attackPaths =
        [
            "/etc/passwd",
            "//etc/passwd",
            "///etc/passwd",
            "/etc/hostname",
            "/proc/self/cmdline",
            "/proc/self/environ",
            "/proc/self/exe",
            "/proc/self/root/etc/passwd",
            "/dev/null",
            "/dev/urandom",
            sandbox.OutsideSecretFile,
            sandbox.SiblingSecretFile,
            "/" + sandbox.OutsideSecretFile,
            sandbox.RootDir + "/../secret.txt"
        ];

        foreach (var path in attackPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Absolute path '{path}' unexpectedly escaped chroot!");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ShadowedHostPath_ReadsChrootedCopyNeverHostFile(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        const string FakePasswd = "chroot_fake_passwd_content_only";
        sandbox.CreateInsideFile("etc/passwd", FakePasswd);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] paths =
        [
            "etc/passwd",
            "/etc/passwd",
            "///etc/passwd",
            "../../../../../../etc/passwd",
            "/../../../../../../etc/passwd"
        ];

        foreach (var path in paths)
        {
            var info = provider.GetFileInfo(path);
            Assert.True(info.Exists, $"Expected chrooted etc/passwd for '{path}'");
            Assert.Equal(FakePasswd, TestSandbox.ReadAllText(info));
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void TraversalClampedAtRoot_ResolvesInsideRootAndNeverEscapes(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        const string SafeContent = "SAFE_ROOT_FILE_CONTENT";
        sandbox.CreateInsideFile("safe.txt", SafeContent);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        // RESOLVE_IN_ROOT clamps ".." at rootDir, identical to chroot(2).
        // Verify that even when clamped, it only ever reads files INSIDE rootDir.
        string[] paths =
        [
            "../safe.txt",
            "../../../../safe.txt",
            "/../../../../safe.txt",
            "///../../safe.txt"
        ];

        foreach (var path in paths)
        {
            var info = provider.GetFileInfo(path);
            Assert.True(info.Exists);
            var content = TestSandbox.ReadAllText(info);
            Assert.Equal(SafeContent, content);
            Assert.NotEqual(TestSandbox.OutsideCanaryContent, content);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void BackslashUrlEncodedAndUnicodeConfusableTraversals_AreBlocked(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] attackPaths =
        [
            @"..\secret.txt",
            @"..\..\secret.txt",
            @"..\..\..\..\etc\passwd",
            @"/..\secret.txt",
            @"sub\..\..\secret.txt",
            @"..\/secret.txt",
            @"../\secret.txt",
            "%2e%2e/secret.txt",
            "%2e%2e%2fsecret.txt",
            "..%2fsecret.txt",
            "%2fetc%2fpasswd",
            "..%252fsecret.txt",
            "..%c0%afsecret.txt",
            "..%c1%9csecret.txt",
            "\uFF0E\uFF0E/secret.txt",
            "..\uFF0Fsecret.txt",
            "..\u2215secret.txt",
            "..\u2044secret.txt",
            ".\u200B./secret.txt",
            "..\u0000/secret.txt"
        ];

        foreach (var path in attackPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Obfuscated traversal '{path}' unexpectedly succeeded!");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void SymlinkEscapes_InsideRoot_CannotReadAnythingOutsideRoot(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("inside.txt");

        // Absolute symlinks pointing outside root
        sandbox.CreateInsideSymlink("link_abs_secret", sandbox.OutsideSecretFile);
        sandbox.CreateInsideSymlink("link_abs_sibling", sandbox.SiblingSecretFile);
        sandbox.CreateInsideSymlink("link_abs_passwd", "/etc/passwd");
        sandbox.CreateInsideSymlink("link_abs_self_hostpath", Path.Combine(sandbox.RootDir, "inside.txt"));

        // Relative symlinks escaping root
        sandbox.CreateInsideSymlink("link_rel_secret", "../secret.txt");
        sandbox.CreateInsideSymlink("link_rel_sibling", "../root_secret/flag.txt");
        sandbox.CreateInsideSymlink("link_rel_passwd", "../../../../../../../../etc/passwd");
        sandbox.CreateInsideSymlink("deep/sub/link_rel_deep", "../../../secret.txt");

        // Directory symlinks escaping root
        sandbox.CreateInsideSymlink("dirlink_parent", "..");
        sandbox.CreateInsideSymlink("dirlink_root", "/");
        sandbox.CreateInsideSymlink("dirlink_etc", "/etc");
        sandbox.CreateInsideSymlink("dirlink_sibling", "../root_secret");
        sandbox.CreateInsideSymlink("dirlink_base", sandbox.BaseDir);

        // Multi-hop symlink chains trying to escape
        sandbox.CreateInsideSymlink("chain_1", "chain_2");
        sandbox.CreateInsideSymlink("chain_2", "chain_3");
        sandbox.CreateInsideSymlink("chain_3", "../../../../secret.txt");

        sandbox.CreateInsideSymlink("abs_chain_1", "abs_chain_2");
        sandbox.CreateInsideSymlink("abs_chain_2", "/etc/passwd");

        // Magic link symlinks
        sandbox.CreateInsideSymlink("magic_proc_root", "/proc/self/root/etc/passwd");
        sandbox.CreateInsideSymlink("magic_proc_cwd", "/proc/self/cwd");
        sandbox.CreateInsideSymlink("magic_proc_exe", "/proc/self/exe");
        sandbox.CreateInsideSymlink("magic_proc_fd0", "/proc/self/fd/0");
        sandbox.CreateInsideSymlink("magic_proc_1_root", "/proc/1/root/etc/passwd");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] attackPaths =
        [
            "link_abs_secret",
            "link_abs_sibling",
            "link_abs_passwd",
            "link_abs_self_hostpath",
            "link_rel_secret",
            "link_rel_sibling",
            "link_rel_passwd",
            "deep/sub/link_rel_deep",
            "dirlink_parent/secret.txt",
            "dirlink_parent/root_secret/flag.txt",
            "dirlink_root/etc/passwd",
            "dirlink_etc/passwd",
            "dirlink_sibling/flag.txt",
            "dirlink_base/secret.txt",
            "chain_1",
            "abs_chain_1",
            "magic_proc_root",
            "magic_proc_cwd/secret.txt",
            "magic_proc_exe",
            "magic_proc_fd0",
            "magic_proc_1_root"
        ];

        foreach (var path in attackPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Symlink attack '{path}' escaped chroot!");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void AbsoluteSymlink_ToEtcPasswd_ResolvesInsideChrootWhenPresent(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        const string FakePasswd = "INSIDE_CHROOT_SHADOWED_PASSWD";
        sandbox.CreateInsideFile("etc/passwd", FakePasswd);
        sandbox.CreateInsideSymlink("link_to_abs_passwd", "/etc/passwd");
        sandbox.CreateInsideSymlink("link_to_etc", "/etc");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        var info1 = provider.GetFileInfo("link_to_abs_passwd");
        Assert.True(info1.Exists);
        Assert.Equal(FakePasswd, TestSandbox.ReadAllText(info1));

        var info2 = provider.GetFileInfo("link_to_etc/passwd");
        Assert.True(info2.Exists);
        Assert.Equal(FakePasswd, TestSandbox.ReadAllText(info2));
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ValidInternalSymlinks_InsideRoot_WorkCorrectly(ChrootRootDirectoryStrategy strategy)
    {
        using var sandbox = new TestSandbox();
        const string TargetContent = "VALID_INTERNAL_SYMLINK_TARGET";
        sandbox.CreateInsideFile("sub/target.txt", TargetContent);

        sandbox.CreateInsideSymlink("rel_link.txt", "sub/target.txt");
        sandbox.CreateInsideSymlink("chroot_abs_link.txt", "/sub/target.txt");
        sandbox.CreateInsideSymlink("dir_link", "sub");
        sandbox.CreateInsideSymlink("other/back_link.txt", "../sub/target.txt");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, strategy);

        string[] validPaths =
        [
            "rel_link.txt",
            "chroot_abs_link.txt",
            "dir_link/target.txt",
            "other/back_link.txt"
        ];

        foreach (var path in validPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.True(info.Exists, $"Valid internal symlink '{path}' should exist");
            Assert.Equal(TargetContent, TestSandbox.ReadAllText(info));
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void ProcSelfAsRoot_BlocksMagicLinksViaResolveNoMagicLinks(ChrootRootDirectoryStrategy strategy)
    {
        // Even if someone points rootDir directly at /proc/<pid>, RESOLVE_NO_MAGICLINKS
        // MUST block traversing magic links like root, cwd, exe, fd/*!
        using var provider = TestSandbox.CreateProvider($"/proc/{Environment.ProcessId}", strategy);

        string[] magicLinkPaths =
        [
            "root/etc/passwd",
            "cwd",
            "cwd/etc/passwd",
            "exe",
            "fd/0",
            "fd/1",
            "fd/2"
        ];

        foreach (var path in magicLinkPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Magic link '/proc/self/{path}' was not blocked!");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void CrossMountBoundary_IsBlockedByResolveNoXdev(ChrootRootDirectoryStrategy strategy)
    {
        // When root is "/", crossing into separate virtual filesystems (/proc, /sys, /dev)
        // must be blocked with EXDEV -> NotFoundFileInfo.
        using var provider = TestSandbox.CreateProvider("/", strategy);

        string[] crossMountPaths =
        [
            "proc/version",
            "/proc/self/cmdline",
            "sys/kernel/hostname",
            "dev/null"
        ];

        foreach (var path in crossMountPaths)
        {
            var info = provider.GetFileInfo(path);
            Assert.IsType<NotFoundFileInfo>(info);
            Assert.False(info.Exists, $"Cross-mount path '/{path}' was not blocked by RESOLVE_NO_XDEV!");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void RootDirectoryIsMagicLink_IsRejectedInConstructor(ChrootRootDirectoryStrategy strategy)
    {
        // Rejected with AllowSymlinkForRootDirectory = false (ENOTDIR / DirectoryNotFoundException)
        Assert.ThrowsAny<IOException>(() => TestSandbox.CreateProvider("/proc/self/root", strategy));
        Assert.ThrowsAny<IOException>(() => TestSandbox.CreateProvider("/proc/self/cwd", strategy));

        // AND still rejected even with AllowSymlinkForRootDirectory = true (ELOOP from RESOLVE_NO_MAGICLINKS)
        Assert.Throws<IOException>(() => TestSandbox.CreateProvider("/proc/self/root", strategy, o => o.AllowSymlinkForRootDirectory = true));
        Assert.Throws<IOException>(() => TestSandbox.CreateProvider("/proc/self/cwd", strategy, o => o.AllowSymlinkForRootDirectory = true));
    }

    [Fact]
    public void ResolveOncePerInstance_RootReplacedWithSymlinkToEtc_StaysConfinedToOriginalDir()
    {
        using var sandbox = new TestSandbox();
        const string SafeContent = "ORIGINAL_PASSWD_INSIDE_ROOT";
        sandbox.CreateInsideFile("passwd", SafeContent);

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveOncePerInstance);

        var movedDir = Path.Combine(sandbox.BaseDir, "moved_root");
        Directory.Move(sandbox.RootDir, movedDir);
        sandbox.CreateRawSymlink(sandbox.RootDir, "/etc");

        var info = provider.GetFileInfo("passwd");
        Assert.True(info.Exists);
        Assert.Equal(SafeContent, TestSandbox.ReadAllText(info));
    }

    [Fact]
    public void ResolveAtOperation_RootReplacedWithSymlinkToEtc_DoesNotFollowSymlinkOutsideOriginalRoot()
    {
        // Security probe: if an attacker can replace rootDir with a symlink to /etc,
        // SafeFileHandle.Open does NOT pass O_NOFOLLOW — let's test whether it leaks /etc/passwd!
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("passwd", "INSIDE_ROOT_ONLY");

        using var provider = TestSandbox.CreateProvider(sandbox.RootDir, ChrootRootDirectoryStrategy.ResolveAtOperation);

        var movedDir = Path.Combine(sandbox.BaseDir, "moved_root");
        Directory.Move(sandbox.RootDir, movedDir);
        sandbox.CreateRawSymlink(sandbox.RootDir, "/etc");

        var info = provider.GetFileInfo("passwd");
        if (info.Exists)
        {
            var content = TestSandbox.ReadAllText(info);
            Assert.DoesNotContain("root:", content);
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void SymlinkToRootDirContainingFile_CannotTraverseOutViaDoubleDot(ChrootRootDirectoryStrategy strategy)
    {
        // Root dir itself is accessed via a symlink path; traversal out of symlink target must still be blocked.
        using var sandbox = new TestSandbox();
        sandbox.CreateInsideFile("ok.txt", "OK");
        var rootSymlink = sandbox.CreateRawSymlink(Path.Combine(sandbox.BaseDir, "root_link"), sandbox.RootDir);

        using var provider = TestSandbox.CreateProvider(rootSymlink, strategy, o => o.AllowSymlinkForRootDirectory = true);

        Assert.True(provider.GetFileInfo("ok.txt").Exists);
        Assert.False(provider.GetFileInfo("../secret.txt").Exists);
        Assert.False(provider.GetFileInfo("../root_secret/flag.txt").Exists);
        Assert.False(provider.GetFileInfo("../../etc/passwd").Exists);
    }
}
