// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using ScuroGuardiano.Ports.MathCore.Exceptions;

namespace ScuroGuardiano.Ports.MathCore.Tests;

public abstract class OptionsTests<TEngine>
    where TEngine : IEngine
{
    private static string Convert(MathCoreOptions options, string latex, MathDisplay display = MathDisplay.Inline)
    {
        using var converter = TEngine.Create(options);
        return converter.Convert(latex, display).MathML;
    }

    [Fact]
    public void XmlNamespace_is_emitted()
    {
        Assert.Equal(
            "<math xmlns=\"http://www.w3.org/1998/Math/MathML\"><mi>x</mi></math>",
            Convert(new() { XmlNamespace = true }, "x"));
    }

    [Fact]
    public void PrettyPrint_always_indents_with_four_spaces_by_default()
    {
        Assert.Equal("<math>\n    <mi>x</mi>\n</math>", Convert(new() { PrettyPrint = PrettyPrint.Always }, "x"));
    }

    [Fact]
    public void PrettyPrint_honours_indentation()
    {
        Assert.Equal(
            "<math>\n\t<mi>x</mi>\n</math>",
            Convert(new() { PrettyPrint = PrettyPrint.Always, Indentation = Indentation.Tab }, "x"));
        Assert.Equal(
            "<math>\n  <mi>x</mi>\n</math>",
            Convert(new() { PrettyPrint = PrettyPrint.Always, Indentation = Indentation.Spaces(2) }, "x"));
    }

    [Fact]
    public void PrettyPrint_auto_only_affects_block_equations()
    {
        var options = new MathCoreOptions { PrettyPrint = PrettyPrint.Auto };

        Assert.DoesNotContain("\n", Convert(options, "x"), StringComparison.Ordinal);
        Assert.Contains("\n", Convert(options, "x", MathDisplay.Block), StringComparison.Ordinal);
    }

    [Fact]
    public void Annotation_embeds_escaped_source()
    {
        var mathml = Convert(new() { Annotation = true }, "a<b");

        Assert.Contains("<semantics>", mathml, StringComparison.Ordinal);
        Assert.Contains("<annotation encoding=\"application/x-tex\">a&lt;b</annotation>", mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_commands_fail_by_default()
    {
        using var converter = TEngine.Create();

        var ex = Assert.Throws<LatexConversionException>(() => converter.Convert(@"\foo"));
        Assert.Contains("foo", ex.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_commands_can_be_ignored_with_warning_and_css_class()
    {
        using var converter = TEngine.Create(new() { IgnoreUnknownCommands = true });
        var result = converter.Convert(@"\foo");
        Assert.Equal(ConversionWarnings.UnknownCommands, result.Warnings);
        Assert.Contains("math-core-unknown-cmd", result.MathML, StringComparison.Ordinal);

        using var custom = TEngine.Create(new() { IgnoreUnknownCommands = true, UnknownCommandCssClass = "oops" });
        Assert.Contains("class=\"oops\"", custom.Convert(@"\foo").MathML, StringComparison.Ordinal);
    }

    [Fact]
    public void UnicodeSubstitution_controls_coloneqq()
    {
        var conventional = Convert(new() { UnicodeSubstitution = UnicodeSubstitution.Conventional }, @"a \coloneqq b");
        var never = Convert(new() { UnicodeSubstitution = UnicodeSubstitution.Never }, @"a \coloneqq b");

        Assert.Contains("≔", conventional, StringComparison.Ordinal);
        Assert.DoesNotContain("≔", never, StringComparison.Ordinal);
        Assert.NotEqual(conventional, never);
    }

    [Fact]
    public void IdPrefix_is_prepended_to_labels()
    {
        var mathml = Convert(new() { IdPrefix = "eq-" }, @"\begin{equation}x\label{first}\end{equation}", MathDisplay.Block);

        Assert.Contains("id=\"eq-first\"", mathml, StringComparison.Ordinal);
    }

    [Fact]
    public void Macros_are_expanded_including_arguments_and_forward_references()
    {
        var options = new MathCoreOptions
        {
            Macros =
            [
                new("vec", @"\mathbf{#1}"),
                new("RRn", @"\RR^n"), // refers to a macro defined later
                new("RR", @"\mathbb{R}"),
            ],
        };

        var mathml = Convert(options, @"\vec{v} \in \RRn");

        Assert.Contains("ℝ", mathml, StringComparison.Ordinal);
        Assert.Contains("<mi>n</mi>", mathml, StringComparison.Ordinal);
        Assert.Contains("𝐯", mathml, StringComparison.Ordinal); // bold v
    }

    [Fact]
    public void Self_recursive_newcommand_is_stopped_by_MaxExpansions()
    {
        using var converter = TEngine.Create();

        var ex = Assert.Throws<LatexConversionException>(() => converter.Convert(@"\newcommand{\a}{\a}\a"));
        Assert.NotEmpty(ex.Error.Message);
    }

    [Fact]
    public void MaxExpansions_limits_macro_chains()
    {
        var macros = new LatexMacro[] { new("a", @"\b"), new("b", @"\c"), new("c", "x") };

        Assert.Contains("<mi>x</mi>", Convert(new() { Macros = macros }, @"\a"), StringComparison.Ordinal);

        using var strict = TEngine.Create(new() { Macros = macros, MaxExpansions = 2 });
        Assert.Throws<LatexConversionException>(() => strict.Convert(@"\a"));
    }

    [Fact]
    public void Invalid_options_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Indentation.Spaces(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Indentation.Spaces(Indentation.MaxSpaceCount + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Indentation.Spaces(int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => TEngine.Create(new() { MaxExpansions = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TEngine.Create(new() { PrettyPrint = (PrettyPrint)42 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TEngine.Create(new() { UnicodeSubstitution = (UnicodeSubstitution)42 }));
        Assert.Throws<ArgumentException>(() => TEngine.Create(new() { Macros = [new(null!, "x")] }));

        using var multiClass = TEngine.Create(new() { IgnoreUnknownCommands = true, UnknownCommandCssClass = "math-err highlight" });
        Assert.Contains("class=\"math-err highlight\"", multiClass.Convert(@"\foo").MathML, StringComparison.Ordinal);
    }
}

public sealed class NativeOptionsTests : OptionsTests<NativeEngine>;

public sealed class WasmOptionsTests : OptionsTests<WasmEngine>;
