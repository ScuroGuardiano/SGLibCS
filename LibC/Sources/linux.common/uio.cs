using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public unsafe struct iovec
{
    public void* iov_base { get; set; }
    public size_t iov_len { get; set; }
}

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t readv(int fd, iovec* iov, int iovcnt);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t writev(int fd, iovec* iov, int iovcnt);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t process_vm_readv(pid_t pid, iovec* local_iov, ulong_t liovcnt, iovec* remote_iov, ulong_t riovcnt, ulong_t flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t process_vm_writev(pid_t pid, iovec* local_iov, ulong_t liovcnt, iovec* remote_iov, ulong_t riovcnt, ulong_t flags);
    // loff_t: 64-bit on every platform
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t copy_file_range(int fd_in, long* off_in, int fd_out, long* off_out, size_t len, uint flags);
}
