# Code coverage

CI measures coverage for the packages that carry rules or hold player data, and fails if any of them
drops below **84% of lines or 73% of branches**.

## Running it

```
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1
```

The second command prints a table and exits non-zero if a package is below its floor or missing from the
report. CI runs the same two commands.

## Current figures

2026-12-30, 555 tests, generated code excluded:

| Assembly | Line | Branch |
|---|---:|---:|
| `Fortuitous` | 88.93% | 80.04% |
| `Fortuitous.Economy` | 100.00% | 95.34% |
| `Fortuitous.Json` | 95.36% | 92.17% |
| `Fortuitous.Minting` | 100.00% | 100.00% |
| `Fortuitous.Storage` | 99.73% | 97.29% |

The floors guard against regression and are not a target. Lowering one is fine if the same commit says why,
for example because code was deleted. Most uncovered lines in `Fortuitous` are small value-type members such
as `GetHashCode` and `operator !=`. Testing those would raise the number and improve nothing.

## What is left out

- **`Fortuitous.Scenarios`** contains assertion helpers for other people's tests, and this repository does
  not call them all.
- **`Fortuitous.Consumer.NetStandard21`** only has to compile ([PLATFORMS.md](PLATFORMS.md)).
- **Generated code**, because the `System.Text.Json` generator writes thousands of lines this schema never
  reaches. In August 2026, including it moved `Fortuitous.Json` from 87.52% of lines to 82.39%.

## What coverage cannot show

Coverage says whether a line ran, not whether it did the right thing. Between M4 and M6, `Fortuitous.Json`
serialized by reflection instead of through its generated code. Every line ran and every test passed, but
the package would have failed on its first IL2CPP build. A test that checks which serializer is in use
now guards against it.

Other checks protect what the library promises:

| Promise | What guards it |
|---|---|
| Same seed, same result, across platforms | Golden files, run on x64 **and** ARM64 |
| No floating point or unordered iteration in the selection path | `SelectionPathAuditTests`, reading the source on every build |
| The public API does not change by accident | `PublicApi/*.approved.txt`, compared on every run |
| Serialization stays AOT-safe | `PlatformConsumptionTests`, plus a manual Unity IL2CPP player build |
| The engine asks the collection once per pool | `RecordingCardCollection.Calls` |
| Caching reshaped pools changes no results | `ReshapedPoolCacheTests` |
