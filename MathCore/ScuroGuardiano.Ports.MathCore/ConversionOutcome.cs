// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>
/// Outcome of converting one snippet: <see cref="Success"/> with a <see cref="ConversionResult"/>
/// or <see cref="Failure"/> with a <see cref="LatexError"/>. The hierarchy is closed, so a
/// <c>switch</c> over both cases is exhaustive.
/// </summary>
/// <example>
/// <code>
/// var html = outcome switch
/// {
///     ConversionOutcome.Success(var result) => result.MathML,
///     ConversionOutcome.Failure(var error) => error.Html,
/// };
/// </code>
/// </example>
public closed record ConversionOutcome
{
    /// <summary>The snippet was converted.</summary>
    /// <param name="Result">The MathML and its warnings.</param>
    public sealed record Success(ConversionResult Result) : ConversionOutcome;

    /// <summary>The snippet is not valid LaTeX.</summary>
    /// <param name="Error">Why.</param>
    public sealed record Failure(LatexError Error) : ConversionOutcome;
}
