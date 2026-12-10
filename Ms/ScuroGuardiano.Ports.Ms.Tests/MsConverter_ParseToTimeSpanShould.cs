// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.Ports.Ms.Tests;

public class MsConverter_ParseToTimeSpanShould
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
    public void ParseToTimeSpan_NotThrow(string input)
    {
        Exception? exception = Record.Exception(() => MsConverter.ParseToTimeSpan(input));
        Assert.Null(exception);
    }

    [Fact]
    public void ParseToTimeSpan_PreserveMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(100);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("100"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromMToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(60000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1m"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromHToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(3600000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1h"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromDToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(172800000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("2d"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromWToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(1814400000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("3w"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromSToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(5000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("5s"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromMsToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(1337);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1337ms"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertFromYToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(31557600000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1y"));
    }

    [Fact]
    public void ParseToTimeSpan_WorkWithDecimal()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(5400000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1.5h"));
    }

    [Fact]
    public void ParseToTimeSpan_WorkWithMultipleSpaces()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(1000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1   s"));
    }

    [Fact]
    public void ParseToTimeSpan_ThrowsArgumentNullExceptionOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => MsConverter.ParseToTimeSpan(null!));
    }

    [Fact]
    public void ParseToTimeSpan_ThrowsArgumentExceptionOnEmptyOrTooLong()
    {
        Assert.Throws<ArgumentException>(() => MsConverter.ParseToTimeSpan(string.Empty));
        Assert.Throws<ArgumentException>(() => MsConverter.ParseToTimeSpan(new string('0', 100) + "1"));
    }

    [Theory]
    [InlineData("xD")]
    [InlineData("ms")]
    [InlineData("10-.5")]
    [InlineData("10s\n")]
    [InlineData("١s")]
    public void ParseToTimeSpan_ThrowsFormatExceptionOnInvalid(string input)
    {
        Assert.Throws<FormatException>(() => MsConverter.ParseToTimeSpan(input));
    }

    [Theory]
    [InlineData("30000y")]
    [InlineData("-30000y")]
    [InlineData("922337203685477.75")]
    [InlineData("-922337203685477.75")]
    [InlineData("922337203685478ms")]
    public void ParseToTimeSpan_ThrowsOverflowExceptionOnOutOfRange(string input)
    {
        Assert.Throws<OverflowException>(() => MsConverter.ParseToTimeSpan(input));
    }

    [Theory]
    [InlineData("922337203685477.5807", true)]
    [InlineData("922337203685477.625", true)]
    [InlineData("-922337203685477.5808", false)]
    [InlineData("-922337203685477.625", false)]
    public void ParseToTimeSpan_AcceptsTimeSpanMinMaxBoundaries(string input, bool expectMax)
    {
        TimeSpan expected = expectMax ? TimeSpan.MaxValue : TimeSpan.MinValue;
        Assert.Equal(expected, MsConverter.ParseToTimeSpan(input));
    }

    [Fact]
    public void ParseToTimeSpan_IsCaseInsensitive()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(5400000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1.5H"));
    }

    [Fact]
    public void ParseToTimeSpan_WorksWithNumbersStartingFromDot()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(0.5);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan(".5ms"));
    }

    [Fact]
    public void ParseToTimeSpan_WorksWithNegativeIntegers()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(-100);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("-100ms"));
    }

    [Fact]
    public void ParseToTimeSpan_WorksWithNegativeDecimals()
    {
        TimeSpan expected1 = TimeSpan.FromMilliseconds(-5400000);
        Assert.Equal(expected1, MsConverter.ParseToTimeSpan("-1.5h"));

        TimeSpan expected2 = TimeSpan.FromMilliseconds(-47336400000);
        Assert.Equal(expected2, MsConverter.ParseToTimeSpan("-1.5y"));
    }

    [Fact]
    public void ParseToTimeSpan_WorksWithNegativeDecimalsStartingWithDot()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(-1800000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("-.5h"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertMillisecondsToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(53);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("53 milliseconds"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertMsecsToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(17);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("17 msecs"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertSecToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(1000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1 sec"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertSecsToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(5000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("5 secs"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertMinToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(60000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1 min"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertHrToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(3600000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1 hr"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertDaysToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(172800000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("2 days"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertWeekToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(604800000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1 week"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertYearToMs()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(31557600000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1 year"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertLongWithDecimals()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(5400000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("1.5 hours"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertLongWithNegatives()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(-100);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("-100 milliseconds"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertLongWithNegativeDecimals()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(-5400000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("-1.5 hour"));
    }

    [Fact]
    public void ParseToTimeSpan_ConvertLongWithNegativeDecimalsStartingFromDot()
    {
        TimeSpan expected = TimeSpan.FromMilliseconds(-1800000);
        Assert.Equal(expected, MsConverter.ParseToTimeSpan("-.5 hrs"));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("pl-PL")]
    [InlineData("tr-TR")]
    [InlineData("sv-SE")]
    public void ParseToTimeSpan_IsCultureInvariant(string cultureName)
    {
        CultureTestHelper.RunWithCulture(cultureName, () =>
        {
            Assert.Equal(TimeSpan.FromHours(1.5), MsConverter.ParseToTimeSpan("1.5h"));
            Assert.Equal(TimeSpan.FromMinutes(1), MsConverter.ParseToTimeSpan("1 MIN"));
        });
    }
}
