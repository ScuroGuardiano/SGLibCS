// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Text;

namespace ScuroGuardiano.LibC;

/// <summary>
/// Detects at run time which newer kernel interfaces the running kernel offers.
/// </summary>
/// <remarks>
/// <para>
/// The bindings are built from the Linux 7.3 UAPI headers, but a process may run on any older kernel. The kernel
/// version does not say what is usable: distributions backport syscalls, and seccomp filters (containers,
/// sandboxes) or sysctls (<c>kernel.io_uring_disabled</c>) block syscalls the kernel has. So every property
/// calls the syscall itself, once, with arguments the kernel rejects before doing anything (unknown flags,
/// an invalid file descriptor), and looks at the error:
/// </para>
/// <list type="bullet">
/// <item><c>ENOSYS</c>: the kernel does not have the syscall, or a filter hides it.</item>
/// <item><c>EPERM</c>: a seccomp filter or a sysctl blocks it (the probes use arguments for which the kernel
/// itself does not answer <c>EPERM</c>).</item>
/// <item>any other error (<c>EINVAL</c>, <c>EBADF</c>, <c>EFAULT</c>, ...): the syscall exists and can be called.</item>
/// </list>
/// <para>
/// A property being <see langword="true"/> means the syscall exists; flags and struct fields added in later
/// kernel versions are still checked by the kernel when you call it (usually with <c>EINVAL</c> or
/// <c>E2BIG</c>). Probes run lazily, at most once each, and are thread-safe.
/// </para>
/// </remarks>
public static unsafe class KernelFeatures
{
    private const uint InvalidFlags = uint.MaxValue;

    private static readonly Lazy<string> _sRelease = new(ReadRelease);
    private static readonly Lazy<bool> _sPidfd = new(() => ProbeFd(() => LibC.pidfd_open(1, InvalidFlags)));
    private static readonly Lazy<bool> _sPidfdSendSignal = new(() => Probe(() => LibC.pidfd_send_signal(-1, 0, null, InvalidFlags)));
    private static readonly Lazy<bool> _sPidfdGetfd = new(() => ProbeFd(() => LibC.pidfd_getfd(-1, -1, InvalidFlags)));
    private static readonly Lazy<bool> _sCloseRange = new(() => Probe(() => LibC.close_range(1, 0, 0)));
    private static readonly Lazy<bool> _sOpenat2 = new(() => ProbeFd(() => LibC.openat2(LibC.AT_FDCWD, null, null, 0)));
    private static readonly Lazy<bool> _sFaccessat2 = new(() => Probe(() => LibC.faccessat2(-1, null, 0, -1)));
    private static readonly Lazy<bool> _sFchmodat2 = new(() => Probe(() => LibC.fchmodat2(-1, null, 0, InvalidFlags)));
    private static readonly Lazy<bool> _sEpollPwait2 = new(() => Probe(() => LibC.epoll_pwait2(-1, null, 0, null, null)));
    private static readonly Lazy<bool> _sIoUring = new(ProbeIoUring);
    private static readonly Lazy<ushort[]> _sIoUringOps = new(ReadIoUringOps);
    private static readonly Lazy<bool> _sMountApi = new(() => ProbeFd(() => LibC.open_tree(-1, null, InvalidFlags)));
    private static readonly Lazy<bool> _sMountSetattr = new(() => Probe(() => LibC.mount_setattr(-1, null, InvalidFlags, null, 0)));
    private static readonly Lazy<bool> _sOpenTreeAttr = new(() => ProbeFd(() => LibC.open_tree_attr(-1, null, InvalidFlags, null, 0)));
    private static readonly Lazy<bool> _sStatmount = new(() => Probe(() => LibC.statmount(null, null, 0, InvalidFlags)));
    private static readonly Lazy<int> _sLandlockAbi = new(ReadLandlockAbi);
    private static readonly Lazy<bool> _sFutexWaitv = new(() => Probe(() => LibC.futex_waitv(null, 0, InvalidFlags, null, 0)));
    private static readonly Lazy<bool> _sFutex2 = new(() => Probe(() => LibC.futex_wake(null, 0, 0, InvalidFlags)));
    private static readonly Lazy<bool> _sProcessMadvise = new(() => Probe(() => (int)LibC.process_madvise(-1, null, 0, 0, InvalidFlags)));
    private static readonly Lazy<bool> _sProcessMrelease = new(() => Probe(() => LibC.process_mrelease(-1, InvalidFlags)));
    private static readonly Lazy<bool> _sMemfdSecret = new(() => ProbeFd(() => LibC.memfd_secret(InvalidFlags)));
    private static readonly Lazy<bool> _sMseal = new(() => Probe(() => LibC.mseal(null, 0, InvalidFlags)));
    private static readonly Lazy<bool> _sCachestat = new(() => Probe(() => LibC.cachestat(uint.MaxValue, null, null, InvalidFlags)));
    private static readonly Lazy<bool> _sXattrat = new(() => Probe(() => LibC.removexattrat(-1, null, InvalidFlags, null)));
    private static readonly Lazy<bool> _sFileAttr = new(() => Probe(() => LibC.file_getattr(-1, null, null, 0, InvalidFlags)));
    private static readonly Lazy<int> _sMembarrier = new(() => Math.Max(0, LibC.membarrier(LibC.MEMBARRIER_CMD_QUERY, 0, 0)));

