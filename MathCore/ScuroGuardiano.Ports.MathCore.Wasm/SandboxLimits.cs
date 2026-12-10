// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Wasm;

/// <summary>
/// Resource limits of the WebAssembly sandbox the converter runs in. They exist because LaTeX
/// input is often user-supplied: without limits, a hostile snippet could make a conversion use
/// unbounded memory or CPU time (OWASP API4:2023 "Unrestricted Resource Consumption").
/// </summary>
public sealed record SandboxLimits
{
    /// <summary>Default limits: 5 s per call, 256 MiB of linear memory per converter.</summary>
    public static SandboxLimits Default { get; } = new();

    /// <summary>No limits at all. Only use this for trusted input.</summary>
    public static SandboxLimits None { get; } = new() { Timeout = null, MaxMemoryBytes = null };

    /// <summary>
    /// Maximum wall-clock time of a single call into the sandbox, enforced with Wasmtime's epoch
    /// interruption (granularity ≈ 10 ms). <see langword="null"/> disables the timeout.
    /// </summary>
    public TimeSpan? Timeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Maximum size of the sandbox's linear memory in bytes. <see langword="null"/> means the
    /// wasm32 maximum of 4 GiB. Values below ~2 MiB are too small to instantiate the module.
    /// </summary>
    public long? MaxMemoryBytes { get; init; } = 256L * 1024 * 1024;

    /// <summary>Throws if a property has an invalid value. Converters call this on construction.</summary>
    public void Validate()
    {
        if (Timeout is { } t)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(t, TimeSpan.Zero, nameof(Timeout));
        }

        if (MaxMemoryBytes is { } m)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(m, nameof(MaxMemoryBytes));
        }
    }
}
