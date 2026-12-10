// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Exceptions;

/// <summary>Why the conversion engine (not the LaTeX) failed.</summary>
public enum EngineFailure
{
    /// <summary>The Wasm engine's timeout elapsed.</summary>
    Timeout,

    /// <summary>The Wasm engine's memory limit was reached.</summary>
    OutOfMemory,

    /// <summary>The Wasm engine's stack overflowed (e.g. absurdly deep nesting).</summary>
    StackOverflow,

    /// <summary>math-core panicked, i.e. hit a bug in math-core or in the wrapper.</summary>
    Panic,

    /// <summary>Any other WebAssembly trap or runtime error (Wasm engine).</summary>
    Trap,

    /// <summary>The engine cannot run here, e.g. there is no native library for this OS/architecture.</summary>
    Unavailable,
}
