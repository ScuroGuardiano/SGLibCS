// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class AllowedCharactersCaseSensitivityTest
{
    private readonly Slugifier _lowercaseAllowedSlugifier = new SlugifierBuilder()
        .WithAllowedCharacters("abc")
        .Build();

    private readonly Slugifier _lowercaseAllowedCollapseSlugifier = new SlugifierBuilder()
        .WithAllowedCharacters("abc")
        .CollapseReplacement()
        .Build();

    private readonly Slugifier _casePreservingUppercaseAllowedSlugifier = new SlugifierBuilder()
        .WithAllowedCharacters("ABC")
        .WithoutLowercaseConversion()
        .Build();

    [Theory]
    [InlineData("ABC", "abc")]
    [InlineData("AbC", "abc")]
    [InlineData("A!B!C", "a-b-c")]
    [InlineData("  A B C  ", "a-b-c")]
    public void ShouldLowercaseBeforeCheckingAllowedCharacters_WithoutCollapse(string input, string expected)
    {
        Assert.Equal(expected, _lowercaseAllowedSlugifier.Slugify(input));
        Assert.Equal(expected, _lowercaseAllowedSlugifier.Slugify(input.AsSpan()));
    }

    [Theory]
    [InlineData("ABC", "abc")]
    [InlineData("A!!B---C", "a-b-c")]
    [InlineData("  A - B - C  ", "a-b-c")]
    public void ShouldLowercaseBeforeCheckingAllowedCharacters_WithCollapse(string input, string expected)
    {
        Assert.Equal(expected, _lowercaseAllowedCollapseSlugifier.Slugify(input));
        Assert.Equal(expected, _lowercaseAllowedCollapseSlugifier.Slugify(input.AsSpan()));
    }

    [Theory]
    [InlineData("ABC", "ABC")]
    [InlineData("AbC", "A-C")]
    [InlineData("abc", "")]
    public void ShouldRespectCaseWhenLowercaseConversionIsDisabled(string input, string expected)
    {
        Assert.Equal(expected, _casePreservingUppercaseAllowedSlugifier.Slugify(input));
        Assert.Equal(expected, _casePreservingUppercaseAllowedSlugifier.Slugify(input.AsSpan()));
    }
}
