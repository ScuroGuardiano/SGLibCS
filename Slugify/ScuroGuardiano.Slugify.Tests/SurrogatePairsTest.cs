// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class SurrogatePairsTest
{
    private readonly Slugifier _slugifier = new SlugifierBuilder().Build();

    [Theory]
    [InlineData("a🌍b", "a-b")]
    [InlineData("hello 🚀 world", "hello---world")]
    [InlineData("a\U0001D400b", "a-b")]
    public void ShouldEmitSingleReplacementForSurrogatePair(string input, string expected)
    {
        var slug = _slugifier.Slugify(input);
        Assert.Equal(expected, slug);
    }
}
