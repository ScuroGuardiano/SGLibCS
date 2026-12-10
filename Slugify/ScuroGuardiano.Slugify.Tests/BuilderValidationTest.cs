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

    /// <summary>
    /// With <see cref="Slugifier.Slugify"/> signature changed to accept only <c>ReadOnlySpan{char}</c>,
    /// method will return empty slug for null input. This is how implicit conversion to ReadOnlySpan works.
    /// </summary>
    [Fact]
    public void Slugify_NullInput_ReturnsEmptySlug()
    {
        Assert.Equal(string.Empty, _slugifier.Slugify(null));
    }
}
