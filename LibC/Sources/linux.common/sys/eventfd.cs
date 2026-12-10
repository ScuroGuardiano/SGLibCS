// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public static partial class LibC
{
    public static int EFD_CLOEXEC => O_CLOEXEC;
    public static int EFD_NONBLOCK => O_NONBLOCK;
    public static int EFD_SEMAPHORE => 1;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int eventfd(uint initval, int flags);
}
