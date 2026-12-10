// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>One LaTeX snippet for <see cref="ILatexToMathML.ConvertAll"/>.</summary>
/// <param name="Latex">The LaTeX source.</param>
/// <param name="Display">Inline or block.</param>
public readonly record struct LatexSnippet(string Latex, MathDisplay Display = MathDisplay.Inline);