    /// <summary>The kernel release (<c>uname -r</c>), for diagnostics only: do not decide on features with it.</summary>
    public static string Release => _sRelease.Value;

    /// <summary><see cref="LibC.pidfd_open"/> (Linux 5.3).</summary>
    public static bool PidfdOpen => _sPidfd.Value;
    /// <summary><see cref="LibC.pidfd_send_signal"/> (Linux 5.1).</summary>
    public static bool PidfdSendSignal => _sPidfdSendSignal.Value;
    /// <summary><see cref="LibC.pidfd_getfd"/> (Linux 5.6).</summary>
    public static bool PidfdGetfd => _sPidfdGetfd.Value;
    /// <summary><see cref="LibC.close_range"/> (Linux 5.9).</summary>
    public static bool CloseRange => _sCloseRange.Value;
    /// <summary><see cref="LibC.openat2"/> (Linux 5.6).</summary>
    public static bool Openat2 => _sOpenat2.Value;
    /// <summary><see cref="LibC.faccessat2"/> (Linux 5.8).</summary>
    public static bool Faccessat2 => _sFaccessat2.Value;
    /// <summary><see cref="LibC.fchmodat2"/> (Linux 6.6).</summary>
    public static bool Fchmodat2 => _sFchmodat2.Value;
    /// <summary><see cref="LibC.epoll_pwait2"/> (Linux 5.11).</summary>
    public static bool EpollPwait2 => _sEpollPwait2.Value;

    /// <summary>
    /// io_uring (Linux 5.1) can be set up by this process: <see langword="false"/> also when
    /// <c>kernel.io_uring_disabled</c> or a seccomp filter (the default of several container runtimes) blocks it.
    /// </summary>
    public static bool IoUring => _sIoUring.Value;

    /// <summary>
    /// Whether the kernel supports an io_uring operation (<c>IORING_OP_*</c>), from <c>IORING_REGISTER_PROBE</c>
    /// (Linux 5.6). <see langword="false"/> when io_uring is unavailable.
    /// </summary>
    public static bool IoUringOpSupported(byte op)
    {
        var ops = _sIoUringOps.Value;
        return op < ops.Length && (ops[op] & LibC.IO_URING_OP_SUPPORTED) != 0;
    }

    /// <summary>The new mount API: fsopen, fsconfig, fsmount, fspick, move_mount, open_tree (Linux 5.2).</summary>
    public static bool MountApi => _sMountApi.Value;
    /// <summary><see cref="LibC.mount_setattr"/> (Linux 5.12).</summary>
    public static bool MountSetattr => _sMountSetattr.Value;
    /// <summary><see cref="LibC.open_tree_attr"/> (Linux 6.15).</summary>
    public static bool OpenTreeAttr => _sOpenTreeAttr.Value;
    /// <summary><see cref="LibC.statmount"/> and <see cref="LibC.listmount"/> (Linux 6.8).</summary>
    public static bool Statmount => _sStatmount.Value;

    /// <summary>
    /// The Landlock ABI version (1 = Linux 5.13, 4 = network rules in 6.7, 6 = scoping in 6.12, ...), or 0 when
    /// Landlock is unavailable (not built, disabled at boot, or blocked).
    /// </summary>
    public static int LandlockAbiVersion => _sLandlockAbi.Value;

    /// <summary><see cref="LibC.futex_waitv"/> (Linux 5.16).</summary>
    public static bool FutexWaitv => _sFutexWaitv.Value;
    /// <summary><see cref="LibC.futex_wake"/>, <see cref="LibC.futex_wait"/>, <see cref="LibC.futex_requeue"/> (Linux 6.7).</summary>
    public static bool Futex2 => _sFutex2.Value;

