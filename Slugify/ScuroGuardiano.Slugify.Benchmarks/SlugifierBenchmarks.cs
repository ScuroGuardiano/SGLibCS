using BenchmarkDotNet.Attributes;

namespace ScuroGuardiano.Slugify.Benchmarks;

[MemoryDiagnoser]
[HideColumns("Arguments", "RatioSD", "Error", "Stdev")]
public class SlugifierBenchmarks
{
    private const string Short = "  Co tam mordo?  ";
    private const string Long = "  Zażółć gęślą jaźń, Crème brûlée i Schöne Grüße!  ";
    private const string LongNfd = "  Zaz\u0307o\u0301\u0142c\u0301 ge\u0328s\u0301la\u0328 jaz\u0301n\u0301, Cre\u0300me bru\u0302le\u0301e i Scho\u0308ne Gru\u0308ße!  ";

    private static readonly string VeryLong = Enumerable
        .Range(0, 1024)
        .Select(x => Long)
        .Aggregate((a, b) => a + b);

    private static readonly string VeryLongNfd = Enumerable
        .Range(0, 1024)
        .Select(x => LongNfd)
        .Aggregate((a, b) => a + b);


    private readonly Slugifier _slugifier = new SlugifierBuilder()
        .CollapseReplacement()
        .Build();

    [Benchmark]
    public string CreateShortSlug()
    {
        return _slugifier.Slugify(Short);
    }

    [Benchmark]
    public string CreateLongSlug()
    {
        return _slugifier.Slugify(Long);
    }

    [Benchmark]
    public string CreateLongWithNormalization()
    {
        return _slugifier.Slugify(LongNfd);
    }

    [Benchmark]
    public string CreateVeryLongSlug()
    {
        return _slugifier.Slugify(VeryLong);
    }


    [Benchmark]
    public string CreateVeryLongWithNormalization()
    {
        return _slugifier.Slugify(VeryLongNfd);
    }
}
