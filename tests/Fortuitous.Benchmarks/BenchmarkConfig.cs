using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Jobs;

namespace Fortuitous.Benchmarks;

/// <summary>
/// A short job, because these numbers show the size of a cost and do not track small changes.
/// </summary>
/// <remarks>
/// Whether an opening takes microseconds or milliseconds is clear after a minute, and a
/// twenty-minute run would not change the answer. Lengthen the job here if a benchmark ever has to
/// pass or fail a build.
/// <para>
/// The results are exported as Markdown so that they can be copied into <c>docs/BENCHMARKS.md</c>.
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
