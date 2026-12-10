// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Internal;

/// <summary>Status codes of both FFI layers (<c>Status</c> in <c>rust/shim/src/lib.rs</c>).</summary>
internal enum NativeStatus
{
    Ok = 0,
    LatexError = 1,
    MacroError = 2,
    InvalidArgument = 3,
    InvalidHandle = 4,
    Panic = 5,
}
