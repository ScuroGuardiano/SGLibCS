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
    [LibraryImport(libc)]
    public static partial byte* ctermid(byte* s);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int renameat2(int olddirfd, byte* oldpath, int newdirfd, byte* newpath, uint flags);
}
