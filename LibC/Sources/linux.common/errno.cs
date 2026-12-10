// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC;

public static partial class LibC
{
    /// <summary>The <c>errno</c> of the last binding called (they are imported with <c>SetLastError = true</c>).</summary>
    public static int errno
#if NET6_0_OR_GREATER
        => Marshal.GetLastPInvokeError();
#else
        => Marshal.GetLastWin32Error();
#endif
}
