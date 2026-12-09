using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public struct timeval
{
    public time_t tv_sec;
    public long_t tv_usec;
}

public struct itimerspec
{
    public timespec it_interval;
    public timespec it_value;
}

/// <summary>
/// The kernel's 64-bit time <c>timespec</c>, used by the syscalls bound with raw <c>syscall()</c> calls
/// (<see cref="LibC.epoll_pwait2"/>, <see cref="LibC.futex_waitv"/>, ...). Unlike <see cref="timespec"/>,
/// it does not overflow in 2038 on 32-bit platforms.
/// </summary>
public struct __kernel_timespec
{
    public long tv_sec;
    public long tv_nsec;
}

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true)]
    public static partial int clock_gettime(int clockid, timespec* tp);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int clock_settime(int clockid, timespec* tp);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int clock_getres(int clockid, timespec* res);
    /// <summary>Returns the error number instead of setting <c>errno</c>.</summary>
    [LibraryImport(libc)]
    public static partial int clock_nanosleep(int clockid, int flags, timespec* request, timespec* remain);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int nanosleep(timespec* request, timespec* remain);
}
