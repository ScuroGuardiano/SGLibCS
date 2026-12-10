// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Native;

/// <summary>
/// Shortcuts for one-off conversions with <see cref="MathCoreOptions.Default"/> in the native
/// engine. Thread-safe: all callers share one converter, whose fresh-state conversions run in
/// parallel.
/// </summary>
public static class Latex
{
    private static readonly Lazy<LatexToMathML> Shared = new(() => new LatexToMathML());

    /// <summary>Converts <paramref name="latex"/> to MathML.</summary>
    /// <inheritdoc cref="ILatexToMathML.Convert" path="/exception"/>
    public static string ToMathML(string latex, MathDisplay display = MathDisplay.Inline) =>
        Shared.Value.Convert(latex, display).MathML;

    /// <summary>Converts <paramref name="latex"/> to MathML, or reports why it is invalid.</summary>
    /// <exception cref="MathCoreEngineException">The engine failed (panic, unavailable).</exception>
    public static ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline) =>
        Shared.Value.TryConvert(latex, display, out var result, out var error)
            ? new ConversionOutcome.Success(result)
            : new ConversionOutcome.Failure(error);
}
