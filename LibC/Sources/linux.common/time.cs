// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public struct itimerspec
{
    public timespec it_interval;
    public timespec it_value;
}

public struct timespec : IEquatable<timespec>
{
    public time_t tv_sec;
    public long_t tv_nsec;

    public static bool operator ==(timespec v1, timespec v2) => v1.tv_sec == v2.tv_sec && v1.tv_nsec == v2.tv_nsec;
    public static bool operator !=(timespec v1, timespec v2) => !(v1 == v2);

    public override int GetHashCode() => tv_sec.GetHashCode() ^ tv_nsec.GetHashCode();

    public override bool Equals(object? obj)
    {
        if (obj != null && obj is timespec v)
        {
            return this == v;
        }
        else
        {
            return false;
        }
    }

    public bool Equals(timespec v) => this == v;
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
