// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.Ms.Tests;

public class MsConverter_TryParseShould
{
    [Theory]
    [InlineData("1 YeARs")]
    [InlineData("1 Year")]
    [InlineData("1 Yrs")]
    [InlineData("2135 Yr")]
    [InlineData("1 Y")]
    [InlineData("1 WEEKs")]
    [InlineData("1 Week")]
    [InlineData("1 W")]
    [InlineData("1 Days")]
    [InlineData("1 Day")]
    [InlineData("5 d")]
    [InlineData("1 Hours")]
    [InlineData("1 Hour")]
    [InlineData("1 Hrs")]
    [InlineData("1 Hr")]
    [InlineData("1 H")]
    [InlineData("1 MinutEs")]
    [InlineData("1 Minute")]
    [InlineData("1 Mins")]
    [InlineData("1 Min")]
    [InlineData("1 M")]
    [InlineData("1 Seconds")]
    [InlineData("1 Second")]
    [InlineData("1 Secs")]
    [InlineData("1 Sec")]
    [InlineData("5 s")]
    [InlineData("1 Milliseconds")]
    [InlineData("6 Millisecond")]
    [InlineData("1 Msecs")]
    [InlineData("1 Msec")]
    [InlineData("1 Ms")]
    public void TryParse_ReturnsTrueOnValidData(string input)
    {
        Assert.True(MsConverter.TryParse(input, out _));
    }

    [Theory]
    [InlineData("1 YeARs")]
    [InlineData("1 Year")]
    [InlineData("1 Yrs")]
    [InlineData("2135 Yr")]
    [InlineData("1 Y")]
    [InlineData("1 WEEKs")]
    [InlineData("1 Week")]
    [InlineData("1 W")]
    [InlineData("1 Days")]
    [InlineData("1 Day")]
    [InlineData("5 d")]
    [InlineData("1 Hours")]
    [InlineData("1 Hour")]
    [InlineData("1 Hrs")]
    [InlineData("1 Hr")]
    [InlineData("1 H")]
    [InlineData("1 MinutEs")]
    [InlineData("1 Minute")]
    [InlineData("1 Mins")]
    [InlineData("1 Min")]
    [InlineData("1 M")]
    [InlineData("1 Seconds")]
    [InlineData("1 Second")]
    [InlineData("1 Secs")]
    [InlineData("1 Sec")]
    [InlineData("5 s")]
    [InlineData("1 Milliseconds")]
    [InlineData("6 Millisecond")]
    [InlineData("1 Msecs")]
    [InlineData("1 Msec")]
    [InlineData("1 Ms")]
    public void TryParse_ResultTheSameAsParse(string input)
    {
        bool ok = MsConverter.TryParse(input, out double result);
        Assert.True(ok);
        Assert.Equal(MsConverter.Parse(input), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("xD")]
    [InlineData("ms")]
    [InlineData("10-.5")]
    [InlineData("+10s")]
    [InlineData(" 10s")]
    [InlineData("10s ")]
    [InlineData("10s\n")]
    [InlineData("١s")]
    [InlineData("５s")]
    public void TryParse_ReturnsFalseAndZeroOnInvalidData(string? input)
    {
        bool ok = MsConverter.TryParse(input, out double result);
        Assert.False(ok);
        Assert.Equal(0d, result);
    }

    [Fact]
    public void TryParse_RespectsMaxLengthBoundary()
    {
        Assert.True(MsConverter.TryParse(new string('0', 98) + "1", out double r99));
        Assert.Equal(1d, r99);

        Assert.True(MsConverter.TryParse(new string('0', 99) + "1", out double r100));
        Assert.Equal(1d, r100);

        Assert.False(MsConverter.TryParse(new string('0', 100) + "1", out double r101));
        Assert.Equal(0d, r101);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("pl-PL")]
    [InlineData("tr-TR")]
    [InlineData("sv-SE")]
    public void TryParse_IsCultureInvariant(string cultureName)
    {
        CultureTestHelper.RunWithCulture(cultureName, () =>
        {
            Assert.True(MsConverter.TryParse("1.5h", out double hours));
            Assert.Equal(5400000d, hours);

            Assert.True(MsConverter.TryParse(".5ms", out double frac));
            Assert.Equal(0.5d, frac);

            Assert.True(MsConverter.TryParse("1 MIN", out double mins));
            Assert.Equal(60000d, mins);
        });
    }
}
