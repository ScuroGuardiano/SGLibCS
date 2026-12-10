// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>A successful conversion.</summary>
/// <param name="MathML">The <c>&lt;math&gt;…&lt;/math&gt;</c> markup.</param>
/// <param name="Warnings">Non-fatal issues.</param>
public sealed record ConversionResult(string MathML, ConversionWarnings Warnings)
{
    /// <inheritdoc/>
    public override string ToString() => MathML;
}
