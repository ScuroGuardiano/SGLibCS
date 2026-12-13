using System.Runtime.InteropServices;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal static class ErrnoToException
{
    public static void ThrowErrnoException(int errorCode)
    {
        // TODO: do better mapping
        throw new IOException($"An error occurred: {errorCode}, {Marshal.GetPInvokeErrorMessage(errorCode)}");
    }
}
