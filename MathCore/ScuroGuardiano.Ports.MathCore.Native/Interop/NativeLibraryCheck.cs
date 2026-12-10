// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Native.Interop;

/// <summary>Loads the native library once and checks its ABI version.</summary>
internal static class NativeLibraryCheck
{
    private static readonly Lazy<Exception?> LoadError = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Throws <see cref="MathCoreEngineException"/> with <see cref="EngineFailure.Unavailable"/> if the library cannot be used.</summary>
    public static void EnsureAvailable()
    {
        if (LoadError.Value is { } error)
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
