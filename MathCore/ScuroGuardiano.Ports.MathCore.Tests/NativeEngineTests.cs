// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;
using ScuroGuardiano.Ports.MathCore.Native;

namespace ScuroGuardiano.Ports.MathCore.Tests;

/// <summary>Behaviour specific to the native engine: panics, stack, threads, lifetime.</summary>
public sealed class NativeEngineTests
{
    private const string Equation = @"\begin{equation}x\end{equation}";

    /// <summary>Runs <paramref name="action"/> on a thread with only 256 KiB of stack.</summary>
    private static T OnSmallStackThread<T>(Func<T> action)
    {
        T? result = default;
        Exception? error = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = action();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            },
            maxStackSize: 256 * 1024);
        thread.Start();
        thread.Join();
        return error is null ? result! : throw new InvalidOperationException("Worker thread failed.", error);
    }

    [Fact]
    public void Rust_panic_is_caught_and_reported_with_location()
    {
        using var converter = new LatexToMathML();

        var ex = Assert.Throws<MathCoreEngineException>(() => converter.InvokeTestPanic(global: false));

        Assert.Equal(EngineFailure.Panic, ex.Reason);
        Assert.Contains("math_core_native test panic (shared lock)", ex.Message, StringComparison.Ordinal);
        Assert.Contains("lib.rs", ex.Diagnostics, StringComparison.Ordinal);
        Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);
    }

    [Fact]
    public void Panic_during_global_state_operation_keeps_converter_usable_and_resets_state()
    {
        using var converter = new LatexToMathML();
        converter.ConvertWithGlobalState(Equation, MathDisplay.Block);
        converter.ConvertWithGlobalState(Equation, MathDisplay.Block);

        Assert.Throws<MathCoreEngineException>(() => converter.InvokeTestPanic(global: true));

        // Same contract as the Wasm engine: the global state does not survive an engine failure.
        Assert.Contains("(1)", converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
        Assert.Contains("(2)", converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Deep_nesting_on_a_small_thread_stack_does_not_crash_the_process()
    {
        // ~30 MiB of stack, from a thread that has 256 KiB: the library runs it on a grown stack.
        using var converter = new LatexToMathML();
        var latex = new string('{', 20_000) + "x" + new string('}', 20_000);

        var mathml = OnSmallStackThread(() => converter.Convert(latex).MathML);

        Assert.EndsWith("</math>", mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Recursive_macro_bomb_is_stopped_by_MaxExpansions_without_crashing()
    {
        // 1000 expansions × 40 levels = 40k levels from ~100 bytes of input.
        using var converter = new LatexToMathML();
        var latex = @"\newcommand{\bomb}{" + new string('{', 40) + @"\bomb" + new string('}', 40) + @"}\bomb";

        var ok = OnSmallStackThread(() => converter.TryConvert(latex, MathDisplay.Inline, out _, out _));

        Assert.False(ok);
    }

    [Fact]
    public async Task Fresh_state_conversions_run_in_parallel_on_one_converter()
    {
        using var converter = new LatexToMathML();
        var running = 0;
        var maxRunning = 0;
        var latex = string.Concat(Enumerable.Repeat(@"\frac{a}{b} + \sqrt{x^2} ", 400));
        var workers = Math.Max(2, Environment.ProcessorCount);

        // Dedicated threads (LongRunning) released together: thread pool tasks could queue behind
        // other tests and run one after another, which made this check flaky.
        using var start = new Barrier(workers);
        await Task.WhenAll(Enumerable.Range(0, workers).Select(_ => Task.Factory.StartNew(() =>
        {
            start.SignalAndWait(TestContext.Current.CancellationToken);
            for (var i = 0; i < 20; i++)
            {
                var now = Interlocked.Increment(ref running);
                InterlockedMax(ref maxRunning, now);
                Assert.EndsWith("</math>", converter.Convert(latex).MathML, StringComparison.Ordinal);
                Interlocked.Decrement(ref running);
            }
        }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        // Not a timing guarantee, but with a global lock this could never exceed 1.
        if (Environment.ProcessorCount > 1)
        {
            Assert.True(maxRunning > 1, $"max concurrent calls: {maxRunning}");
        }
    }

    [Fact]
    public async Task Global_state_calls_are_serialized_and_number_every_equation_once()
    {
        using var converter = new LatexToMathML();

        var numbers = await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => Task.Run(() =>
        {
            var mathml = converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML;
            var start = mathml.IndexOf("<mtext>(", StringComparison.Ordinal) + "<mtext>(".Length;
            return int.Parse(mathml[start..mathml.IndexOf(')', start)], System.Globalization.CultureInfo.InvariantCulture);
        })));

        Assert.Equal(Enumerable.Range(1, 64), numbers.Order());
    }

    [Fact]
    public async Task Conversions_survive_concurrent_garbage_collections()
    {
        using var converter = new LatexToMathML();
        using var cts = new CancellationTokenSource();
        var collector = Task.Run(
            () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                }
            },
            TestContext.Current.CancellationToken);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                Assert.Equal($"<math><mn>{(t * 1000) + i}</mn></math>", converter.Convert($"{(t * 1000) + i}").MathML);
            }
        })));
        await cts.CancelAsync();
        await collector;
    }

    [Fact]
    public void Disposed_converter_throws_and_double_dispose_is_fine()
    {
        var converter = new LatexToMathML();
        converter.Dispose();
        converter.Dispose();

        Assert.Throws<ObjectDisposedException>(() => converter.Convert("x"));
        Assert.Throws<ObjectDisposedException>(() => converter.ConvertAll([new("x")]));
        Assert.Throws<ObjectDisposedException>(converter.ResetGlobalState);
    }

    [Fact]
    public void Large_input_converts_accurately()
    {
        using var converter = new LatexToMathML();
        var latex = string.Join('+', Enumerable.Range(0, 5000)); // ~24 KB UTF-16 input

        var mathml = converter.Convert(latex).MathML;

        Assert.Contains("<mn>4999</mn>", mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Invalid_limits_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LatexToMathML(limits: new() { MaxStackBytes = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LatexToMathML(limits: new() { MaxStackBytes = NativeLimits.MaxAllowedStackBytes + 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LatexToMathML(limits: new() { MaxStackBytes = long.MaxValue }));
        using var maxValid = new LatexToMathML(limits: new() { MaxStackBytes = NativeLimits.MaxAllowedStackBytes });
        Assert.Equal("<math><mi>x</mi></math>", maxValid.Convert("x").MathML);
    }

    [Fact]
    public void Global_gdef_and_short_trigger_do_not_crash_on_small_stack_thread()
    {
        // Default GlobalGroup=false: \gdef still persists in GlobalState across calls.
        using var converter = new LatexToMathML();
        var def = @"\gdef\bomb{" + new string('{', 40) + @"\bomb" + new string('}', 40) + "}";
        converter.ConvertWithGlobalState(def);

        var ex = OnSmallStackThread(() =>
            Assert.Throws<LatexConversionException>(() => converter.ConvertWithGlobalState(@"\bomb")));
        Assert.NotEmpty(ex.Error.Message);
    }

    [Fact]
    public void Global_group_newcommand_and_short_trigger_do_not_crash_on_small_stack_thread()
    {
        using var converter = new LatexToMathML(new() { GlobalGroup = true });
        var def = @"\newcommand{\bomb}{" + new string('{', 40) + @"\bomb" + new string('}', 40) + "}";
        converter.ConvertWithGlobalState(def);

        var ex = OnSmallStackThread(() =>
            Assert.Throws<LatexConversionException>(() => converter.ConvertWithGlobalState(@"\bomb")));
        Assert.NotEmpty(ex.Error.Message);
    }

    [Fact]
    public void Configured_recursive_macro_and_short_trigger_do_not_crash_on_small_stack_thread()
    {
        var body = new string('{', 40) + @"\bomb" + new string('}', 40);
        using var converter = new LatexToMathML(new() { Macros = [new("bomb", body)] });

        var ok = OnSmallStackThread(() => converter.TryConvert(@"\bomb", MathDisplay.Inline, out _, out _));

        Assert.False(ok);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        var current = Volatile.Read(ref target);
        while (value > current)
        {
            var seen = Interlocked.CompareExchange(ref target, value, current);
            if (seen == current)
            {
                return;
            }

            current = seen;
        }
    }
}
