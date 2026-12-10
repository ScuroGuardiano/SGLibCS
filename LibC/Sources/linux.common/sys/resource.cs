// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

// rlim_t is 64-bit on every platform: 32-bit platforms use the _FILE_OFFSET_BITS=64 entry points.
public struct rlimit
{
    public ulong rlim_cur;
    public ulong rlim_max;
}

public struct rusage
{
    public timeval ru_utime;
    public timeval ru_stime;
    public long_t ru_maxrss;
    public long_t ru_ixrss;
    public long_t ru_idrss;
    public long_t ru_isrss;
    public long_t ru_minflt;
    public long_t ru_majflt;
    public long_t ru_nswap;
    public long_t ru_inblock;
    public long_t ru_oublock;
    public long_t ru_msgsnd;
    public long_t ru_msgrcv;
    public long_t ru_nsignals;
    public long_t ru_nvcsw;
    public long_t ru_nivcsw;
}

public static unsafe partial class LibC
{
    public static ulong RLIM_INFINITY => ulong.MaxValue;
    public static ulong RLIM_SAVED_MAX => ulong.MaxValue;
    public static ulong RLIM_SAVED_CUR => ulong.MaxValue;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int getrusage(int who, rusage* usage);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int getpriority(int which, uint who);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setpriority(int which, uint who, int prio);
}
