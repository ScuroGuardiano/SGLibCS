// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Diagnostics;
using ScuroGuardiano.Ports.MathCore.Exceptions;
using ScuroGuardiano.Ports.MathCore.Wasm;

namespace ScuroGuardiano.Ports.MathCore.Tests;

public sealed class WasmSandboxTests
{
    [Fact]
    public void Rust_panic_becomes_sandbox_exception_with_message_and_converter_recovers()
    {
        using var converter = new LatexToMathML();

        var ex = Assert.Throws<MathCoreEngineException>(() => converter.InvokeTestHook("__mc_test_panic"));

        Assert.Equal(EngineFailure.Panic, ex.Reason);
        Assert.Contains("math_core_wasi test panic", ex.Message, StringComparison.Ordinal);
        Assert.Contains("panicked", ex.Diagnostics, StringComparison.Ordinal);
        Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);
    }

    [Fact]
    public void Runaway_execution_is_interrupted_by_timeout()
    {
        using var converter = new LatexToMathML(limits: new() { Timeout = TimeSpan.FromMilliseconds(200) });

        var sw = Stopwatch.StartNew();
        var ex = Assert.Throws<MathCoreEngineException>(() => converter.InvokeTestHook("__mc_test_spin"));
        sw.Stop();

        Assert.Equal(EngineFailure.Timeout, ex.Reason);
        Assert.InRange(sw.Elapsed, TimeSpan.FromMilliseconds(150), TimeSpan.FromSeconds(3));
        Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);
    }

    [Fact]
    public void Timeout_does_not_fire_for_normal_work()
    {
        using var converter = new LatexToMathML(limits: new() { Timeout = TimeSpan.FromMilliseconds(50) });

        // Many short calls whose total time is well above the timeout: the deadline is per call.
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromMilliseconds(300))
        {
            converter.Convert(@"\frac{a}{b} + \sqrt{c}");
        }
    }

    [Fact]
    public void Input_larger_than_memory_limit_is_rejected_cleanly()
    {
        using var converter = new LatexToMathML(limits: new() { MaxMemoryBytes = 8L * 1024 * 1024 });

        var ex = Assert.Throws<MathCoreEngineException>(() => converter.Convert(new string('x', 16 * 1024 * 1024)));

        Assert.Equal(EngineFailure.OutOfMemory, ex.Reason);
        Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);
    }

    [Fact]
    public void Conversion_exceeding_memory_limit_traps_as_out_of_memory()
    {
        // ~10 bytes of output per input byte: a 4 MiB input needs far more than 24 MiB.
        using var converter = new LatexToMathML(limits: new() { MaxMemoryBytes = 24L * 1024 * 1024 });

        var ex = Assert.Throws<MathCoreEngineException>(() => converter.Convert(new string('x', 4 * 1024 * 1024)));

        Assert.Equal(EngineFailure.OutOfMemory, ex.Reason);
        Assert.Contains("memory allocation of", ex.Diagnostics, StringComparison.Ordinal);
        Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);
    }

    [Fact]
    public void Same_input_succeeds_without_tight_memory_limit()
    {
        using var converter = new LatexToMathML();

        var result = converter.Convert(new string('x', 1024 * 1024));

        Assert.StartsWith("<math><mi>x</mi>", result.MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Absurd_nesting_does_not_take_down_the_process()
    {
        using var converter = new LatexToMathML();
        var latex = new string('{', 200_000) + "x" + new string('}', 200_000);

        // math-core parses recursively; the wasm stack (Wasmtime default: 512 KiB) overflows long
        // before the host's, and the trap is reported instead of crashing the process.
        var ex = Assert.Throws<MathCoreEngineException>(() => converter.Convert(latex));

        Assert.Equal(EngineFailure.StackOverflow, ex.Reason);
        Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);
    }

    [Theory]
    [InlineData("{", "}")]
    [InlineData(@"\frac{1}{", "}")]
    [InlineData(@"\sqrt{", "}")]
    [InlineData(@"\left(", @"\right)")]
    public void Realistic_nesting_depth_fits_the_wasm_stack(string open, string close)
    {
        // Measured limits are roughly 300 (\frac, \sqrt) to 500 ({, \left) levels.
        using var converter = new LatexToMathML();
        var latex = string.Concat(Enumerable.Repeat(open, 100)) + "x" + string.Concat(Enumerable.Repeat(close, 100));

        Assert.EndsWith("</math>", converter.Convert(latex).MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Global_state_is_lost_when_the_sandbox_is_rebuilt()
    {
        using var converter = new LatexToMathML();
        const string equation = @"\begin{equation}x\end{equation}";
        converter.ConvertWithGlobalState(equation, MathDisplay.Block);

        Assert.Throws<MathCoreEngineException>(() => converter.InvokeTestHook("__mc_test_panic"));

        Assert.Contains("(1)", converter.ConvertWithGlobalState(equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Memory_limit_too_small_to_instantiate_fails_in_constructor()
    {
        var ex = Assert.Throws<MathCoreEngineException>(
            () => new LatexToMathML(limits: new() { MaxMemoryBytes = 64 * 1024 }));

        Assert.Equal(EngineFailure.Trap, ex.Reason);
    }

    [Fact]
    public void Invalid_limits_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LatexToMathML(limits: new() { Timeout = TimeSpan.Zero }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LatexToMathML(limits: new() { MaxMemoryBytes = 0 }));
    }

    [Fact]
    public void Disposed_converter_throws()
    {
        var converter = new LatexToMathML();
        converter.Dispose();
        converter.Dispose(); // idempotent

        Assert.Throws<ObjectDisposedException>(() => converter.Convert("x"));
    }

    [Fact]
    public async Task Shared_converter_is_thread_safe()
    {
        using var converter = new LatexToMathML();

        var tasks = Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 200; i++)
            {
                var n = (t * 1000) + i;
                var mathml = converter.Convert($"{n}^2").MathML;
                Assert.Equal($"<math><msup><mn>{n}</mn><mn>2</mn></msup></math>", mathml);
            }
        }));

        await Task.WhenAll(tasks);
    }

    [Fact]
    public async Task Static_helper_is_thread_safe()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 64).Select(i => Task.Run(() => Latex.ToMathML($"a_{{{i}}}"))));

        for (var i = 0; i < results.Length; i++)
        {
            Assert.Equal($"<math><msub><mi>a</mi><mn>{i}</mn></msub></math>", results[i]);
        }
    }

    [Fact]
    public void Consecutive_large_conversions_do_not_exhaust_memory_from_retained_payload()
    {
        // Measure the exact linear memory a single 512 KiB conversion (~5 MiB MathML) needs, then
        // verify repeated conversions succeed within that same ceiling without needing extra growth.
        var input = new string('x', 512 * 1024);
        long singleCallBytes;
        using (var probe = new LatexToMathML())
        {
            _ = probe.Convert(input);
            singleCallBytes = probe.MemoryByteLength;
        }

        using var converter = new LatexToMathML(limits: new() { MaxMemoryBytes = singleCallBytes });
        for (var i = 0; i < 6; i++)
        {
            var result = converter.Convert(input);
            Assert.StartsWith("<math><mi>x</mi>", result.MathML, StringComparison.Ordinal);
            Assert.EndsWith("</math>", result.MathML, StringComparison.Ordinal);
        }

        Assert.Equal(singleCallBytes, converter.MemoryByteLength);
    }

    [Fact]
    public void Short_timeout_never_leaks_raw_trap_exception()
    {
        // Repeatedly construct and call converters under a very short timeout; any timeout must
        // surface as MathCoreEngineException(Timeout), never as a raw Wasmtime.TrapException.
        var limits = new SandboxLimits { Timeout = TimeSpan.FromMilliseconds(10) };
        for (var i = 0; i < 5; i++)
        {
            try
            {
                using var converter = new LatexToMathML(limits: limits);
                Assert.Equal("<math><mi>x</mi></math>", converter.Convert("x").MathML);

                var ex = Assert.Throws<MathCoreEngineException>(() => converter.InvokeTestHook("__mc_test_spin"));
                Assert.Equal(EngineFailure.Timeout, ex.Reason);
            }
            catch (MathCoreEngineException ex) when (ex.Reason == EngineFailure.Timeout)
            {
                // Acceptable if the 10 ms deadline elapsed during module instantiation or init.
            }
        }
    }

    [Fact]
    public void Payload_bounds_validation_rejects_overflow_and_out_of_bounds()
    {
        const long memorySize = 4L * 1024 * 1024;

        Assert.Equal(0, Wasm.Interop.WasmSandbox.ValidatePayloadBounds(0, 0, memorySize));
        Assert.Equal(0, Wasm.Interop.WasmSandbox.ValidatePayloadBounds(uint.MaxValue, 0, memorySize));
        Assert.Equal(128, Wasm.Interop.WasmSandbox.ValidatePayloadBounds(1024, 128, memorySize));

        // Valid in-bounds payload with length >= 2 GiB (e.g. under SandboxLimits.None) is OOM.
        var oom = Assert.Throws<MathCoreEngineException>(
            () => Wasm.Interop.WasmSandbox.ValidatePayloadBounds(0, (uint)int.MaxValue + 1u, 4L * 1024 * 1024 * 1024));
        Assert.Equal(EngineFailure.OutOfMemory, oom.Reason);

        // Corrupted out-of-bounds descriptor with length >= 2 GiB must Trap (poisoning the sandbox).
        var corruptedLarge = Assert.Throws<MathCoreEngineException>(
            () => Wasm.Interop.WasmSandbox.ValidatePayloadBounds(0, (uint)int.MaxValue + 1u, memorySize));
        Assert.Equal(EngineFailure.Trap, corruptedLarge.Reason);

        var oob = Assert.Throws<MathCoreEngineException>(
            () => Wasm.Interop.WasmSandbox.ValidatePayloadBounds((uint)memorySize - 4u, 8u, memorySize));
        Assert.Equal(EngineFailure.Trap, oob.Reason);

        var wrap = Assert.Throws<MathCoreEngineException>(
            () => Wasm.Interop.WasmSandbox.ValidatePayloadBounds(uint.MaxValue - 2u, 16u, memorySize));
        Assert.Equal(EngineFailure.Trap, wrap.Reason);
    }
}
