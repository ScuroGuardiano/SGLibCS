// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using Microsoft.Win32.SafeHandles;

namespace ScuroGuardiano.Ports.MathCore.Native.Interop;

/// <summary>Owns a native converter (<c>Box&lt;Converter&gt;</c>). Release frees it once no call is using it.</summary>
internal sealed class ConverterHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public ConverterHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle()
    {
        NativeMethods.ConverterFree(handle);
        return true;
    }
}
