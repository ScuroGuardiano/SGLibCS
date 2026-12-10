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
    public static int strerror_r(int errnum, byte* buf, size_t buflen)
        => _strerror_r(errnum, buf, buflen);

    [LibraryImport(libc, EntryPoint = "__xpg_strerror_r")]
    private static partial int _strerror_r(int errnum, byte* buf, size_t buflen);
}
