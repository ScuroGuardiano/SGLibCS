// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Exceptions;

/// <summary>
/// The conversion engine failed. The input was not necessarily invalid LaTeX: it hit a resource
/// limit of the Wasm sandbox, a bug (panic), or the engine is not available on this platform.
/// </summary>
/// <remarks>
/// <para>
/// Wasm: the sandbox is discarded and transparently recreated on the next call, which also resets
/// the global state (equation numbers, labels, <c>\newcommand</c>s).
/// </para>
/// <para>
/// Native: a panic is caught at the library boundary and the converter stays usable. If the panic
/// interrupted a global-state operation, the global state is reset.
/// </para>
/// </remarks>
public sealed class MathCoreEngineException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    internal MathCoreEngineException(EngineFailure reason, string message, string? diagnostics = null, Exception? innerException = null)
        : base(message, innerException!)
    {
        Reason = reason;
        Diagnostics = diagnostics;
    }

    /// <summary>What went wrong.</summary>
    public EngineFailure Reason { get; }

    /// <summary>Extra details, e.g. the Rust panic message and location, if any.</summary>
    public string? Diagnostics { get; }
}
