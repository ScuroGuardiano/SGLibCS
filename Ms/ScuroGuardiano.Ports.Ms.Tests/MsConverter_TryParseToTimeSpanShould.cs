// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.Ms.Tests;

public class MsConverter_TryParseToTimeSpanShould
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
    public void TryParseToTimeSpan_ReturnsTrueOnValidData(string input)
    {
        Assert.True(MsConverter.TryParseToTimeSpan(input, out _));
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
    public void TryParseToTimeSpan_ResultTheSameAsParseToTimeSpan(string input)
    {
        bool ok = MsConverter.TryParseToTimeSpan(input, out TimeSpan result);
        Assert.True(ok);
        Assert.Equal(MsConverter.ParseToTimeSpan(input), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("xD")]
    [InlineData("ms")]
    [InlineData("10-.5")]
    [InlineData("10s\n")]
    [InlineData("١s")]
    [InlineData("30000y")]
    [InlineData("-30000y")]
    [InlineData("922337203685477.75")]
    [InlineData("-922337203685477.75")]
    [InlineData("922337203685478ms")]
    public void TryParseToTimeSpan_ReturnsFalseAndZeroOnInvalidOrOverflow(string? input)
    {
        bool ok = MsConverter.TryParseToTimeSpan(input, out TimeSpan result);
        Assert.False(ok);
        Assert.Equal(TimeSpan.Zero, result);
    }

    [Fact]
    public void TryParseToTimeSpan_ReturnsFalseOnOverMaxLength()
    {
        bool ok = MsConverter.TryParseToTimeSpan(new string('0', 100) + "1", out TimeSpan result);
        Assert.False(ok);
        Assert.Equal(TimeSpan.Zero, result);
    }

    [Theory]
    [InlineData("29000y")]
    [InlineData("-29000y")]
    [InlineData("922337203685477.5807")]
    [InlineData("922337203685477.625")]
    [InlineData("-922337203685477.5808")]
    [InlineData("-922337203685477.625")]
    public void TryParseToTimeSpan_SucceedsNearAndAtTimeSpanBounds(string input)
    {
        Assert.True(MsConverter.TryParseToTimeSpan(input, out TimeSpan result));
        Assert.Equal(MsConverter.ParseToTimeSpan(input), result);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("pl-PL")]
    [InlineData("tr-TR")]
    [InlineData("sv-SE")]
    public void TryParseToTimeSpan_IsCultureInvariant(string cultureName)
    {
        CultureTestHelper.RunWithCulture(cultureName, () =>
        {
            Assert.True(MsConverter.TryParseToTimeSpan("1.5h", out TimeSpan result));
            Assert.Equal(TimeSpan.FromHours(1.5), result);

            Assert.True(MsConverter.TryParseToTimeSpan("1 MIN", out TimeSpan mins));
            Assert.Equal(TimeSpan.FromMinutes(1), mins);
        });
    }
}
