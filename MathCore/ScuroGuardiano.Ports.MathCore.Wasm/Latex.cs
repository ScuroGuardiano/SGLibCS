// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Collections.Concurrent;
using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Wasm;

/// <summary>
/// Shortcuts for one-off conversions with <see cref="MathCoreOptions.Default"/> and
/// <see cref="SandboxLimits.Default"/> in the Wasm engine. Thread-safe:
/// concurrent callers borrow converters from a small internal pool.
/// </summary>
/// <remarks>
/// Up to <see cref="Environment.ProcessorCount"/> converters are retained in a process-wide pool
/// (keeping the shared epoch timeout timer active once used). Because WebAssembly linear memory
/// never shrinks, converters whose linear memory grew past the internal recycle threshold (16 MiB)
/// are disposed instead of returned to the pool.
/// </remarks>
public static class Latex
{
    /// <summary>
    /// Maximum linear-memory size of a converter that will be returned to the pool.
    /// Converters that grew past this threshold are disposed so large inputs cannot permanently pin memory.
    /// </summary>
    internal const long MaxPooledMemoryBytes = 16L * 1024 * 1024;

    internal static readonly int MaxPooled = Environment.ProcessorCount;

    private static readonly ConcurrentBag<LatexToMathML> Pool = [];
    private static int _sPooledCount;

    /// <summary>Number of converters currently held in the pool (for tests).</summary>
    internal static int PooledCount => Volatile.Read(ref _sPooledCount);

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

    /// <summary>Drains and disposes all currently pooled converters (for tests).</summary>
    internal static void ClearPool()
    {
        while (Pool.TryTake(out var converter))
        {
            Interlocked.Decrement(ref _sPooledCount);
            converter.Dispose();
        }
    }

    private static T Borrow<T>(Func<LatexToMathML, T> use)
    {
        var converter = TakeOrCreate();
        try
        {
            return use(converter);
        }
        finally
        {
            ReturnOrDispose(converter);
        }
    }

    private static LatexToMathML TakeOrCreate()
    {
        if (Pool.TryTake(out var pooled))
        {
            Interlocked.Decrement(ref _sPooledCount);
            return pooled;
        }

        return new LatexToMathML();
    }

    private static void ReturnOrDispose(LatexToMathML converter)
    {
        if (converter.MemoryByteLength <= MaxPooledMemoryBytes && TryReserveSlot())
        {
            try
            {
                Pool.Add(converter);
                return;
            }
            catch
            {
                Interlocked.Decrement(ref _sPooledCount);
                converter.Dispose();
                throw;
            }
        }

        converter.Dispose();
    }

    private static bool TryReserveSlot()
    {
        while (true)
        {
            var current = Volatile.Read(ref _sPooledCount);
            if (current >= MaxPooled)
            {
                return false;
            }

            if (Interlocked.CompareExchange(ref _sPooledCount, current + 1, current) == current)
            {
                return true;
            }
        }
    }
}
