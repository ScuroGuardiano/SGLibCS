// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.Ms.Tests;

// This file was mainly translated from JS using ChatGPT.
// Sorry but my mental was very low after manually translating
// Over 200 test cases.

public class MsConverter_ToStringShould
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ToString_ThrowsOnInvalid(double input)
    {
        Assert.Throws<ArgumentException>(() => MsConverter.ToString(input));
        Assert.Throws<ArgumentException>(() => MsConverter.ToString(input, null));
        Assert.Throws<ArgumentException>(() => MsConverter.ToString(input, new() { Long = true }));
    }

    [Fact]
    public void ToString_AcceptsNullOptionsAsShortFormat()
    {
        Assert.Equal("500ms", MsConverter.ToString(500, null));
        Assert.Equal("1s", MsConverter.ToString(1000, null));
        Assert.Equal("1m", MsConverter.ToString(60 * 1000, null));
    }

    [Fact]
    public void ToString_NormalizesZeroAndNegativeZero()
    {
        Assert.Equal("0ms", MsConverter.ToString(0));
        Assert.Equal("0ms", MsConverter.ToString(-0.0));
        Assert.Equal("0 ms", MsConverter.ToString(0, new() { Long = true }));
        Assert.Equal("0 ms", MsConverter.ToString(-0.0, new() { Long = true }));
    }

    [Theory]
    [InlineData(1500, "2s", "2 seconds")]
    [InlineData(2500, "3s", "3 seconds")]
    [InlineData(3500, "4s", "4 seconds")]
    [InlineData(-1500, "-2s", "-2 seconds")]
    [InlineData(-2500, "-3s", "-3 seconds")]
    [InlineData(2.5 * 60 * 1000, "3m", "3 minutes")]
    [InlineData(-2.5 * 60 * 1000, "-3m", "-3 minutes")]
    public void ToString_RoundsMidpointsAwayFromZero(double input, string expectedShort, string expectedLong)
    {
        Assert.Equal(expectedShort, MsConverter.ToString(input));
        Assert.Equal(expectedLong, MsConverter.ToString(input, new() { Long = true }));
    }

    [Fact]
    public void ToString_Long_SupportMilliseconds()
    {
        Assert.Equal("500 ms", MsConverter.ToString(500, new() { Long = true }));
        Assert.Equal("-500 ms", MsConverter.ToString(-500, new() { Long = true }));
        Assert.Equal("0.5 ms", MsConverter.ToString(0.5, new() { Long = true }));
    }

    [Fact]
    public void ToString_Long_SupportSeconds()
    {
        Assert.Equal("1 second", MsConverter.ToString(1000, new() { Long = true }));
        Assert.Equal("1 second", MsConverter.ToString(1200, new() { Long = true }));
        Assert.Equal("10 seconds", MsConverter.ToString(10000, new() { Long = true }));
        Assert.Equal("-1 second", MsConverter.ToString(-1000, new() { Long = true }));
        Assert.Equal("-1 second", MsConverter.ToString(-1200, new() { Long = true }));
        Assert.Equal("-10 seconds", MsConverter.ToString(-10000, new() { Long = true }));
    }

    [Fact]
    public void ToString_Long_SupportMinutes()
    {
        Assert.Equal("1 minute", MsConverter.ToString(60 * 1000, new() { Long = true }));
        Assert.Equal("1 minute", MsConverter.ToString(60 * 1200, new() { Long = true }));
        Assert.Equal("10 minutes", MsConverter.ToString(60 * 10000, new() { Long = true }));
        Assert.Equal("-1 minute", MsConverter.ToString(-1 * 60 * 1000, new() { Long = true }));
        Assert.Equal("-1 minute", MsConverter.ToString(-1 * 60 * 1200, new() { Long = true }));
        Assert.Equal("-10 minutes", MsConverter.ToString(-1 * 60 * 10000, new() { Long = true }));
    }

    [Fact]
    public void ToString_Long_SupportHours()
    {
        Assert.Equal("1 hour", MsConverter.ToString(60 * 60 * 1000, new() { Long = true }));
        Assert.Equal("1 hour", MsConverter.ToString(60 * 60 * 1200, new() { Long = true }));
        Assert.Equal("10 hours", MsConverter.ToString(60 * 60 * 10000, new() { Long = true }));
        Assert.Equal("-1 hour", MsConverter.ToString(-1 * 60 * 60 * 1000, new() { Long = true }));
        Assert.Equal("-1 hour", MsConverter.ToString(-1 * 60 * 60 * 1200, new() { Long = true }));
        Assert.Equal("-10 hours", MsConverter.ToString(-1 * 60 * 60 * 10000, new() { Long = true }));
    }

    [Fact]
    public void ToString_Long_SupportDays()
    {
        Assert.Equal("1 day", MsConverter.ToString(24 * 60 * 60 * 1000, new() { Long = true }));
        Assert.Equal("1 day", MsConverter.ToString(24 * 60 * 60 * 1200, new() { Long = true }));
        Assert.Equal("10 days", MsConverter.ToString(24 * 60 * 60 * 10000, new() { Long = true }));
        Assert.Equal("-1 day", MsConverter.ToString(-1 * 24 * 60 * 60 * 1000, new() { Long = true }));
        Assert.Equal("-1 day", MsConverter.ToString(-1 * 24 * 60 * 60 * 1200, new() { Long = true }));
        Assert.Equal("-10 days", MsConverter.ToString(-1 * 24 * 60 * 60 * 10000, new() { Long = true }));
    }

    [Fact]
    public void ToString_Long_Round()
    {
        Assert.Equal("3 days", MsConverter.ToString(234234234, new() { Long = true }));
        Assert.Equal("-3 days", MsConverter.ToString(-234234234, new() { Long = true }));
    }

    [Fact]
    public void ToString_Short_SupportMilliseconds()
    {
        Assert.Equal("500ms", MsConverter.ToString(500));
        Assert.Equal("-500ms", MsConverter.ToString(-500));
        Assert.Equal("0.5ms", MsConverter.ToString(0.5));
    }

    [Fact]
    public void ToString_Short_SupportSeconds()
    {
        Assert.Equal("1s", MsConverter.ToString(1000));
        Assert.Equal("10s", MsConverter.ToString(10000));
        Assert.Equal("-1s", MsConverter.ToString(-1000));
        Assert.Equal("-10s", MsConverter.ToString(-10000));
    }

    [Fact]
    public void ToString_Short_SupportMinutes()
    {
        Assert.Equal("1m", MsConverter.ToString(60 * 1000));
        Assert.Equal("10m", MsConverter.ToString(60 * 10000));
        Assert.Equal("-1m", MsConverter.ToString(-1 * 60 * 1000));
        Assert.Equal("-10m", MsConverter.ToString(-1 * 60 * 10000));
    }

    [Fact]
    public void ToString_Short_SupportHours()
    {
        Assert.Equal("1h", MsConverter.ToString(60 * 60 * 1000));
        Assert.Equal("10h", MsConverter.ToString(60 * 60 * 10000));
        Assert.Equal("-1h", MsConverter.ToString(-1 * 60 * 60 * 1000));
        Assert.Equal("-10h", MsConverter.ToString(-1 * 60 * 60 * 10000));
    }

    [Fact]
    public void ToString_Short_SupportDays()
    {
        Assert.Equal("1d", MsConverter.ToString(24 * 60 * 60 * 1000));
        Assert.Equal("10d", MsConverter.ToString(24 * 60 * 60 * 10000));
        Assert.Equal("-1d", MsConverter.ToString(-1 * 24 * 60 * 60 * 1000));
        Assert.Equal("-10d", MsConverter.ToString(-1 * 24 * 60 * 60 * 10000));
    }

    [Fact]
    public void ToString_Short_Round()
    {
        Assert.Equal("3d", MsConverter.ToString(234234234));
        Assert.Equal("-3d", MsConverter.ToString(-234234234));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("pl-PL")]
    [InlineData("tr-TR")]
    [InlineData("sv-SE")]
    public void ToString_IsCultureInvariantAndRoundTrips(string cultureName)
    {
        CultureTestHelper.RunWithCulture(cultureName, () =>
        {
            string fracShort = MsConverter.ToString(0.5);
            string fracLong = MsConverter.ToString(0.5, new() { Long = true });
            string negShort = MsConverter.ToString(-1000);
            string negLong = MsConverter.ToString(-1000, new() { Long = true });

            Assert.Equal("0.5ms", fracShort);
            Assert.Equal("0.5 ms", fracLong);
            Assert.Equal("-1s", negShort);
            Assert.Equal("-1 second", negLong);

            Assert.Equal(0.5, MsConverter.Parse(fracShort));
            Assert.Equal(0.5, MsConverter.Parse(fracLong));
            Assert.Equal(-1000, MsConverter.Parse(negShort));
            Assert.Equal(-1000, MsConverter.Parse(negLong));
        });
    }
}
