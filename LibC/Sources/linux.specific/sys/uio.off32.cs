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
    [LibraryImport(libc, SetLastError = true, EntryPoint = "preadv64")]
    public static partial ssize_t preadv(int fd, iovec* iov, int iovcnt, off_t offset);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "pwritev64")]
    public static partial ssize_t pwritev(int fd, iovec* iov, int iovcnt, off_t offset);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "preadv64v2")]
    public static partial ssize_t preadv2(int fd, iovec* iov, int iovcnt, off_t offset, int flags);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "pwritev64v2")]
    public static partial ssize_t pwritev2(int fd, iovec* iov, int iovcnt, off_t offset, int flags);
}
