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
    [LibraryImport(libc, SetLastError = true, EntryPoint = "creat64")]
    public static partial int creat(byte* pathname, mode_t mode);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "open64")]
    public static partial int open(byte* pathname, int flags, mode_t mode = default(mode_t));
    [LibraryImport(libc, SetLastError = true, EntryPoint = "openat64")]
    public static partial int openat(int dirfd, byte* pathname, int flags, mode_t mode = default(mode_t));
    [LibraryImport(libc, SetLastError = true, EntryPoint = "posix_fadvise64")]
    public static partial int posix_fadvise(int fd, off_t offset, off_t length, int advice);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "posix_fallocate64")]
    public static partial int posix_fallocate(int fd, off_t offset, off_t length);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "fallocate64")]
    public static partial int fallocate(int fd, int mode, off_t offset, off_t length);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "fcntl64")]
    public static partial int fcntl(int fd, int cmd);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "fcntl64")]
    public static partial int fcntl(int fd, int cmd, int arg);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "fcntl64")]
    public static partial int fcntl(int fd, int cmd, void* arg);
}
