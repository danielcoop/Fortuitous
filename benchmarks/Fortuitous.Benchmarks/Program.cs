using BenchmarkDotNet.Running;
using Fortuitous.Benchmarks;

// dotnet run -c Release --project benchmarks/Fortuitous.Benchmarks
//
// Results are the input to ARCHITECTURE §10's standing question — whether a low-allocation
// opening path is worth building — and are recorded in docs/BENCHMARKS.md with the machine they
// came off. A number without its machine is not a measurement.
BenchmarkSwitcher.FromAssembly(typeof(OpeningBenchmarks).Assembly).Run(args, new BenchmarkConfig());
