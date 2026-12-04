namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Non-fatal issues found during a conversion.</summary>
[Flags]
public enum ConversionWarnings
{
    /// <summary>No warnings.</summary>
    None = 0,

    /// <summary>An <c>\eqref</c> pointed at a label that does not exist.</summary>
    UndefinedReferences = 1,

    /// <summary>Unknown commands were rendered as text (only with <see cref="MathCoreOptions.IgnoreUnknownCommands"/>).</summary>
    UnknownCommands = 2,
}

/// <summary>A successful conversion.</summary>
/// <param name="MathML">The <c>&lt;math&gt;…&lt;/math&gt;</c> markup.</param>
/// <param name="Warnings">Non-fatal issues.</param>
public sealed record ConversionResult(string MathML, ConversionWarnings Warnings)
{
    /// <inheritdoc/>
    public override string ToString() => MathML;
}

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

/// <summary>One LaTeX snippet for <see cref="ILatexToMathML.ConvertAll"/>.</summary>
/// <param name="Latex">The LaTeX source.</param>
/// <param name="Display">Inline or block.</param>
public readonly record struct LatexSnippet(string Latex, MathDisplay Display = MathDisplay.Inline);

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
