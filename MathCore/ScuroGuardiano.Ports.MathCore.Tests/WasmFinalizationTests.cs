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

        CreateUndisposed();
        Assert.Equal(before + Count, WasmRuntime.TickerUsers);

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
    private static void CreateUndisposed()
    {
        for (var i = 0; i < Count; i++)
        {
            _ = new LatexToMathML().Convert("x");
        }
    }

    private static void CollectAndFinalize()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
