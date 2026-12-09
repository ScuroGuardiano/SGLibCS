using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC;

public static partial class LibC
{
    public static unsafe int errno
        // errno captured by the LibraryImport stub (SetLastError = true)
        => Marshal.GetLastPInvokeError();
}
