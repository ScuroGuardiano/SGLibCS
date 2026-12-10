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
    [LibraryImport(libc, SetLastError = true, EntryPoint = "getrlimit64")]
    public static partial int getrlimit(int resource, rlimit* rlim);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "setrlimit64")]
    public static partial int setrlimit(int resource, rlimit* rlim);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "prlimit64")]
    public static partial int prlimit(pid_t pid, int resource, rlimit* new_limit, rlimit* old_limit);
}
