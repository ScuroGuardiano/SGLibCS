// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Whether commands such as <c>\coloneqq</c> become dedicated Unicode symbols (<c>≔</c>).</summary>
public enum UnicodeSubstitution
{
    /// <summary>Never substitute; compose the symbol from simpler ones (<c>:</c> + <c>=</c>).</summary>
    Never,

    /// <summary>Substitute wherever the LaTeX <c>unicode-math</c> package would. The default.</summary>
    Conventional,
}
