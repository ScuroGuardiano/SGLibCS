// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class NoTrimTest
{
    // Fails because RemoveLeadingReplacement and RemoveTrailingReplacement default to true
    // and strip the replacements created from leading/trailing spaces even when NoTrim() is set.
    [Fact]
    public void NoTrim_PreservesLeadingAndTrailingWhitespaceReplacements()
    {
        var slugifier = new SlugifierBuilder()
            .NoTrim()
            .Build();

        var slug = slugifier.Slugify("  hello  ");
        Assert.Equal("--hello--", slug);
    }

    // Fails because RemoveLeadingReplacement and RemoveTrailingReplacement default to true
    // and strip the collapsed replacements created from leading/trailing spaces.
    [Fact]
    public void NoTrim_WithCollapseReplacement_PreservesSingleLeadingAndTrailingReplacement()
    {
        var slugifier = new SlugifierBuilder()
            .NoTrim()
            .CollapseReplacement()
            .Build();

        var slug = slugifier.Slugify("  hello  ");
        Assert.Equal("-hello-", slug);
    }
}
