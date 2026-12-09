using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

/// <summary>Argument of <see cref="LibC.setxattrat"/> and <see cref="LibC.getxattrat"/>.</summary>
public struct xattr_args
{
    /// <summary>Address of the value buffer.</summary>
    public ulong value;
    public uint size;
    public uint flags;
}

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setxattr(byte* path, byte* name, void* value, size_t size, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int lsetxattr(byte* path, byte* name, void* value, size_t size, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fsetxattr(int fd, byte* name, void* value, size_t size, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t getxattr(byte* path, byte* name, void* value, size_t size);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t lgetxattr(byte* path, byte* name, void* value, size_t size);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t fgetxattr(int fd, byte* name, void* value, size_t size);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t listxattr(byte* path, byte* list, size_t size);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t llistxattr(byte* path, byte* list, size_t size);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t flistxattr(int fd, byte* list, size_t size);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int removexattr(byte* path, byte* name);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int lremovexattr(byte* path, byte* name);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fremovexattr(int fd, byte* name);

    /// <summary>Linux 6.13+ (raw syscall).</summary>
    public static int setxattrat(int dfd, byte* pathname, uint at_flags, byte* name, xattr_args* args, size_t size)
        => (int)syscall(SYS_setxattrat, dfd, pathname, at_flags, name, args, size);
    /// <summary>Linux 6.13+ (raw syscall).</summary>
    public static ssize_t getxattrat(int dfd, byte* pathname, uint at_flags, byte* name, xattr_args* args, size_t size)
        => syscall(SYS_getxattrat, dfd, pathname, at_flags, name, args, size);
    /// <summary>Linux 6.13+ (raw syscall).</summary>
    public static ssize_t listxattrat(int dfd, byte* pathname, uint at_flags, byte* list, size_t size)
        => syscall(SYS_listxattrat, dfd, pathname, at_flags, list, size);
    /// <summary>Linux 6.13+ (raw syscall).</summary>
    public static int removexattrat(int dfd, byte* pathname, uint at_flags, byte* name)
        => (int)syscall(SYS_removexattrat, dfd, pathname, at_flags, name);
}
