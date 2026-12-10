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
    public static int sigpause(int sig)
        => __xpg_sigpause(sig);

    [LibraryImport(libc, SetLastError = true)]
    private static partial int __xpg_sigpause(int sig);
}
