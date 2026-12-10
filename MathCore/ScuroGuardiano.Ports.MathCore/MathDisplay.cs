// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Whether a formula is rendered inline (<c>$…$</c>) or as a block (<c>$$…$$</c>).</summary>
public enum MathDisplay
{
    /// <summary>Inline equation, like <c>$…$</c> in LaTeX.</summary>
    Inline,

    /// <summary>Block ("display style") equation, like <c>$$…$$</c> in LaTeX. Adds <c>display="block"</c>.</summary>
    Block,
}
