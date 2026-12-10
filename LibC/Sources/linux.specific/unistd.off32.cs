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
    [LibraryImport(libc, SetLastError = true, EntryPoint = "lseek64")]
    public static partial off_t lseek(int fd, off_t offset, int whence);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "pread64")]
    public static partial ssize_t pread(int fd, void* buf, size_t count, off_t offset);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "pwrite64")]
    public static partial ssize_t pwrite(int fd, void* buf, size_t count, off_t offset);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "truncate64")]
    public static partial int truncate(byte* path, off_t length);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "ftruncate64")]
    public static partial int ftruncate(int fd, off_t length);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "lockf64")]
    public static partial int lockf(int fd, int cmd, off_t len);
}
