using BenchmarkDotNet.Running;
using Fortuitous.Benchmarks;

// dotnet run -c Release --project tests/Fortuitous.Benchmarks
//
// Record the results in docs/BENCHMARKS.md, together with the machine they came from.
BenchmarkSwitcher.FromAssembly(typeof(OpeningBenchmarks).Assembly).Run(args, new BenchmarkConfig());
