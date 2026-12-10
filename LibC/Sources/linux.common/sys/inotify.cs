// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

/// <summary>Followed by <see cref="len"/> bytes of name (NUL-padded).</summary>
public struct inotify_event
{
    public int wd;
    public uint mask;
    public uint cookie;
    public uint len;
}

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true)]
    public static partial int inotify_init();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int inotify_init1(int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int inotify_add_watch(int fd, byte* pathname, uint mask);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int inotify_rm_watch(int fd, int wd);
}
