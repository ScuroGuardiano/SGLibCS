using System.Collections.Concurrent;

namespace ScuroGuardiano.Ports.MathCore.Wasm;

/// <summary>
/// Shortcuts for one-off conversions with <see cref="MathCoreOptions.Default"/> and
/// <see cref="SandboxLimits.Default"/> in the Wasm engine. Thread-safe:
/// concurrent callers borrow converters from a small internal pool.
/// </summary>
public static class Latex
{
    private static readonly ConcurrentBag<LatexToMathML> s_pool = [];
    private static readonly int s_maxPooled = Environment.ProcessorCount;

    /// <summary>Converts <paramref name="latex"/> to MathML.</summary>
    /// <inheritdoc cref="LatexToMathML.Convert" path="/exception"/>
    public static string ToMathML(string latex, MathDisplay display = MathDisplay.Inline) =>
        Borrow(c => c.Convert(latex, display)).MathML;

    /// <summary>Converts <paramref name="latex"/> to MathML, or reports why it is invalid.</summary>
    /// <exception cref="MathCoreEngineException">The sandbox hit a limit or trapped.</exception>
    public static ConversionOutcome TryToMathML(string latex, MathDisplay display = MathDisplay.Inline) =>
        Borrow<ConversionOutcome>(c => c.TryConvert(latex, display, out var ok, out var err) ? ok : err);

    private static T Borrow<T>(Func<LatexToMathML, T> use)
    {
        var converter = s_pool.TryTake(out var pooled) ? pooled : new LatexToMathML();
        try
        {
            return use(converter);
        }
        finally
        {
            if (s_pool.Count < s_maxPooled)
            {
                s_pool.Add(converter);
            }
            else
            {
                converter.Dispose();
            }
        }
    }
}
