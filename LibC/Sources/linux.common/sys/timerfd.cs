// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true)]
    public static partial int timerfd_create(int clockid, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int timerfd_settime(int fd, int flags, itimerspec* new_value, itimerspec* old_value);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int timerfd_gettime(int fd, itimerspec* curr_value);
}