    /// <summary><see cref="LibC.process_madvise"/> (Linux 5.10).</summary>
    public static bool ProcessMadvise => _sProcessMadvise.Value;
    /// <summary><see cref="LibC.process_mrelease"/> (Linux 5.15).</summary>
    public static bool ProcessMrelease => _sProcessMrelease.Value;
    /// <summary><see cref="LibC.memfd_secret"/> (Linux 5.14, enabled at boot with <c>secretmem.enable</c>; not on 32-bit ARM).</summary>
    public static bool MemfdSecret => _sMemfdSecret.Value;
    /// <summary><see cref="LibC.mseal"/> (Linux 6.10, 64-bit only).</summary>
    public static bool Mseal => _sMseal.Value;
    /// <summary><see cref="LibC.cachestat"/> (Linux 6.5).</summary>
    public static bool Cachestat => _sCachestat.Value;
    /// <summary>setxattrat, getxattrat, listxattrat, removexattrat (Linux 6.13).</summary>
    public static bool Xattrat => _sXattrat.Value;
    /// <summary><see cref="LibC.file_getattr"/> and <see cref="LibC.file_setattr"/> (Linux 6.17).</summary>
    public static bool FileAttr => _sFileAttr.Value;

    /// <summary>The <c>MEMBARRIER_CMD_*</c> commands the kernel supports (<c>MEMBARRIER_CMD_QUERY</c>), 0 when membarrier is unavailable.</summary>
    public static int MembarrierCommands => _sMembarrier.Value;

    private static bool Probe(Func<int> call)
    {
        // The probes use arguments the kernel rejects: a success means it accepted them anyway.
        var rv = call();
        if (rv >= 0)
        {
            return true;
        }

        var errno = LibC.errno;
        return errno != LibC.ENOSYS && errno != LibC.EPERM;
    }

    private static bool ProbeFd(Func<int> call)
    {
        var rv = call();
        if (rv >= 0)
        {
            _ = LibC.close(rv);
            return true;
        }

        var errno = LibC.errno;
        return errno != LibC.ENOSYS && errno != LibC.EPERM;
    }

    private static string ReadRelease()
    {
        utsname buf;
        if (LibC.uname(&buf) != 0)
        {
            return "";
        }

        var length = 0;
        while (length < 65 && buf.release[length] != 0)
        {
            length++;
        }

        return Encoding.UTF8.GetString(buf.release, length);
    }

    private static bool ProbeIoUring()
    {
        // entries = 0 is rejected after the io_uring_disabled check and before anything is allocated.
        io_uring_params p = default;
        var fd = LibC.io_uring_setup(0, &p);
        if (fd >= 0)
        {
            _ = LibC.close(fd);
            return true;
        }

        var errno = LibC.errno;
        return errno != LibC.ENOSYS && errno != LibC.EPERM;
    }

    private static ushort[] ReadIoUringOps()
    {
        if (!IoUring)
        {
            return [];
        }

        io_uring_params p = default;
        var fd = LibC.io_uring_setup(1, &p);
        if (fd < 0)
        {
            return [];
        }

        try
        {
            const int MaxOps = 256;
            var uintCount = (sizeof(io_uring_probe) + MaxOps * sizeof(io_uring_probe_op) + sizeof(uint) - 1) / sizeof(uint);
            var buffer = stackalloc uint[uintCount];
            for (var i = 0; i < uintCount; i++)
            {
                buffer[i] = 0;
            }

            var probe = (io_uring_probe*)buffer;
            if (LibC.io_uring_register(fd, LibC.IORING_REGISTER_PROBE, probe, MaxOps) < 0)
            {
                return [];
            }

            var ops = io_uring_probe.ops(probe);
            var flags = new ushort[probe->ops_len];
            for (var i = 0; i < flags.Length; i++)
            {
                if (ops[i].op < flags.Length)
                {
                    flags[ops[i].op] = ops[i].flags;
                }
            }

            return flags;
        }
        finally
        {
            _ = LibC.close(fd);
        }
    }

    private static int ReadLandlockAbi()
    {
        var abi = LibC.landlock_create_ruleset(null, 0, LibC.LANDLOCK_CREATE_RULESET_VERSION);
        return Math.Max(0, abi);
    }
}
