// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Why a LaTeX snippet could not be converted.</summary>
/// <param name="Message">Human-readable error message, without position.</param>
/// <param name="Label">Short description of the error location, e.g. <c>unknown command</c>.</param>
/// <param name="Start">Start of the offending span, in UTF-16 code units (i.e. a <see cref="string"/> index) into the input.</param>
/// <param name="End">End (exclusive) of the offending span, in UTF-16 code units.</param>
/// <param name="Html">The error rendered as HTML (a <c>span</c>/<c>p</c> with class <c>math-core-error</c>), suitable as a fallback.</param>
public sealed record LatexError(string Message, string Label, int Start, int End, string Html)
{
    /// <summary>The offending part of <paramref name="latex"/>, which must be the converted input.</summary>
    public string SpanOf(string latex)
    {
        ArgumentNullException.ThrowIfNull(latex);
        var start = Math.Clamp(Start, 0, latex.Length);
        var end = Math.Clamp(End, start, latex.Length);
        return latex[start..end];
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Start}: {Message}";
}
