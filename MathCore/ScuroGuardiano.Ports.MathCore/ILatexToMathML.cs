// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Diagnostics.CodeAnalysis;
using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore;

/// <summary>
/// Converts LaTeX math to MathML Core with the Rust <c>math-core</c> crate.
/// </summary>
/// <remarks>
/// Implemented by <c>ScuroGuardiano.Ports.MathCore.Native.LatexToMathML</c> (P/Invoke into a native
/// library) and <c>ScuroGuardiano.Ports.MathCore.Wasm.LatexToMathML</c> (WebAssembly sandbox).
/// Both produce identical output; code written against this interface can switch engines by
/// changing only where the converter is created.
/// </remarks>
public interface ILatexToMathML : IDisposable
{
    /// <summary>The configuration of this converter.</summary>
    MathCoreOptions Options { get; }

    /// <summary>
    /// Converts one snippet. Each call starts from a clean state: equation numbers start at 1 and
    /// <c>\newcommand</c>s from earlier calls are not visible.
    /// </summary>
    /// <exception cref="LatexConversionException">The input is not valid LaTeX.</exception>
    /// <exception cref="MathCoreEngineException">The engine failed (limit, panic, unavailable).</exception>
    ConversionResult Convert(string latex, MathDisplay display = MathDisplay.Inline);

    /// <summary>
    /// Converts one snippet, sharing state with earlier calls of this method: equations are
    /// numbered continuously and <c>\label</c>s accumulate (and, with
    /// <see cref="MathCoreOptions.GlobalGroup"/>, <c>\newcommand</c>s persist).
    /// Reset with <see cref="ResetGlobalState"/>.
    /// </summary>
    /// <exception cref="LatexConversionException">The input is not valid LaTeX.</exception>
    /// <exception cref="MathCoreEngineException">The engine failed (limit, panic, unavailable).</exception>
    ConversionResult ConvertWithGlobalState(string latex, MathDisplay display = MathDisplay.Inline);

    /// <summary>Like <see cref="Convert"/>, but reports invalid LaTeX through <paramref name="latexError"/> instead of throwing.</summary>
    /// <exception cref="MathCoreEngineException">The engine failed (limit, panic, unavailable).</exception>
    bool TryConvert(
        string latex,
        MathDisplay display,
        [NotNullWhen(true)] out ConversionResult? result,
        [NotNullWhen(false)] out LatexError? latexError);

    /// <summary>
    /// Converts a whole document's snippets at once. Unlike repeated calls, this resolves forward
    /// references: an <c>\eqref</c> may point at a <c>\label</c> in a later snippet. Equations are
    /// numbered across the snippets, starting at 1; the global state is not used.
    /// </summary>
    /// <returns>One outcome per snippet, in order; invalid snippets yield a <see cref="LatexError"/>.</returns>
    /// <exception cref="MathCoreEngineException">The engine failed (limit, panic, unavailable).</exception>
    IReadOnlyList<ConversionOutcome> ConvertAll(IEnumerable<LatexSnippet> snippets);

    /// <summary>Resets the equation counter, the labels and the global <c>\newcommand</c>s.</summary>
    void ResetGlobalState();
}
