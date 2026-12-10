// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class BuilderValidationTest
{
    private readonly Slugifier _slugifier = new SlugifierBuilder().Build();

    [Fact]
    public void WithAllowedCharacters_Null_ThrowsArgumentExceptionOnNull()
    {
        Assert.Throws<ArgumentException>(() => new SlugifierBuilder().WithAllowedCharacters((string)null!));
    }

    [Fact]
    public void WithAllowedCharacters_Null_ThrowsArgumentExceptionOnEmpty()
    {
        Assert.Throws<ArgumentException>(() => new SlugifierBuilder().WithAllowedCharacters(""));
    }

    // Note: If null-to-empty is preferred instead of throwing, Slugify's parameter should be
    // typed as string? and this test flipped to Assert.Equal("", _slugifier.Slugify(null)).
    [Fact]
    public void Slugify_NullInput_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _slugifier.Slugify(null!));
    }
}
