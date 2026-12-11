using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using ScuroGuardiano.Slugify.Benchmarks;

var config = DefaultConfig.Instance
    .AddJob(Job.Default
        .WithId("netstandard2.1")
        .WithArguments([new MsBuildArgument("/p:SlugifyTfm=netstandard2.1")])
        .AsBaseline())
    .AddJob(Job.Default
        .WithId("net11.0")
        .WithArguments([new MsBuildArgument("/p:SlugifyTfm=net11.0")]))
    .HideColumns("Arguments", "RatioSD", "Error", "StdDev");

BenchmarkRunner.Run<SlugifierBenchmarks>(config);