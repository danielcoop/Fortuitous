# Code coverage

Coverage is measured over **`Fortuitous` and `Fortuitous.Json`** — the two packages that carry
domain rules — and gated in CI against a floor. This document says how to run it, why the scope and
the exclusions are what they are, and, more importantly, **what a coverage number cannot tell you
about this library.**

---

## Running it

```
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1
```

The first command writes `TestResults/<guid>/coverage.cobertura.xml`. The second reads the newest
one, prints a per-assembly table, and exits non-zero if anything is below its floor. CI runs exactly
these two commands, in a `coverage` job separate from the platform matrix.

---

## Baseline

**2026-08-31, 232 tests, generated code excluded:**

| Assembly | Line | Branch |
|---|---:|---:|
| `Fortuitous` | 84.97% | 74.84% |
| `Fortuitous.Json` | 87.52% | 83.33% |

Floors are **84% line and 73% branch, per assembly** — a little under the current figures, which is
the point. They are a **ratchet against regression, not a target.** Nothing here is trying to reach
100%, and a change that lowers a floor is legitimate when the reason is written down in the same
commit: code deleted, a branch that can no longer be reached, a mechanic removed.

Coverage is checked on one runner, not four. The platform matrix exists to catch platforms
*disagreeing about results* — a thing coverage cannot show, since the same tests execute the same
lines everywhere.

---

## What is measured, and what is not

**`Fortuitous.Scenarios` is excluded**, at 58% and correctly so. It exists so *other people* can
assert things; its uncovered members are assertion helpers this repository happens not to call.
Measuring it would say nothing about whether the engine is tested, and including it would drag a
combined figure down for a reason that has no bearing on quality.

**`Fortuitous.Consumer.NetStandard21` is excluded.** It asserts nothing and exists only to fail to
build (see [PLATFORMS.md](PLATFORMS.md)), so it scores 0% *by design* while proving precisely what
it was written to prove.

**Generated code is excluded, and for `Fortuitous.Json` that is the difference between a meaningful
number and a meaningless one.** The `System.Text.Json` source generator emits
`ContentSerializerContext`: thousands of lines of serialization plumbing, much of it paths this
schema can never reach. Including it reported **82.39% line / 68.05% branch**; excluding it reports
**87.52% / 83.33%**. The second pair describes the loader somebody wrote. The first describes the
generator's shape, and would have had a contributor "improving coverage" by writing tests against
machine-generated code.

---

## What coverage cannot tell you here

**This library's worst bug to date was in fully covered code.**

Between M4 and M6, `Fortuitous.Json` serialized **by reflection** rather than through its
source-generated context. Its options object assigned `TypeInfoResolver = Default` from a static
initializer that read that lazy `Default` before it existed, so the resolver was null and
`System.Text.Json` quietly substituted the reflection-based one. Every line executed. Every test
passed. Every round trip matched the golden files byte for byte. The package would have failed on
the first IL2CPP build — on somebody's phone.

Coverage would have reported that code green throughout, because coverage answers "was this line
executed?" and the defect was in *which implementation the line resolved to at runtime*. What caught
it was a test asserting the resolver actually in use after real work (`PlatformConsumptionTests`),
plus a source audit forbidding the package from building a `JsonSerializerOptions` at all.

That is the general shape. The properties this library actually promises are guarded by things
coverage has no opinion about:

| Promise | What guards it |
|---|---|
| Same seed, same result, across platforms | Golden files, run on x64 **and** ARM64 |
| No floating point or unordered iteration in the selection path | `SelectionPathAuditTests`, reading the source on every build |
| The public surface does not move by accident | `PublicApi/*.approved.txt`, diffed every run |
| Serialization stays AOT-safe | `PlatformConsumptionTests`, plus a manual device build that has **not** yet happened |
| The engine asks the collection once per pool | `RecordingCardCollection.Calls` |
| The M7 cache changed no behaviour | A differential test against equal-but-distinct pool objects |

A 100% coverage number would leave every one of those unverified. Treat the floor as a smoke alarm,
not a certificate.

---

## Where the current gaps are

Most of the uncovered lines in `Fortuitous` are **value-type boilerplate the language requires and
no test calls**: `GetHashCode`, `operator !=`, `CompareTo`, and `ToString` on `OwnedEntry`,
`PoolEntry`, `AbstractCardId` and `VariantDescriptor`, plus unused constructor overloads on
`CatalogueValidationException`. Writing tests for those would raise the number and improve nothing.

Two gaps are worth a second look, and neither is urgent:

- **`CardCollections` at 41%** — the in-memory collection's less-travelled paths. It ships in the
  public surface, so a consumer can reach code this repository's own tests do not.
- **`PoolReader` at 66%, the lowest real figure in either package.** It is also the most defensive
  code in `Fortuitous.Json` — dangling pool references, odds-and-weights conflicts, malformed
  entries — which means the uncovered lines are largely *error paths*. Error paths are exactly where
  an untested branch produces a confusing message instead of a clear one, and §7.1 promises that
  every document error names the failing path. That promise is only checked where a test exercises
  it.

Neither blocks the release. Both are honest candidates for the next time somebody wants to raise the
floor for a reason rather than for a number.
