// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class CollapseExistingReplacementsTest
{
    private readonly Slugifier _defaultCollapseSlugifier = new SlugifierBuilder()
        .CollapseReplacement()
        .Build();

    private readonly Slugifier _underscoreCollapseSlugifier = new SlugifierBuilder()
        .ReplaceWith('_')
        .CollapseReplacement()
        .Build();

    [Theory]
    [InlineData("a---b", "a-b")]
    [InlineData("Article - Part 1", "article-part-1")]
    [InlineData("foo-!bar", "foo-bar")]
    [InlineData("foo!-bar", "foo-bar")]
    [InlineData("a \uFF0D b", "a-b")]
    public void ShouldCollapseExistingAndFoldedDefaultReplacements(string input, string expected)
    {
        var slug = _defaultCollapseSlugifier.Slugify(input);
        Assert.Equal(expected, slug);
    }

    [Theory]
    [InlineData("a _ b", "a_b")]
    [InlineData("a___b", "a_b")]
    [InlineData("foo_!bar", "foo_bar")]
    public void ShouldCollapseExistingCustomReplacements(string input, string expected)
    {
        var slug = _underscoreCollapseSlugifier.Slugify(input);
        Assert.Equal(expected, slug);
    }
}
