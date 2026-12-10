<!-- ==================================== -->
<!-- ====== AI TRANSPARENCY NOTICE ====== -->
<!-- This file was co-authored with an AI -->
<!-- -->
<!-- Model: Gemini 4 Neon -->
<!-- ==================================== -->

# ScuroGuardiano.Ports.Ms — Port of [vercel/ms](https://github.com/vercel/ms) for .NET

Use this package to easily convert human-readable time durations to and from milliseconds or `TimeSpan`.

> [!NOTE]
> `ScuroGuardiano.Ports.Ms` replaces the deprecated `SGLibCS.Ms` package. All APIs live under the `ScuroGuardiano.Ports.Ms` namespace, target `netstandard2.0` and `net11.0` (with NativeAOT support on `net11.0`), and use culture-invariant parsing and formatting.

## Examples

```csharp
using ScuroGuardiano.Ports.Ms;

MsConverter.Parse("2 days");  // 172800000
MsConverter.Parse("1d");      // 86400000
MsConverter.Parse("10h");     // 36000000
MsConverter.Parse("2.5 hrs"); // 9000000
MsConverter.Parse("2h");      // 7200000
MsConverter.Parse("1m");      // 60000
MsConverter.Parse("5s");      // 5000
MsConverter.Parse("1y");      // 31557600000
MsConverter.Parse("100");     // 100
MsConverter.Parse("-3 days"); // -259200000
MsConverter.Parse("-1h");     // -3600000
MsConverter.Parse("-200");    // -200
```

### Parsing behavior and exceptions

* All parsing and formatting is **culture-invariant** (`.` is always the decimal separator, ASCII `-` is always the minus sign, and ASCII digits `0`–`9` are required).
* Leading/trailing whitespace (such as `" 10s"` or `"10s "`), trailing newlines (`"10s\n"`), and unary `+` (`"+10s"`) are rejected to match `vercel/ms`.
* `Parse` throws:
  * `ArgumentNullException` if `input` is `null`
  * `ArgumentException` if `input` is empty or exceeds 100 characters
  * `FormatException` if `input` is not in a valid duration format
* `ParseToTimeSpan` additionally throws `OverflowException` if the parsed value is outside the representable range of `TimeSpan` (approximately ±29,227.7 years).

### Non-throwing parsing

```csharp
bool success1 = MsConverter.TryParse("2 days", out double ms1);
// ms1: 172800000; success1: true

bool success2 = MsConverter.TryParse("", out double ms2);
// ms2: 0; success2: false
```

### Parsing to `TimeSpan`

```csharp
// Throwing
TimeSpan ts1 = MsConverter.ParseToTimeSpan("1h");

// Non-throwing (also returns false on out-of-range values like "30000y")
bool success = MsConverter.TryParseToTimeSpan("1h", out TimeSpan ts2);
```

### Convert from milliseconds

```csharp
MsConverter.ToString(60000);       // "1m"
MsConverter.ToString(2 * 60000);   // "2m"
MsConverter.ToString(-3 * 60000);  // "-3m"
MsConverter.ToString(
    MsConverter.Parse("10 hours")); // "10h"
```

### Written-out time format

```csharp
MsConverter.Options opts = new() { Long = true };
MsConverter.ToString(60000, opts);      // "1 minute"
MsConverter.ToString(2 * 60000, opts);  // "2 minutes"
MsConverter.ToString(-3 * 60000, opts); // "-3 minutes"
MsConverter.ToString(
    MsConverter.Parse("10h"), opts);    // "10 hours"
```

Passing `null` for `options` falls back to the short format. Midpoint values round away from zero (`1500` -> `"2s"`, `2500` -> `"3s"`, `-1500` -> `"-2s"`), and `-0.0` is normalized to `"0ms"` / `"0 ms"`.

## Related packages

* [vercel/ms](https://github.com/vercel/ms) — original JS/TS package.

## License

MIT — see [LICENSE](LICENSE).
