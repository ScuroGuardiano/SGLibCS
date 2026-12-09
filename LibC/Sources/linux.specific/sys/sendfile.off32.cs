using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public static unsafe partial class LibC
{
    [LibraryImport(libc, SetLastError = true, EntryPoint = "sendfile64")]
    public static partial ssize_t sendfile(int out_fd, int in_fd, off_t* offset, size_t count);
}
