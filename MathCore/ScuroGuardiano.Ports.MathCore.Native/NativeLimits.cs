// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Native;

/// <summary>
/// Limits of the native engine. Unlike the Wasm engine it has no timeout and no memory limit: the
/// conversion runs inside your process like any other native code.
/// </summary>
public sealed record NativeLimits
{
    /// <summary>Maximum permitted value for <see cref="MaxStackBytes"/> (1 GiB).</summary>
    public const long MaxAllowedStackBytes = 1024L * 1024 * 1024;

    /// <summary>Default limits: up to 256 MiB of stack per call.</summary>
    public static NativeLimits Default { get; } = new();

    /// <summary>
    /// Upper bound, in bytes, of the stack one conversion may get (0 to <see cref="MaxAllowedStackBytes"/>).
    /// math-core parses recursively (about 1.5–2.7 KiB of stack per nesting level), and a native
    /// stack overflow cannot be caught: it terminates the process. So each call estimates the stack
    /// its input may need (from the input length, multiplied by <see cref="MathCoreOptions.MaxExpansions"/>
    /// when macros may be defined or expanded from configuration or global state) and, if the
    /// calling thread has less left, runs on a separately allocated stack of that size, capped at
    /// this value. The memory is reserved, not committed: pages are only used as deep as the
    /// conversion actually goes. 0 disables the mechanism.
    /// </summary>
    public long MaxStackBytes { get; init; } = 256L * 1024 * 1024;

    /// <summary>Throws if a property has an invalid value. Converters call this on construction.</summary>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxStackBytes, nameof(MaxStackBytes));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaxStackBytes, MaxAllowedStackBytes, nameof(MaxStackBytes));
    }
}
