// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Tests;

public abstract class StateTests<TEngine> : IDisposable
    where TEngine : IEngine
{
    private const string Equation = @"\begin{equation}x\end{equation}";

    private readonly ILatexToMathML _converter = TEngine.Create();

    public void Dispose()
    {
        _converter.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Convert_starts_numbering_from_one_every_time()
    {
        Assert.Contains("(1)", _converter.Convert(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
        Assert.Contains("(1)", _converter.Convert(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Global_state_numbers_continuously_until_reset()
    {
        Assert.Contains("(1)", _converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
        Assert.Contains("(2)", _converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
        // A local conversion in between neither sees nor disturbs the global counter.
        Assert.Contains("(1)", _converter.Convert(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
        Assert.Contains("(3)", _converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);

        _converter.ResetGlobalState();

        Assert.Contains("(1)", _converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Backward_references_resolve_with_global_state()
    {
        _converter.ConvertWithGlobalState(@"\begin{equation}E=mc^2\label{einstein}\end{equation}", MathDisplay.Block);

        var result = _converter.ConvertWithGlobalState(@"\eqref{einstein}");

        Assert.Equal(ConversionWarnings.None, result.Warnings);
        Assert.Contains("(1)", result.MathML, StringComparison.Ordinal);
        Assert.Contains("href=\"#einstein\"", result.MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void Undefined_reference_is_a_warning()
    {
        var result = _converter.Convert(@"\eqref{nowhere}");

        Assert.Equal(ConversionWarnings.UndefinedReferences, result.Warnings);
    }

    [Fact]
    public void GlobalGroup_keeps_newcommand_between_global_calls()
    {
        using var converter = TEngine.Create(new() { GlobalGroup = true });

        converter.ConvertWithGlobalState(@"\newcommand{\half}{\frac{1}{2}}");
        Assert.Contains("<mfrac>", converter.ConvertWithGlobalState(@"\half").MathML, StringComparison.Ordinal);

        // Local conversions do not see it ...
        Assert.Throws<LatexConversionException>(() => converter.Convert(@"\half"));

        // ... and neither does the global state after a reset.
        converter.ResetGlobalState();
        Assert.Throws<LatexConversionException>(() => converter.ConvertWithGlobalState(@"\half"));
    }

    [Fact]
    public void Without_GlobalGroup_newcommand_is_local_to_its_snippet()
    {
        _converter.ConvertWithGlobalState(@"\newcommand{\half}{\frac{1}{2}}");

        Assert.Throws<LatexConversionException>(() => _converter.ConvertWithGlobalState(@"\half"));
    }

    [Fact]
    public void ConvertAll_resolves_forward_references_and_reports_errors_per_snippet()
    {
        LatexSnippet[] snippets =
        [
            new(@"\text{see }\eqref{later}"),
            new(@"\frac{"),
            new(@"\begin{equation}a\end{equation}", MathDisplay.Block),
            new(@"\begin{equation}b\label{later}\end{equation}", MathDisplay.Block),
        ];

        var outcomes = _converter.ConvertAll(snippets);

        Assert.Equal(4, outcomes.Count);
        var rendered = outcomes.Select(o => o switch
        {
            ConversionOutcome.Success(var ok) => ok.MathML,
            ConversionOutcome.Failure(var err) => "ERROR: " + err.Message,
        }).ToArray();

        Assert.Contains("(2)", rendered[0], StringComparison.Ordinal); // forward reference to equation 2
        Assert.StartsWith("ERROR: ", rendered[1], StringComparison.Ordinal);
        Assert.Contains("(1)", rendered[2], StringComparison.Ordinal);
        Assert.Contains("(2)", rendered[3], StringComparison.Ordinal);
        Assert.Contains("display=\"block\"", rendered[3], StringComparison.Ordinal);
    }

    [Fact]
    public void ConvertAll_with_no_snippets_returns_empty()
    {
        Assert.Empty(_converter.ConvertAll([]));
    }

    [Fact]
    public void ConvertAll_does_not_touch_global_state()
    {
        _converter.ConvertWithGlobalState(Equation, MathDisplay.Block);
        _converter.ConvertAll([new(Equation, MathDisplay.Block)]);

        Assert.Contains("(2)", _converter.ConvertWithGlobalState(Equation, MathDisplay.Block).MathML, StringComparison.Ordinal);
    }
}

public sealed class NativeStateTests : StateTests<NativeEngine>;

public sealed class WasmStateTests : StateTests<WasmEngine>;
