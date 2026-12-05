using System.Collections.Concurrent;
using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Wasm;

/// <summary>
/// Shortcuts for one-off conversions with <see cref="MathCoreOptions.Default"/> and
/// <see cref="SandboxLimits.Default"/> in the Wasm engine. Thread-safe:
/// concurrent callers borrow converters from a small internal pool.
/// </summary>
public static class Latex
{
    private static readonly ConcurrentBag<LatexToMathML> Pool = [];
    private static readonly int MaxPooled = Environment.ProcessorCount;

    /// <summary>Converts <paramref name="latex"/> to MathML.</summary>
    /// <inheritdoc cref="LatexToMathML.Convert" path="/exception"/>
    public static string ToMathML(string latex, MathDisplay display = MathDisplay.Inline) =>
        Borrow(c => c.Convert(latex, display)).MathML;

    /// <summary>Converts <paramref name="latex"/> to MathML, or reports why it is invalid.</summary>
    /// <exception cref="MathCoreEngineException">The sandbox hit a limit or trapped.</exception>
    public static ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline) =>
        Borrow<ConversionOutcome>(c => c.TryConvert(latex, display, out var result, out var error)
            ? new ConversionOutcome.Success(result)
            : new ConversionOutcome.Failure(error));

    private static T Borrow<T>(Func<LatexToMathML, T> use)
    {
        var converter = Pool.TryTake(out var pooled) ? pooled : new LatexToMathML();
        try
        {
            return use(converter);
        }
        finally
        {
            if (Pool.Count < MaxPooled)
            {
                Pool.Add(converter);
            }
            else
            {
                converter.Dispose();
            }
        }
    }
}
