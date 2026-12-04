using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ScuroGuardiano.Ports.MathCore.Native.Interop;

/// <summary>A payload owned by the native library (<c>McnBuffer</c> in <c>rust/native/src/lib.rs</c>).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct NativeBuffer
{
    public byte* Ptr;
    public nuint Len;
    public nuint Cap;

    public readonly ReadOnlySpan<byte> Span => Ptr is null ? [] : new(Ptr, checked((int)Len));
}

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

/// <summary>P/Invoke declarations of <c>math_core_native</c> (source-generated marshalling, AOT-safe).</summary>
internal static unsafe partial class NativeMethods
{
    /// <summary>Must match <c>ABI_VERSION</c> in <c>rust/native/src/lib.rs</c>.</summary>
    internal const uint ExpectedAbiVersion = 1;

    /// <summary>Resolved as <c>libmath_core_native.so</c>, <c>libmath_core_native.dylib</c> or <c>math_core_native.dll</c>.</summary>
    private const string Library = "math_core_native";

    [LibraryImport(Library, EntryPoint = "mcn_abi_version")]
    internal static partial uint AbiVersion();

    [LibraryImport(Library, EntryPoint = "mcn_converter_new")]
    internal static partial int ConverterNew(byte* config, nuint length, nuint maxStack, out ConverterHandle handle, NativeBuffer* output);

    [LibraryImport(Library, EntryPoint = "mcn_converter_free")]
    internal static partial void ConverterFree(nint handle);

    [LibraryImport(Library, EntryPoint = "mcn_convert")]
    internal static partial int Convert(ConverterHandle handle, byte* latex, nuint length, uint flags, NativeBuffer* output, uint* warnings);

    [LibraryImport(Library, EntryPoint = "mcn_convert_all")]
    internal static partial int ConvertAll(ConverterHandle handle, byte* json, nuint length, NativeBuffer* output);

    [LibraryImport(Library, EntryPoint = "mcn_reset_global_state")]
    internal static partial int ResetGlobalState(ConverterHandle handle, NativeBuffer* output);

    [LibraryImport(Library, EntryPoint = "mcn_buffer_free")]
    internal static partial void BufferFree(NativeBuffer* buffer);

    [LibraryImport(Library, EntryPoint = "mcn_test_panic")]
    internal static partial int TestPanic(ConverterHandle handle, uint global, NativeBuffer* output);
}

/// <summary>Loads the native library once and checks its ABI version.</summary>
internal static class NativeLibraryCheck
{
    private static readonly Lazy<Exception?> s_loadError = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Throws <see cref="MathCoreEngineException"/> with <see cref="EngineFailure.Unavailable"/> if the library cannot be used.</summary>
    public static void EnsureAvailable()
    {
        if (s_loadError.Value is { } error)
        {
            throw new MathCoreEngineException(EngineFailure.Unavailable, error.Message, innerException: error);
        }
    }

    private static Exception? Load()
    {
        try
        {
            var version = NativeMethods.AbiVersion();
            return version == NativeMethods.ExpectedAbiVersion
                ? null
                : new InvalidOperationException(
                    $"The native math-core library has ABI version {version}, expected {NativeMethods.ExpectedAbiVersion}. "
                    + "ScuroGuardiano.Ports.MathCore.Native and its native library are out of sync.");
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return new PlatformNotSupportedException(
                $"The native math-core library could not be loaded on {RuntimeInformation.RuntimeIdentifier} "
                + $"({ex.Message}). Use ScuroGuardiano.Ports.MathCore.Wasm on this platform.",
                ex);
        }
    }
}
