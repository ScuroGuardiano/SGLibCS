// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Tests;

/// <summary>Both engines wrap the same Rust code, so their output must be identical.</summary>
public sealed class CrossEngineTests : IDisposable
{
    private static readonly MathCoreOptions Options = new()
    {
        PrettyPrint = PrettyPrint.Auto,
        Annotation = true,
        Macros = [new("RR", @"\mathbb{R}"), new("vec", @"\mathbf{#1}")],
    };

    private readonly Native.LatexToMathML _native = new(Options);
    private readonly Wasm.LatexToMathML _wasm = new(Options);

    private static readonly string[] CorpusInputs =
    [
        "x",
        @"x = \frac{ - b \pm \sqrt{ b^2 - 4 a c } }{ 2 a }",
        @"\erf ( x ) = \frac{ 2 }{ \sqrt{ \pi } } \int_0^x e^{- t^2} \, dt",
        @"\vec{v} \in \RR^n",
        @"\begin{pmatrix} a & b \\ c & d \end{pmatrix}",
        @"f(x) = \begin{cases} x^2 & x \ge 0 \\ -x & \text{w przeciwnym razie} \end{cases}",
        @"\begin{aligned} a &= b + c \\ d &= e \end{aligned}",
        @"\sum_{n=1}^{\infty} \frac{1}{n^2} = \frac{\pi^2}{6}",
        @"\text{zażółć gęślą jaźń} + 𝔸",
        @"\frac{",
        @"\nosuchcmd",
        @"a < b \text{<script>}",
        "a\0b", // NUL inside the input: passed with an explicit length, rejected by math-core
        "a\uD800b", // lone surrogate: U+FFFD in both engines
        "\uD835\uDD38 + \\nosuchcmd", // surrogate pair before an error: UTF-16 span
    ];

    public static TheoryData<string> Corpus => new(CorpusInputs);

    public void Dispose()
    {
        _native.Dispose();
        _wasm.Dispose();
    }

    [Theory]
    [MemberData(nameof(Corpus))]
    public void Engines_produce_identical_results(string latex)
    {
        foreach (var display in new[] { MathDisplay.Inline, MathDisplay.Block })
        {
            _native.TryConvert(latex, display, out var nativeResult, out var nativeError);
            _wasm.TryConvert(latex, display, out var wasmResult, out var wasmError);

            Assert.Equal(wasmResult, nativeResult);
            Assert.Equal(wasmError, nativeError);
        }
    }

    [Fact]
    public void Engines_produce_identical_batches()
    {
        var snippets = CorpusInputs.Select(latex => new LatexSnippet(latex, MathDisplay.Block)).ToArray();

        Assert.Equal(_wasm.ConvertAll(snippets), _native.ConvertAll(snippets));
    }
}
