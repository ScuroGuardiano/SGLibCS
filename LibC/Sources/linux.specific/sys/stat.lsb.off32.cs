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
    public static int stat(byte* path, stat* stat)
        => _stat(0, path, stat);
    public static int fstat(int fd, stat* stat)
        => _fstat(0, fd, stat);
    public static int lstat(byte* path, stat* stat)
        => _lstat(0, path, stat);
    public static int fstatat(int dirfd, byte* path, stat* stat, int flags)
        => _fstatat(0, dirfd, path, stat, flags);
    public static int mknodat(int dirfd, byte* path, mode_t mode, dev_t dev)
        => _mknodat(0, dirfd, path, mode, &dev);
    public static int mknod(byte* path, mode_t mode, dev_t dev)
        => _mknod(0, path, mode, &dev);

    [LibraryImport(libc, SetLastError = true, EntryPoint = "__xmknodat")]
    private static partial int _mknodat(int ver, int dirfd, byte * path, mode_t mode, dev_t* dev);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "__lxstat64")]
    private static partial int _lstat(int ver, byte* path, stat * stat);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "__fxstatat64")]
    private static partial int _fstatat (int ver, int fd, byte* path, stat* stat, int flags);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "__fxstat64")]
    private static partial int _fstat (int ver, int fd, stat* stat);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "__xstat64")]
    private static partial int _stat (int ver, byte* path, stat* stat);
    [LibraryImport(libc, SetLastError = true, EntryPoint = "__xmknod")]
    private static partial int _mknod(int ver, byte* path, mode_t mode, dev_t* dev);
}
