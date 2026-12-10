// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Slugify.Tests;

public class DecomposedUnicodeTest
{
    private readonly Slugifier _slugifier = new SlugifierBuilder().Build();

    [Theory]
    [InlineData("e\u0301le\u0301phant", "elephant")]
    [InlineData("Cafe\u0301s", "cafes")]
    [InlineData("Cr\u0065\u0300me bru\u0302le\u0301e", "creme-brulee")]
    [InlineData("Zaz\u0307o\u0301\u0142c\u0301 ge\u0328s\u0301la\u0328 jaz\u0301n\u0301", "zazolc-gesla-jazn")]
    public void ShouldStripCombiningDiacriticsFromDecomposedUnicode(string input, string expected)
    {
        var slug = _slugifier.Slugify(input);
        Assert.Equal(expected, slug);
    }
}
