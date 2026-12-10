// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

public struct futex_waitv
{
    public ulong val;
    /// <summary>Address of the futex word.</summary>
    public ulong uaddr;
    public uint flags;
    private uint __reserved;
}

// The futex2 syscalls. Their timeouts are 64-bit on every platform (__kernel_timespec).
public static unsafe partial class LibC
{
    /// <summary>Linux 5.16+.</summary>
    public static int futex_waitv(futex_waitv* waiters, uint nr_futexes, uint flags, __kernel_timespec* timeout, int clockid)
        => (int)syscall(SYS_futex_waitv, waiters, nr_futexes, flags, timeout, clockid);
    /// <summary>Linux 6.7+.</summary>
    public static int futex_wake(void* uaddr, ulong_t mask, int nr, uint flags)
        => (int)syscall(SYS_futex_wake, uaddr, mask.Value, nr, flags);
    /// <summary>Linux 6.7+.</summary>
    public static int futex_wait(void* uaddr, ulong_t val, ulong_t mask, uint flags, __kernel_timespec* timeout, int clockid)
        => (int)syscall(SYS_futex_wait, uaddr, val.Value, mask.Value, flags, timeout, clockid);
    /// <summary>Linux 6.7+. <paramref name="waiters"/> points to two entries: the source and the destination futex.</summary>
    public static int futex_requeue(futex_waitv* waiters, uint flags, int nr_wake, int nr_requeue)
        => (int)syscall(SYS_futex_requeue, waiters, flags, nr_wake, nr_requeue);
}
