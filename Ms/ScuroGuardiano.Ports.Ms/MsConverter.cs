// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
//
// Model: Gemini 4 Neon
// ====================================

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ScuroGuardiano.Ports.Ms;

/// <summary>
/// Converts human-readable duration strings (such as <c>"2 days"</c>, <c>"1.5h"</c>, or <c>"500ms"</c>)
/// to and from milliseconds or <see cref="TimeSpan"/> values. Port of <c>vercel/ms</c>.
/// </summary>
public static partial class MsConverter
{
    private const int MaxInputLength = 100;

    private const double MillisecondsPerSecond = 1000d;
    private const double MillisecondsPerMinute = MillisecondsPerSecond * 60d;
    private const double MillisecondsPerHour = MillisecondsPerMinute * 60d;
    private const double MillisecondsPerDay = MillisecondsPerHour * 24d;
    private const double MillisecondsPerWeek = MillisecondsPerDay * 7d;
    private const double MillisecondsPerYear = MillisecondsPerDay * 365.25;

    // Largest-magnitude IEEE 754 double values accepted by TimeSpan.FromMilliseconds on modern .NET
    // (TimeSpan.MinValue/MaxValue.TotalMilliseconds round to ±922337203685477.625; ULP is 0.125, so
    // ±922337203685477.75 is the first overflowing double). Older runtimes with tighter bounds are
    // handled by the OverflowException fallback in TryParseToTimeSpan.
    private const double MinTimeSpanMilliseconds = -922_337_203_685_477.625;
    private const double MaxTimeSpanMilliseconds = 922_337_203_685_477.625;

