// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Tests;

public abstract class ErrorTests<TEngine> : IDisposable
    where TEngine : IEngine
{
    private readonly ILatexToMathML _converter = TEngine.Create();

    public void Dispose()
    {
        _converter.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Unknown_command_reports_span_label_and_html()
    {
        const string latex = @"x + \nosuchcmd";

        var ex = Assert.Throws<LatexConversionException>(() => _converter.Convert(latex));

        Assert.Equal(latex, ex.Latex);
        Assert.Equal(@"\nosuchcmd", ex.Error.SpanOf(latex));
        Assert.Equal("unknown command", ex.Error.Label);
        Assert.Contains("math-core-error", ex.Error.Html, StringComparison.Ordinal);
        Assert.StartsWith("<span", ex.Error.Html, StringComparison.Ordinal);
        Assert.Contains("position 4", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Block_errors_render_as_paragraph()
    {
        Assert.False(_converter.TryConvert(@"\nosuchcmd", MathDisplay.Block, out _, out var error));
        Assert.StartsWith("<p", error.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ż")] // 2 bytes in UTF-8, 1 UTF-16 code unit
    [InlineData("𝔸")] // 4 bytes in UTF-8, 2 UTF-16 code units (surrogate pair)
    [InlineData("€ż𝔸ą")]
    public void Error_positions_are_utf16_indices(string prefix)
    {
        var latex = $@"\text{{{prefix}}} {prefix} \nosuchcmd";

        Assert.False(_converter.TryConvert(latex, MathDisplay.Inline, out _, out var error));

        Assert.Equal(latex.IndexOf(@"\nosuchcmd", StringComparison.Ordinal), error.Start);
        Assert.Equal(@"\nosuchcmd", error.SpanOf(latex));
    }

    [Fact]
    public void Unclosed_group_is_reported_at_end_of_input()
    {
        const string latex = @"\frac{a}{b";

        Assert.False(_converter.TryConvert(latex, MathDisplay.Inline, out var result, out var error));

        Assert.Null(result);
        Assert.Equal(latex.Length, error.Start);
        Assert.Contains("end of input", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TryConvert_succeeds_for_valid_input()
    {
        Assert.True(_converter.TryConvert("y", MathDisplay.Inline, out var result, out var error));
        Assert.Null(error);
        Assert.Equal("<math><mi>y</mi></math>", result.MathML);
    }

    [Fact]
    public void Lone_surrogates_do_not_break_conversion()
    {
        // Invalid UTF-16 becomes U+FFFD on the way to UTF-8 (same length in UTF-16, so error
        // offsets stay valid); it must not reach the sandbox as invalid UTF-8.
        Assert.Equal("<math><mi>a</mi><mi>�</mi><mi>b</mi></math>", _converter.Convert("a\uD800b").MathML);
        Assert.Equal("<math><mi>�</mi></math>", _converter.Convert("\uDC00").MathML);
    }

    [Fact]
    public void Converter_stays_usable_after_errors()
    {
        for (var i = 0; i < 20; i++)
        {
            Assert.Throws<LatexConversionException>(() => _converter.Convert(@"\frac{"));
        }

        Assert.Equal("<math><mn>1</mn></math>", _converter.Convert("1").MathML);
    }

    [Fact]
    public void Macro_with_unknown_command_fails_in_constructor()
    {
        var options = new MathCoreOptions { Macros = [new("ok", "x"), new("bad", @"y + \nosuchcmd")] };

        var ex = Assert.Throws<MacroDefinitionException>(() => TEngine.Create(options));

        Assert.Equal(1, ex.MacroIndex);
        Assert.Equal("bad", ex.MacroName);
        Assert.Equal(@"y + \nosuchcmd", ex.Definition);
        Assert.Equal(@"\nosuchcmd", ex.Error.SpanOf(ex.Definition));
    }

    [Fact]
    public void Macro_with_invalid_name_fails()
    {
        var ex = Assert.Throws<MacroDefinitionException>(
            () => TEngine.Create(new() { Macros = [new("not a name", "x")] }));

        Assert.Equal(0, ex.MacroIndex);
        Assert.Equal("not a name", ex.MacroName);
    }
}

public sealed class NativeErrorTests : ErrorTests<NativeEngine>;

public sealed class WasmErrorTests : ErrorTests<WasmEngine>;
