// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;
using ScuroGuardiano.Ports.MathCore.Wasm;
using ScuroGuardiano.Ports.MathCore.Wasm.Interop;

namespace ScuroGuardiano.Ports.MathCore.Tests;

[Collection(NonParallelDefinition.Name)]
public sealed class WasmLifecycleTests
{
    [Fact]
    public void Disposed_converter_throws_on_all_operations_including_empty_ConvertAll()
    {
        var converter = new LatexToMathML();
        converter.Dispose();

        Assert.Throws<ObjectDisposedException>(() => converter.Convert("x"));
        Assert.Throws<ObjectDisposedException>(() => converter.ConvertWithGlobalState("x"));
        Assert.Throws<ObjectDisposedException>(() => converter.TryConvert("x", MathDisplay.Inline, out _, out _));
        Assert.Throws<ObjectDisposedException>(() => converter.ConvertAll([]));
        Assert.Throws<ObjectDisposedException>(() => converter.ConvertAll([new LatexSnippet("x")]));
        Assert.Throws<ObjectDisposedException>(() => converter.ResetGlobalState());
    }

    [Fact]
    public void Disposed_ConvertAll_does_not_enumerate_snippets()
    {
        var converter = new LatexToMathML();
        converter.Dispose();

        var enumerated = false;
        IEnumerable<LatexSnippet> Snippets()
        {
            enumerated = true;
            yield return new LatexSnippet("x");
        }

        Assert.Throws<ObjectDisposedException>(() => converter.ConvertAll(Snippets()));
        Assert.False(enumerated);
    }

    [Fact]
    public async Task Static_pool_enforces_upper_bound_under_concurrency()
    {
        Latex.ClearPool();
        Assert.Equal(0, Latex.PooledCount);

        var concurrency = Math.Max(16, Latex.MaxPooled * 4);
        using var gate = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, concurrency).Select(i => Task.Run(() =>
        {
            gate.Wait();
            return Latex.ToMathML($"x_{{{i}}}");
        })).ToArray();

        gate.Set();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(concurrency, results.Length);
        Assert.InRange(Latex.PooledCount, 1, Latex.MaxPooled);

        Latex.ClearPool();
        Assert.Equal(0, Latex.PooledCount);
    }

    [Fact]
    public void Static_pool_disposes_bloated_instances_and_keeps_small_ones()
    {
        Latex.ClearPool();
        Assert.Equal(0, Latex.PooledCount);

        // A small conversion keeps linear memory well below MaxPooledMemoryBytes and gets pooled.
        Assert.Equal("<math><mi>x</mi></math>", Latex.ToMathML("x"));
        Assert.Equal(1, Latex.PooledCount);

        // A large input grows linear memory past MaxPooledMemoryBytes (16 MiB), so the instance
        // must be disposed instead of returned to the pool.
        var large = new string('x', 1024 * 1024);
        var mathml = Latex.ToMathML(large);
        Assert.StartsWith("<math><mi>x</mi>", mathml, StringComparison.Ordinal);
        Assert.Equal(0, Latex.PooledCount);

        // Confirm directly that a 1 MiB input actually exceeds the pool threshold.
        using var probe = new LatexToMathML();
        Assert.True(probe.MemoryByteLength <= Latex.MaxPooledMemoryBytes);
        _ = probe.Convert(large);
        Assert.True(probe.MemoryByteLength > Latex.MaxPooledMemoryBytes);
    }

    [Fact]
    public void Epoch_ticker_does_not_leak_refcount_when_start_fails()
    {
        var starts = 0;
        var disposed = 0;
        var shouldFail = true;

        var ticker = new WasmRuntime.EpochTicker(() =>
        {
            starts++;
            if (shouldFail)
            {
                throw new InvalidOperationException("simulated timer init failure");
            }

            return new CallbackDisposable(() => disposed++);
        });

        Assert.Throws<InvalidOperationException>(() => ticker.Acquire());
        Assert.Equal(0, ticker.Users);
        Assert.False(ticker.IsRunning);
        Assert.Equal(1, starts);

        shouldFail = false;
        ticker.Acquire();
        Assert.Equal(1, ticker.Users);
        Assert.True(ticker.IsRunning);
        Assert.Equal(2, starts);

        // Second user reuses the running timer without starting a new one.
        ticker.Acquire();
        Assert.Equal(2, ticker.Users);
        Assert.Equal(2, starts);

        ticker.Release();
        Assert.Equal(1, ticker.Users);
        Assert.True(ticker.IsRunning);
        Assert.Equal(0, disposed);

        ticker.Release();
        Assert.Equal(0, ticker.Users);
        Assert.False(ticker.IsRunning);
        Assert.Equal(1, disposed);

        // Extra release is a safe no-op.
        ticker.Release();
        Assert.Equal(0, ticker.Users);
        Assert.Equal(1, disposed);
    }

    [Fact]
    public void Native_load_failure_is_wrapped_as_unavailable_engine_exception()
    {
        Assert.True(WasmRuntime.IsNativeLoadFailure(new DllNotFoundException("libwasmtime")));
        Assert.True(WasmRuntime.IsNativeLoadFailure(new EntryPointNotFoundException("wasmtime_engine_new")));
        Assert.True(WasmRuntime.IsNativeLoadFailure(new BadImageFormatException("wrong arch")));
        Assert.True(WasmRuntime.IsNativeLoadFailure(
            new TypeInitializationException("Wasmtime.Native", new DllNotFoundException("libwasmtime"))));
        Assert.False(WasmRuntime.IsNativeLoadFailure(new InvalidOperationException("other")));

        var inner = new DllNotFoundException("Unable to load shared library 'wasmtime'");
        var wrapped = WasmRuntime.CreateUnavailableException(inner);

        Assert.Equal(EngineFailure.Unavailable, wrapped.Reason);
        Assert.Contains("Wasmtime", wrapped.Message, StringComparison.Ordinal);
        var platformEx = Assert.IsType<PlatformNotSupportedException>(wrapped.InnerException);
        Assert.Same(inner, platformEx.InnerException);
    }

    private sealed class CallbackDisposable(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}