    // Unambiguous linear pattern: ASCII digits [0-9] only, non-overlapping integer/decimal branches,
    // and \z end-of-string anchor so trailing newlines are rejected.
    private const string DurationPattern =
        @"^(?<value>-?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+)) *(?<type>milliseconds?|msecs?|ms|seconds?|secs?|s|minutes?|mins?|m|hours?|hrs?|h|days?|d|weeks?|w|years?|yrs?|y)?\z";

#if NET7_0_OR_GREATER
    // Compile-time source-generated regex (compiled to C# IL, AOT-compatible, no runtime regex JIT)
    // with CultureInvariant case folding and an explicit 100ms timeout.
    [GeneratedRegex(DurationPattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex DurationRegex();
#else
    // Pre-compiled static regex for netstandard2.0 with CultureInvariant case folding and a 100ms timeout.
    private static readonly Regex s_durationRegex = new(
        DurationPattern,
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static Regex DurationRegex() => s_durationRegex;
#endif

    /// <summary>
    /// Parses a duration string into milliseconds using invariant culture rules.
    /// </summary>
    /// <param name="input">
    /// The duration string to parse (for example, <c>"2 days"</c>, <c>"1.5h"</c>, <c>"100"</c>, or <c>"-.5h"</c>).
    /// Must be non-null, non-empty, and at most 100 characters long.
    /// Leading/trailing whitespace and a unary <c>'+'</c> sign are not accepted.
    /// </param>
    /// <returns>The parsed duration in milliseconds.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="input"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="input"/> is empty or exceeds 100 characters.</exception>
    /// <exception cref="FormatException"><paramref name="input"/> is not in a valid duration format.</exception>
    public static double Parse(string input)
    {
        if (TryParseCore(input, out double result, out ParseError error))
        {
            return result;
        }

        throw CreateParseException(input, error);
    }

    /// <summary>
    /// Attempts to parse a duration string into milliseconds without throwing on invalid input.
    /// </summary>
    /// <param name="input">The duration string to parse, or <see langword="null"/>.</param>
    /// <param name="result">
    /// When this method returns <see langword="true"/>, contains the parsed duration in milliseconds;
    /// otherwise <c>0</c>.
    /// </param>
    /// <returns><see langword="true"/> if <paramref name="input"/> was parsed successfully; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string? input, out double result)
    {
        return TryParseCore(input, out result, out _);
    }

    /// <summary>
    /// Parses a duration string into a <see cref="TimeSpan"/> using invariant culture rules.
    /// </summary>
    /// <param name="input">The duration string to parse.</param>
    /// <returns>The parsed <see cref="TimeSpan"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="input"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="input"/> is empty or exceeds 100 characters.</exception>
    /// <exception cref="FormatException"><paramref name="input"/> is not in a valid duration format.</exception>
    /// <exception cref="OverflowException">The parsed duration is outside the representable range of <see cref="TimeSpan"/> (approximately ±29,227.7 years).</exception>
    public static TimeSpan ParseToTimeSpan(string input)
    {
        return TimeSpan.FromMilliseconds(Parse(input));
    }

    /// <summary>
    /// Attempts to parse a duration string into a <see cref="TimeSpan"/> without throwing on invalid or out-of-range input.
    /// </summary>
    /// <param name="input">The duration string to parse, or <see langword="null"/>.</param>
    /// <param name="result">
    /// When this method returns <see langword="true"/>, contains the parsed <see cref="TimeSpan"/>;
    /// otherwise <see cref="TimeSpan.Zero"/>.
    /// </param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="input"/> was parsed and fits within <see cref="TimeSpan"/>;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public static bool TryParseToTimeSpan(string? input, out TimeSpan result)
    {
        if (!TryParseCore(input, out double ms, out _))
        {
            result = TimeSpan.Zero;
            return false;
        }

        if (ms < MinTimeSpanMilliseconds || ms > MaxTimeSpanMilliseconds)
        {
            result = TimeSpan.Zero;
            return false;
        }

        try
        {
            result = TimeSpan.FromMilliseconds(ms);
            return true;
        }
        catch (OverflowException)
        {
            result = TimeSpan.Zero;
            return false;
        }
    }

    /// <summary>
    /// Formats a duration in milliseconds as a compact, culture-invariant string (for example, <c>"1m"</c> or <c>"500ms"</c>).
    /// </summary>
    /// <param name="input">The finite duration in milliseconds.</param>
    /// <returns>The formatted short duration string.</returns>
    /// <exception cref="ArgumentException"><paramref name="input"/> is <see cref="double.NaN"/> or infinite.</exception>
    public static string ToString(double input)
    {
        return ToString(input, options: null);
    }

    /// <summary>
    /// Formats a duration in milliseconds as a culture-invariant short or long string.
    /// </summary>
    /// <param name="input">The finite duration in milliseconds.</param>
    /// <param name="options">
    /// Formatting options. When <see langword="null"/> or when <see cref="Options.Long"/> is <see langword="false"/>,
    /// the short format (e.g. <c>"1m"</c>) is used.
    /// </param>
    /// <returns>The formatted duration string.</returns>
    /// <exception cref="ArgumentException"><paramref name="input"/> is <see cref="double.NaN"/> or infinite.</exception>
    public static string ToString(double input, Options? options)
    {
        if (!IsFinite(input))
        {
            throw new ArgumentException("Input must be finite.", nameof(input));
        }

        // Normalize negative zero (-0.0) to 0.0 so formatting never produces "-0ms" or "-0 ms".
        double ms = input == 0 ? 0 : input;
        return options?.Long == true ? LongFormat(ms) : ShortFormat(ms);
    }

    /// <summary>
    /// Formatting options for <see cref="ToString(double, Options?)"/>.
    /// </summary>
    [SuppressMessage(
        "Design",
        "CA1034:Nested types should not be visible",
        Justification = "Preserves MsConverter.Options API ergonomics for target-typed new() calls.")]
    public class Options
    {
        /// <summary>
        /// Gets or sets a value indicating whether to output verbose unit names (such as <c>"1 minute"</c> or <c>"2 hours"</c>)
        /// instead of short suffixes (such as <c>"1m"</c> or <c>"2h"</c>).
        /// </summary>
        [SuppressMessage(
            "Naming",
            "CA1720:Identifier contains type name",
            Justification = "Mirrors the vercel/ms 'long' option name and preserves existing API.")]
        public bool Long { get; set; }
    }

    private enum ParseError
    {
        None,
        Null,
        Empty,
        TooLong,
        InvalidFormat,
    }

    private static bool TryParseCore(string? input, out double result, out ParseError error)
    {
        if (input is null)
        {
            result = 0;
            error = ParseError.Null;
            return false;
        }

        if (input.Length == 0)
        {
            result = 0;
            error = ParseError.Empty;
            return false;
        }

        if (input.Length > MaxInputLength)
        {
            result = 0;
            error = ParseError.TooLong;
            return false;
        }

        Match match = DurationRegex().Match(input);
        if (!match.Success)
        {
            result = 0;
            error = ParseError.InvalidFormat;
            return false;
        }

        string value = match.Groups["value"].Value;
        if (!double.TryParse(
                value,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out double number))
        {
            result = 0;
            error = ParseError.InvalidFormat;
            return false;
        }

        string type = match.Groups["type"].Value.ToLowerInvariant();
        double multiplier = type switch
        {
            "" or "milliseconds" or "millisecond" or "msecs" or "msec" or "ms" => 1d,
            "seconds" or "second" or "secs" or "sec" or "s" => MillisecondsPerSecond,
            "minutes" or "minute" or "mins" or "min" or "m" => MillisecondsPerMinute,
            "hours" or "hour" or "hrs" or "hr" or "h" => MillisecondsPerHour,
            "days" or "day" or "d" => MillisecondsPerDay,
            "weeks" or "week" or "w" => MillisecondsPerWeek,
            "years" or "year" or "yrs" or "yr" or "y" => MillisecondsPerYear,
            _ => ThrowUnreachable(type),
        };

        result = number * multiplier;
        error = ParseError.None;
        return true;
    }

    private static Exception CreateParseException(string? input, ParseError error) => error switch
    {
        ParseError.Null => new ArgumentNullException(nameof(input), "Input cannot be null."),
        ParseError.Empty => new ArgumentException("Input cannot be empty.", nameof(input)),
        ParseError.TooLong => new ArgumentException($"Value exceeds the maximum length of {MaxInputLength} characters.", nameof(input)),
        ParseError.InvalidFormat => new FormatException($"Input '{input}' is in an invalid format."),
        _ => CreateUnreachableException($"Unexpected parse error: {error}."),
    };

    private static double ThrowUnreachable(string type)
    {
        throw CreateUnreachableException($"The unit '{type}' was matched, but no multiplier mapping exists.");
    }

#if NET7_0_OR_GREATER
    private static UnreachableException CreateUnreachableException(string message) => new(message);
#else
    private static InvalidOperationException CreateUnreachableException(string message) => new(message);
#endif

    private static bool IsFinite(double value)
    {
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        return double.IsFinite(value);
#else
        return !double.IsNaN(value) && !double.IsInfinity(value);
#endif
    }

    private static string ShortFormat(double ms)
    {
        double msAbs = Math.Abs(ms);

        if (msAbs >= MillisecondsPerDay)
        {
            return FormatRounded(ms / MillisecondsPerDay) + "d";
        }

        if (msAbs >= MillisecondsPerHour)
        {
            return FormatRounded(ms / MillisecondsPerHour) + "h";
        }

        if (msAbs >= MillisecondsPerMinute)
        {
            return FormatRounded(ms / MillisecondsPerMinute) + "m";
        }

        if (msAbs >= MillisecondsPerSecond)
        {
            return FormatRounded(ms / MillisecondsPerSecond) + "s";
        }

        return ms.ToString(CultureInfo.InvariantCulture) + "ms";
    }

    private static string LongFormat(double ms)
    {
        double msAbs = Math.Abs(ms);

        if (msAbs >= MillisecondsPerDay)
        {
            return Plural(ms, msAbs, MillisecondsPerDay, "day");
        }

        if (msAbs >= MillisecondsPerHour)
        {
            return Plural(ms, msAbs, MillisecondsPerHour, "hour");
        }

        if (msAbs >= MillisecondsPerMinute)
        {
            return Plural(ms, msAbs, MillisecondsPerMinute, "minute");
        }

        if (msAbs >= MillisecondsPerSecond)
        {
            return Plural(ms, msAbs, MillisecondsPerSecond, "second");
        }

        return ms.ToString(CultureInfo.InvariantCulture) + " ms";
    }

    private static string Plural(double ms, double msAbs, double unit, string name)
    {
        bool isPlural = msAbs >= unit * 1.5;
        string suffix = isPlural ? "s" : string.Empty;
        return string.Concat(FormatRounded(ms / unit), " ", name, suffix);
    }

    private static string FormatRounded(double value)
    {
        return Math.Round(value, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
    }
}
