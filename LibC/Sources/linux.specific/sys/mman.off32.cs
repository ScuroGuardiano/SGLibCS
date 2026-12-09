using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true, EntryPoint = "mmap64")]
    public static partial void* mmap(void* addr, size_t length, int prot, int flags, int fd, off_t offset);
}
