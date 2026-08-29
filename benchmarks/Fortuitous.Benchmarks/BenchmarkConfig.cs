using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Jobs;

namespace Fortuitous.Benchmarks;

/// <summary>
/// A short job, because these numbers answer a design question rather than track a regression.
/// </summary>
/// <remarks>
/// §10 asks whether the redundant pool rebuild is worth fixing. That is a question about orders
/// of magnitude — is an opening microseconds or milliseconds, kilobytes or megabytes — and a
/// twenty-minute run would not answer it any differently than a one-minute run. If Fortuitous
/// ever gains a performance <i>gate</i> rather than a baseline, this is the place to lengthen.
/// <para>
/// Markdown is exported because <c>docs/BENCHMARKS.md</c> is where the numbers live, and
/// retyping a results table is how a table stops matching its run.
/// </para>
/// </remarks>
public sealed class BenchmarkConfig : ManualConfig
{
    public BenchmarkConfig()
    {
        AddJob(Job.ShortRun);
        AddExporter(MarkdownExporter.GitHub);
        AddLogger(BenchmarkDotNet.Loggers.ConsoleLogger.Default);
        AddColumnProvider(DefaultColumnProviders.Instance);
        AddDiagnoser(BenchmarkDotNet.Diagnosers.MemoryDiagnoser.Default);
        WithOptions(ConfigOptions.DisableOptimizationsValidator);
    }
}
