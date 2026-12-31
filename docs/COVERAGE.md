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

From CI on 2026-12-31, with 552 tests and generated code excluded. A Debug build on your machine can differ by
about a percentage point.

| Assembly | Line | Branch |
|---|---:|---:|
| `Fortuitous` | 88.93% | 79.17% |
| `Fortuitous.Economy` | 100.00% | 95.23% |
| `Fortuitous.Json` | 95.69% | 91.48% |
| `Fortuitous.Minting` | 100.00% | 100.00% |
| `Fortuitous.Storage` | 98.03% | 98.09% |

The floors guard against regression and are not a target. Lowering one is fine if the same commit says why,
for example because code was deleted. Most uncovered lines in `Fortuitous` are small value-type members such
as `GetHashCode` and `operator !=`. Testing those would raise the number and improve nothing.

## What is left out

- **`Fortuitous.Scenarios`** contains assertion helpers for other people's tests, and this repository does
  not call them all.
- **`Fortuitous.Consumer.NetStandard21`** only has to compile ([Unity and Godot](PLATFORMS.md)).
- **Generated code**, because the `System.Text.Json` generator writes thousands of lines this schema never
  reaches.

## What coverage cannot show

Coverage says whether a line ran, not whether it did the right thing. For example, `Fortuitous.Json` could
serialize by reflection instead of through its generated code with every line covered, and fail only in an
IL2CPP build. A test checks which serializer is in use.

Other checks protect what the library promises:

| Promise | What guards it |
|---|---|
| Same seed, same result, across platforms | Golden files, run on x64 **and** ARM64 |
| No floating point or unordered iteration in the selection path | `SelectionPathAuditTests`, reading the source on every build |
| The public API does not change by accident | `PublicApi/*.approved.txt`, compared on every run |
| Serialization stays AOT-safe | `PlatformConsumptionTests`, plus a manual Unity IL2CPP player build |
| The engine asks the collection once per pool | `RecordingCardCollection.Calls` |
| Caching reshaped pools changes no results | `ReshapedPoolCacheTests` |
