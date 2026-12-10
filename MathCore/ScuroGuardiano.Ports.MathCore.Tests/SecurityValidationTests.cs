// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

using System.Xml.Linq;

namespace ScuroGuardiano.Ports.MathCore.Tests;

/// <summary>Security and input-validation tests that run against both Native and Wasm engines.</summary>
public abstract class SecurityValidationTests<TEngine>
    where TEngine : IEngine
{
    [Theory]
    [InlineData("x\"><script>alert(1)</script><span class=\"")]
    [InlineData("x' onclick='alert(1)")]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a&b")]
    [InlineData("a\nb")]
    [InlineData("a\rb")]
    [InlineData("a\tb")]
    [InlineData("a\0b")]
    public void UnknownCommandCssClass_rejects_html_unsafe_and_control_characters(string badClass)
    {
        var ex = Assert.Throws<ArgumentException>(() => TEngine.Create(new() { UnknownCommandCssClass = badClass }));
        Assert.Equal(nameof(MathCoreOptions.UnknownCommandCssClass), ex.ParamName);
    }

    [Theory]
    [InlineData("x\" onclick=\"alert(1)\" data-x=\"")]
    [InlineData("x' onclick='alert(1)")]
    [InlineData("eq<1>")]
    [InlineData("eq&1")]
    [InlineData("eq 1")]
    [InlineData("eq\t1")]
    [InlineData("eq\n1")]
    [InlineData("eq\01")]
    public void IdPrefix_rejects_html_unsafe_whitespace_and_control_characters(string badPrefix)
    {
        var ex = Assert.Throws<ArgumentException>(() => TEngine.Create(new() { IdPrefix = badPrefix }));
        Assert.Equal(nameof(MathCoreOptions.IdPrefix), ex.ParamName);
    }

    [Fact]
    public void Unknown_command_with_angle_bracket_produces_well_formed_xml()
    {
        using var converter = TEngine.Create(new()
        {
            IgnoreUnknownCommands = true,
            Annotation = true,
            UnknownCommandCssClass = "unknown-cmd warn",
        });

        var result = converter.Convert(@"\< + \foo + \<");

        Assert.Equal(ConversionWarnings.UnknownCommands, result.Warnings);
        Assert.Contains(@"<merror class=""unknown-cmd warn""><mtext>\&lt;</mtext></merror>", result.MathML, StringComparison.Ordinal);
        Assert.DoesNotContain(@"<mtext>\<</mtext>", result.MathML, StringComparison.Ordinal);

        // Must parse cleanly as strict XML.
        var doc = XDocument.Parse(result.MathML);
        Assert.Equal("math", doc.Root?.Name.LocalName);
        Assert.Contains(doc.Descendants("mtext"), e => e.Value == @"\<");

        // Same for ConvertAll.
        var outcomes = converter.ConvertAll([new LatexSnippet(@"\<")]);
        var success = Assert.IsType<ConversionOutcome.Success>(outcomes[0]);
        var batchDoc = XDocument.Parse(success.Result.MathML);
        Assert.Contains(batchDoc.Descendants("mtext"), e => e.Value == @"\<");
    }

    [Fact]
    public void Invalid_MathDisplay_enum_is_rejected_everywhere()
    {
        const MathDisplay invalid = (MathDisplay)42;
        using var converter = TEngine.Create();

        Assert.Throws<ArgumentOutOfRangeException>(() => converter.Convert("x", invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => converter.ConvertWithGlobalState("x", invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => converter.TryConvert("x", invalid, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => converter.ConvertAll([new LatexSnippet("x", invalid)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => TEngine.ToMathML("x", invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => TEngine.TryToMathML("x", invalid));
    }

    [Fact]
    public void Indentation_Spaces_rejects_excessive_counts_and_accepts_maximum()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Indentation.Spaces(Indentation.MaxSpaceCount + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Indentation.Spaces(int.MaxValue));

        var max = Indentation.Spaces(Indentation.MaxSpaceCount);
        using var converter = TEngine.Create(new() { PrettyPrint = PrettyPrint.Always, Indentation = max });
        var mathml = converter.Convert("x").MathML;
        Assert.Contains("\n" + new string(' ', Indentation.MaxSpaceCount) + "<mi>x</mi>", mathml, StringComparison.Ordinal);
    }
}

public sealed class NativeSecurityValidationTests : SecurityValidationTests<NativeEngine>;

public sealed class WasmSecurityValidationTests : SecurityValidationTests<WasmEngine>;
