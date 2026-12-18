using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal static class ErrnoToException
{
    [DoesNotReturn]
    public static void ThrowErrnoException(int errorCode)
    {
        // I CAN'T USE SWITCH BECAUSE CLAUDE CLANKER CODED MY LIBC WRAPPER
        // IN AN ABSURD WAY.
        // TODO: Fix it after LibC wrapper is fixed

        // Alright, technically ENOENT can also mean directory not found
        // but we have no way to know which one it is, so well, it is what it is
        if (errorCode == ENOENT) throw new FileNotFoundException();
        if (errorCode == ENOTDIR) throw new DirectoryNotFoundException();
        if (errorCode == EACCES || errorCode == EPERM)
        {
            throw new UnauthorizedAccessException();
        }

        if (errorCode == EINVAL)
        {
            throw new InvalidOperationException("EINVAL: an argument passed to file syscall was invalid."
                + " It has many meanings in manual, so gl finding what is wrong :)");
        }

        if (errorCode == ENAMETOOLONG) throw new PathTooLongException();
        if (errorCode == ENOMEM) throw new OutOfMemoryException();

        // This one is so funny I must map it to insanely long class name
        if (errorCode == ENFILE) throw new LimitOfTotalSystemWideOpenFilesReachedException();
        if (errorCode == EMFILE) throw new LimitOfTotalPerProcessOpenFilesReachedException();

        if (errorCode == EBADF)
        {
            throw new InvalidOperationException(
                "EBADF: dirfd passed to OpenAt2 syscall is neither AT_FDCWD nor a valid file descriptor.");
        }

        if (errorCode == EAGAIN)
        {
            throw new FileSystemBusyException();
        }

        throw new IOException($"An error occurred: {errorCode}, {Marshal.GetPInvokeErrorMessage(errorCode)}");
    }
}
