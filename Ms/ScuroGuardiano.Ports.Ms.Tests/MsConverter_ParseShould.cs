// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
//
// Model: Gemini 4 Neon
// ====================================

using System.Diagnostics;

namespace ScuroGuardiano.Ports.Ms.Tests;

public class MsConverter_ParseShould
{
    [Fact]
    public void MsConverter_IsStaticClass()
    {
        Type type = typeof(MsConverter);
        Assert.True(type.IsAbstract && type.IsSealed);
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
    public void Parse_NotThrow(string input)
    {
        Exception? exception = Record.Exception(() => MsConverter.Parse(input));
        Assert.Null(exception);
    }

    [Fact]
    public void Parse_PreserveMs()
    {
        Assert.Equal(100, MsConverter.Parse("100"));
    }

    [Fact]
    public void Parse_ConvertFromMToMs()
    {
        Assert.Equal(60000, MsConverter.Parse("1m"));
    }

    [Fact]
    public void Parse_ConvertFromHToMs()
    {
        Assert.Equal(3600000, MsConverter.Parse("1h"));
    }

    [Fact]
    public void Parse_ConvertFromDToMs()
    {
        Assert.Equal(172800000, MsConverter.Parse("2d"));
    }

    [Fact]
    public void Parse_ConvertFromWToMs()
    {
        Assert.Equal(1814400000, MsConverter.Parse("3w"));
    }

    [Fact]
    public void Parse_ConvertFromSToMs()
    {
        Assert.Equal(5000, MsConverter.Parse("5s"));
    }

    [Fact]
    public void Parse_ConvertFromMsToMs()
    {
        Assert.Equal(1337, MsConverter.Parse("1337ms"));
    }

    [Fact]
    public void Parse_ConvertFromYToMs()
    {
        Assert.Equal(31557600000, MsConverter.Parse("1y"));
    }

    [Fact]
    public void Parse_WorkWithDecimal()
    {
        Assert.Equal(5400000, MsConverter.Parse("1.5h"));
    }

    [Fact]
    public void Parse_WorkWithMultipleSpaces()
    {
        Assert.Equal(1000, MsConverter.Parse("1   s"));
    }

    [Fact]
    public void Parse_ThrowsArgumentNullExceptionOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => MsConverter.Parse(null!));
    }

    [Fact]
    public void Parse_ThrowsArgumentExceptionOnEmpty()
    {
        Assert.Throws<ArgumentException>(() => MsConverter.Parse(string.Empty));
    }

    [Fact]
    public void Parse_RespectsMaxLengthBoundary()
    {
        // 99 chars: 98 leading zeros + "1" -> 1 ms
        string len99 = new string('0', 98) + "1";
        Assert.Equal(99, len99.Length);
        Assert.Equal(1, MsConverter.Parse(len99));

        // 100 chars: 99 leading zeros + "1" -> 1 ms
        string len100 = new string('0', 99) + "1";
        Assert.Equal(100, len100.Length);
        Assert.Equal(1, MsConverter.Parse(len100));

        // 101 chars: exceeds maximum length
        string len101 = new string('0', 100) + "1";
        Assert.Equal(101, len101.Length);
        Assert.Throws<ArgumentException>(() => MsConverter.Parse(len101));
    }

    [Theory]
    [InlineData("xD")]
    [InlineData("ms")]
    [InlineData("10-.5")]
    [InlineData("1.")]
    [InlineData(".")]
    [InlineData("-")]
    [InlineData("+10s")]
    [InlineData(" 10s")]
    [InlineData("10s ")]
    [InlineData("10s\n")]
    [InlineData("10s\r\n")]
    [InlineData("١s")]
    [InlineData("５s")]
    public void Parse_ThrowsFormatExceptionOnInvalidFormat(string input)
    {
        Assert.Throws<FormatException>(() => MsConverter.Parse(input));
    }

    [Fact]
    public void Parse_IsCaseInsensitive()
    {
        Assert.Equal(5400000, MsConverter.Parse("1.5H"));
    }

    [Fact]
    public void Parse_WorksWithNumbersStartingFromDot()
    {
        Assert.Equal(0.5, MsConverter.Parse(".5ms"));
    }

    [Fact]
    public void Parse_WorksWithNegativeIntegers()
    {
        Assert.Equal(-100, MsConverter.Parse("-100ms"));
    }

    [Fact]
    public void Parse_WorksWithNegativeDecimals()
    {
        Assert.Equal(-5400000, MsConverter.Parse("-1.5h"));
        Assert.Equal(-47336400000, MsConverter.Parse("-1.5y"));
    }

    [Fact]
    public void Parse_WorksWithNegativeDecimalsStartingWithDot()
    {
        Assert.Equal(-1800000, MsConverter.Parse("-.5h"));
    }

    [Fact]
    public void Parse_ConvertMillisecondsToMs()
    {
        Assert.Equal(53, MsConverter.Parse("53 milliseconds"));
    }

    [Fact]
    public void Parse_ConvertMsecsToMs()
    {
        Assert.Equal(17, MsConverter.Parse("17 msecs"));
    }

    [Fact]
    public void Parse_ConvertSecToMs()
    {
        Assert.Equal(1000, MsConverter.Parse("1 sec"));
    }

    [Fact]
    public void Parse_ConvertSecsToMs()
    {
        Assert.Equal(5000, MsConverter.Parse("5 secs"));
    }

    [Fact]
    public void Parse_ConvertMinToMs()
    {
        Assert.Equal(60000, MsConverter.Parse("1 min"));
    }

    [Fact]
    public void Parse_ConvertHrToMs()
    {
        Assert.Equal(3600000, MsConverter.Parse("1 hr"));
    }

    [Fact]
    public void Parse_ConvertDaysToMs()
    {
        Assert.Equal(172800000, MsConverter.Parse("2 days"));
    }

    [Fact]
    public void Parse_ConvertWeekToMs()
    {
        Assert.Equal(604800000, MsConverter.Parse("1 week"));
    }

    [Fact]
    public void Parse_ConvertYearToMs()
    {
        Assert.Equal(31557600000, MsConverter.Parse("1 year"));
    }

    [Fact]
    public void Parse_ConvertLongWithDecimals()
    {
        Assert.Equal(5400000, MsConverter.Parse("1.5 hours"));
    }

    [Fact]
    public void Parse_ConvertLongWithNegatives()
    {
        Assert.Equal(-100, MsConverter.Parse("-100 milliseconds"));
    }

    [Fact]
    public void Parse_ConvertLongWithNegativeDecimals()
    {
        Assert.Equal(-5400000, MsConverter.Parse("-1.5 hour"));
    }

    [Fact]
    public void Parse_ConvertLongWithNegativeDecimalsStartingFromDot()
    {
        Assert.Equal(-1800000, MsConverter.Parse("-.5 hrs"));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("pl-PL")]
    [InlineData("tr-TR")]
    [InlineData("sv-SE")]
    public void Parse_IsCultureInvariant(string cultureName)
    {
        CultureTestHelper.RunWithCulture(cultureName, () =>
        {
            Assert.Equal(5400000, MsConverter.Parse("1.5h"));
            Assert.Equal(0.5, MsConverter.Parse(".5ms"));
            Assert.Equal(-5400000, MsConverter.Parse("-1.5h"));
            Assert.Equal(60000, MsConverter.Parse("1 MIN"));
            Assert.Equal(1, MsConverter.Parse("1 MILLISECONDS"));
            Assert.Equal(60000, MsConverter.Parse("1 MINUTES"));
        });
    }

    [Fact]
    public void Parse_LinearRegexPerformanceOnAdversarialInput()
    {
        string adversarial = new string('1', 99) + "x";
        Assert.Equal(100, adversarial.Length);

        // Warm up
        Assert.False(MsConverter.TryParse(adversarial, out _));

        // 1,000 calls with the old quadratic regex took >3,200 ms; linear compiled regex takes <10 ms.
        Stopwatch sw = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++)
        {
            Assert.False(MsConverter.TryParse(adversarial, out _));
        }

        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1), $"Adversarial input took {sw.Elapsed.TotalMilliseconds:F1} ms for 1,000 iterations.");
        Assert.Throws<FormatException>(() => MsConverter.Parse(adversarial));
    }
}
