// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class NoTrimTest
{
    /// <summary>
    /// Without disabling replacement trimming when white space is not in allowed characters, it will be trimmed anyway.
    /// For reason <see cref="SlugifierBuilder.NoTrim"/> documentation.
    /// </summary>
    [Fact]
    public void NoTrim_DefaultBehaviour()
    {
        var slugifier = new SlugifierBuilder()
            .NoTrim()
            .Build();

        var slug = slugifier.Slugify("  hello  ");
        Assert.Equal("hello", slug);
    }

    [Fact]
    public void NoTrim_DisabledReplacementTrimming()
    {
        var slugifier = new SlugifierBuilder()
            .NoTrim()
            .WithoutRemovingLeadingReplacements()
            .WithoutRemovingTrailingReplacements()
            .Build();

        var slug = slugifier.Slugify("  hello  ");
        Assert.Equal("--hello--", slug);
    }


    [Fact]
    public void NoTrim_SpaceAllowed()
    {
        var slugifier = new SlugifierBuilder()
            .NoTrim()
            .WithAllowedCharacters(" -_hello")
            .Build();

        var slug = slugifier.Slugify("  hello  ");
        Assert.Equal("  hello  ", slug);
    }

    /// <summary>
    /// In this case spaces get replace to replacement char and then collapsed.
    /// For reason <see cref="SlugifierBuilder.NoTrim"/> documentation.
    /// </summary>
    [Fact]
    public void NoTrim_DisabledReplacementTrimming_CollapseReplacement()
    {
        var slugifier = new SlugifierBuilder()
            .NoTrim()
            .CollapseReplacement()
            .WithoutRemovingLeadingReplacements()
            .WithoutRemovingTrailingReplacements()
            .Build();

        var slug = slugifier.Slugify("  hello  ");
        Assert.Equal("-hello-", slug);
    }
}
