// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Runtime.CompilerServices;
using ScuroGuardiano.Ports.MathCore.Wasm;
using ScuroGuardiano.Ports.MathCore.Wasm.Interop;

namespace ScuroGuardiano.Ports.MathCore.Tests;

[Collection(NonParallelDefinition.Name)]
public sealed class WasmFinalizationTests
{
    private const int Count = 20;

    [Fact]
    public void Undisposed_converters_are_released_by_the_finalizer()
    {
        // Flush garbage left by other tests first, so only our converters change the count.
        CollectAndFinalize();
        var before = WasmRuntime.TickerUsers;

        CreateAndVerifyUndisposed(before);

        CollectAndFinalize();
        Assert.Equal(before, WasmRuntime.TickerUsers);
    }

    [Fact]
    public void Disposed_converters_release_the_ticker_once()
    {
        var before = WasmRuntime.TickerUsers;
        var converter = new LatexToMathML();
        converter.Dispose();
        converter.Dispose();
        CollectAndFinalize();

        Assert.Equal(before, WasmRuntime.TickerUsers);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateAndVerifyUndisposed(int before)
    {
        var converters = new List<LatexToMathML>(Count);
        for (var i = 0; i < Count; i++)
        {
            var converter = new LatexToMathML();
            _ = converter.Convert("x");
            converters.Add(converter);
        }

        Assert.Equal(before + Count, WasmRuntime.TickerUsers);
        GC.KeepAlive(converters);
    }

    private static void CollectAndFinalize()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
