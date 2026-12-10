// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Reflection;

namespace ScuroGuardiano.LibC.Tests;

public class ConstantsTests
{
    // Values the bindings are checked against: the C library and kernel headers.
    private static readonly string[] Headers =
    [
        "linux/const.h", "errno.h", "sys/socket.h", "netinet/in.h", "fcntl.h", "dlfcn.h", "netinet/tcp.h", "sys/epoll.h",
        "linux/errqueue.h", "sys/syscall.h", "unistd.h", "sys/ioctl.h", "sched.h", "signal.h", "sys/statvfs.h",
        "termios.h", "sys/mount.h", "poll.h", "linux/if_packet.h", "sys/mman.h", "linux/mman.h", "sys/eventfd.h",
        "linux/stat.h", "linux/openat2.h", "stdio.h", "sys/uio.h", "sys/random.h", "sys/timerfd.h",
        "sys/signalfd.h", "sys/inotify.h", "sys/prctl.h", "sys/resource.h", "sys/wait.h", "time.h",
        "sys/file.h", "sys/xattr.h", "linux/close_range.h",
        "linux/futex.h", "linux/sched/types.h", "linux/fs.h",
        "linux/falloc.h", "linux/memfd.h",
    ];

    // Constants that are C enumerators (no #ifdef possible) or live in headers that clash with glibc's.
    private static readonly string[] KernelOnlyHeaders =
    [
        "linux/io_uring.h", "linux/aio_abi.h", "linux/mount.h", "linux/pidfd.h", "linux/landlock.h", "linux/membarrier.h",
        "linux/ioprio.h",
    ];

    private static readonly string[] KernelOnlyPrefixes =
    [
        "IORING_", "IOSQE_", "IOCB_CMD_", "IO_URING_", "SOCKET_URING_", "IOU_", "SPLICE_F_FD_IN_FIXED",
        "MOUNT_ATTR_", "MOVE_MOUNT_", "OPEN_TREE_", "FSOPEN_", "FSPICK_", "FSMOUNT_", "FSCONFIG_",
        "STATMOUNT_", "LISTMOUNT_", "MNT_ID_REQ_", "LSMT_ROOT", "PIDFD_", "PIDFS_", "LANDLOCK_", "MEMBARRIER_", "IOPRIO_",
    ];

    // Missing on some architectures (memfd_secret: arm), where the binding uses a number the kernel leaves
    // unassigned, so the call fails with ENOSYS.
    private static readonly string[] SyscallsNotOnEveryArchitecture = ["SYS_memfd_secret"];

    // glibc defines it as 1 << 31 (int), the kernel as 1U << 31.
    private static readonly string[] Skipped = ["MS_NOUSER", "errno", "SIGRTMAX", "SIGRTMIN"];

    [Fact]
    public void KernelHeaders_AreRecentEnough()
    {
        using var program = new CProgram();
        program.Include("linux/version.h");
        program.StaticAssert(
            "LINUX_VERSION_CODE >= KERNEL_VERSION(7, 3, 0)",
            "The kernel UAPI headers are older than Linux 7.3. Install them with tools/install-kernel-headers.sh and point C_INCLUDE_PATH at them (see README.md).");
        program.Compile();
    }

    [Fact]
    public void Constants_MatchTheCHeaders()
    {
        using var program = new CProgram();
        program.Define("_GNU_SOURCE");
        foreach (var header in Headers)
        {
            program.Include(header);
        }

        foreach (var property in Bindings.Constants.Where(p => !IsKernelOnly(p.Name) && !IsSyscallNumber(p.Name) && !Skipped.Contains(p.Name)))
        {
            // Only constants the headers define are compared: glibc and the kernel do not define everything the bindings have.
            program.AppendLine($"#ifdef {property.Name}");
            AssertValue(program, property);
            program.AppendLine("#endif");
        }

        program.Compile();
    }

    [Fact]
    public void KernelConstants_MatchTheKernelHeaders()
    {
        using var program = new CProgram();
        program.Include("linux/types.h");
        program.Include("linux/time_types.h");
        foreach (var header in KernelOnlyHeaders)
        {
            program.Include(header);
        }

        // No #ifdef: enumerators are not macros. Every one of these has to exist in the headers.
        foreach (var property in Bindings.Constants.Where(p => IsKernelOnly(p.Name)))
        {
            AssertValue(program, property);
        }

        program.Compile();
    }

    [Fact]
    public void SyscallNumbers_MatchTheKernelHeaders()
    {
        using var program = new CProgram();
        program.Include("asm/unistd.h");
        foreach (var property in Bindings.Constants.Where(p => IsSyscallNumber(p.Name)))
        {
            var nr = "__NR_" + property.Name["SYS_".Length..];
            var optional = SyscallsNotOnEveryArchitecture.Contains(property.Name);
            if (optional)
            {
                program.AppendLine($"#ifdef {nr}");
            }

            program.StaticAssert($"{nr} == {Bindings.GetConstantValue(property)}", $"{property.Name} has unexpected value");
            if (optional)
            {
                program.AppendLine("#endif");
            }
        }

        program.Compile();
    }

    private static void AssertValue(CProgram program, PropertyInfo property) =>
        program.StaticAssert($"{property.Name} == {Bindings.GetConstantValue(property)}", $"{property.Name} has unexpected value");

    private static bool IsKernelOnly(string name) => KernelOnlyPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    private static bool IsSyscallNumber(string name) => name.StartsWith("SYS_", StringComparison.Ordinal);
}
