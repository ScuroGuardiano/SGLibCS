// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

// Raw syscalls: glibc only has wrappers since 2.36. A missing syscall fails with ENOSYS.
public static unsafe partial class LibC
{
    /// <summary>Linux 5.3+.</summary>
    public static int pidfd_open(pid_t pid, uint flags)
        => (int)syscall(SYS_pidfd_open, (int)pid, flags);
    /// <summary>Linux 5.1+.</summary>
    public static int pidfd_send_signal(int pidfd, int sig, siginfo_t* info, uint flags)
        => (int)syscall(SYS_pidfd_send_signal, pidfd, sig, info, flags);
    /// <summary>Linux 5.6+.</summary>
    public static int pidfd_getfd(int pidfd, int targetfd, uint flags)
        => (int)syscall(SYS_pidfd_getfd, pidfd, targetfd, flags);
}
