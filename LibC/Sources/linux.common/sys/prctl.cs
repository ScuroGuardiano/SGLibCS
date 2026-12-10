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
    // prctl is variadic in C: every argument is passed as unsigned long.
    [LibraryImport(libc, SetLastError = true)]
    public static partial int prctl(int option, ulong_t arg2, ulong_t arg3, ulong_t arg4, ulong_t arg5);
}
