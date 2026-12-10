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
    [LibraryImport(libc, SetLastError = true, EntryPoint = "statvfs64")]
    public static partial int statvfs(byte* path, statvfs* buf);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "fstatvfs64")]
    public static partial int fstatvfs(int fd, statvfs* buf);
}
