// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Tests;

public abstract class ConversionTests<TEngine> : IDisposable
    where TEngine : IEngine
{
    private readonly ILatexToMathML _converter = TEngine.Create();

    public void Dispose()
    {
        _converter.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Converts_a_single_identifier_inline()
    {
        var result = _converter.Convert("x");

        Assert.Equal("<math><mi>x</mi></math>", result.MathML);
        Assert.Equal(ConversionWarnings.None, result.Warnings);
    }

    [Fact]
    public void Block_display_adds_display_attribute()
    {
        var result = _converter.Convert("x", MathDisplay.Block);

        Assert.Equal("<math display=\"block\"><mi>x</mi></math>", result.MathML);
    }

    [Fact]
    public void Empty_input_gives_empty_math_element()
    {
        Assert.Equal("<math></math>", _converter.Convert("").MathML);
    }

    [Fact]
    public void Quadratic_formula_uses_fraction_and_root()
    {
        var mathml = _converter.Convert(@"x = \frac{ - b \pm \sqrt{ b^2 - 4 a c } }{ 2 a }", MathDisplay.Block).MathML;

        Assert.StartsWith("<math display=\"block\">", mathml, StringComparison.Ordinal);
        Assert.Contains("<mfrac>", mathml, StringComparison.Ordinal);
        Assert.Contains("<msqrt>", mathml, StringComparison.Ordinal);
        Assert.Contains("<msup><mi>b</mi><mn>2</mn></msup>", mathml, StringComparison.Ordinal);
        Assert.Contains("±", mathml, StringComparison.Ordinal);
        Assert.EndsWith("</math>", mathml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"\alpha + \beta", "α", "β")]
    [InlineData(@"\int_0^\infty e^{-x^2} dx", "∫", "∞")]
    [InlineData(@"\sum_{n=1}^{N} n", "∑", "<munderover>")]
    [InlineData(@"\mathbb{R}", "ℝ", "<mi>")]
    [InlineData(@"\begin{pmatrix} a & b \\ c & d \end{pmatrix}", "<mtable", "<mtd>")]
    [InlineData(@"f(x) = \begin{cases} 1 & x > 0 \\ 0 & \text{otherwise} \end{cases}", "<mtable", "otherwise")]
    [InlineData(@"\nabla \times \mathbf{E} = -\frac{\partial \mathbf{B}}{\partial t}", "∇", "∂")]
    public void Converts_common_constructs(string latex, string expected1, string expected2)
    {
        var mathml = _converter.Convert(latex, MathDisplay.Block).MathML;

        Assert.Contains(expected1, mathml, StringComparison.Ordinal);
        Assert.Contains(expected2, mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Non_ascii_input_round_trips_through_utf8()
    {
        var mathml = _converter.Convert(@"\text{zażółć gęślą jaźń} + 𝔸 + α").MathML;

        // math-core emits spaces inside \text as U+00A0 so browsers do not collapse them.
        Assert.Contains("zażółć gęślą jaźń", mathml, StringComparison.Ordinal);
        Assert.Contains("𝔸", mathml, StringComparison.Ordinal);
        Assert.Contains("α", mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Output_is_html_escaped()
    {
        var mathml = _converter.Convert(@"a < b \text{<script>}").MathML;

        Assert.DoesNotContain("<script>", mathml, StringComparison.Ordinal);
        Assert.Contains("&lt;", mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Static_helper_converts()
    {
        Assert.Equal("<math><mi>x</mi></math>", TEngine.ToMathML("x"));

        var outcome = TEngine.TryToMathML(@"\frac{");
        var message = outcome switch
        {
            ConversionOutcome.Success(var ok) => ok.MathML,
            ConversionOutcome.Failure(var err) => err.Message,
        };
        Assert.Contains("end of input", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Arguments_are_validated()
    {
        Assert.Throws<ArgumentNullException>(() => _converter.Convert(null!));
        Assert.Throws<ArgumentNullException>(() => _converter.ConvertAll(null!));
        Assert.Throws<ArgumentNullException>(() => _converter.ConvertAll([new LatexSnippet(null!)]));
    }
}

public sealed class NativeConversionTests : ConversionTests<NativeEngine>;

public sealed class WasmConversionTests : ConversionTests<WasmEngine>;
