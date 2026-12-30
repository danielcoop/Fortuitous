# Release checklist

The rules a version number must obey are in [VERSIONING.md](VERSIONING.md). This is the sequence for
getting one out. Every step here exists because skipping it produced, or would produce, a specific
defect — the reasons are attached rather than assumed.

---

## 1. The tree must be committed before anything is packed

**This is not housekeeping; it is a correctness step.** `PublishRepositoryUrl` puts the repository
URL *and the current commit SHA* into every package, and Source Link uses that SHA to send a
debugger to the source. Packing a dirty tree produces a package whose nuspec claims a commit that
does not contain the code inside it — so stepping into it lands on the wrong source, silently.

For a library whose whole proposition is "same inputs, same output", shipping an artefact that
misreports its own provenance is the worst possible first impression.

```
git status --short          # must be empty
git log --oneline -1        # this SHA is what goes in the package
```

## 2. Green on a clean build

```
dotnet build -c Release
dotnet test -c Release
```

`TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` mean the build is also the lint step, and
`GenerateDocumentationFile` means an undocumented public member fails it (CS1591).

## 2b. Coverage floors

```
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1
```

CI gates this, so a release built from a green commit has already passed it. Run it anyway before a
release: the check also fails when an assembly is *absent* from the report, which is how a renamed
package or a broken filter would otherwise ship as a silent green. See [COVERAGE.md](COVERAGE.md).

## 3. Read the two diffs that decide the version number

Neither of these is a test to fix. Each is a question to answer.

```
git diff tests/Fortuitous.Tests/PublicApi/    # the breaking-change detector
git diff tests/Fortuitous.Tests/Golden/       # the determinism detector
```

- **A line removed or changed in an approved listing → major.** It breaks every consumer who used it.
- **A line added → minor, and permanent.** This is the last moment to decide the commitment is worth
  making; an added member cannot be withdrawn without a major.
- **A golden file that moved → stop.** Either it is an intended behaviour change, in which case the
  release is at least a minor and the changelog says what changed and for whom, or it is a
  determinism bug and the release does not happen.
- **`AlgorithmId` changed → major, and it is the changelog's opening line.** See VERSIONING.md.

## 4. Update the changelog before tagging, not after

[CHANGELOG.md](../CHANGELOG.md) gets the version, the date, and — if the algorithm moved — that fact
in its first line. Change `unreleased` to the release date.

## 5. Pack

```
dotnet pack -c Release -o artifacts -p:ContinuousIntegrationBuild=true
```

`ContinuousIntegrationBuild` normalises source paths to repository-relative ones, which is what makes
two builds of one commit byte-identical. It is deliberately off during ordinary development because
it breaks stepping into local source, so a release build has to ask for it — CI sets it through
`GITHUB_ACTIONS`.

## 6. Verify the artefacts before they leave the machine

A `.nupkg` is a zip. Open it and confirm, for each of the three runtime packages:

- `lib/netstandard2.1/<name>.dll`
- `lib/netstandard2.1/<name>.xml` — **the XML docs.** `GenerateDocumentationFile` has produced them
  since M6, which is not the same as shipping them
- `README.md` — so the NuGet listing is not blank
- a matching `.snupkg` containing `lib/netstandard2.1/<name>.pdb`
- in the nuspec, a `<repository>` element whose `commit` is the SHA from step 1

`Fortuitous.Generators` is an analyzer and looks different on purpose: the assembly is
`analyzers/dotnet/cs/FortuitousGenerators.dll`, there is **no** `lib/` folder and no `.snupkg`, and the
nuspec declares no dependencies. A `lib/` folder there would deploy the generator with every game.

```powershell
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::OpenRead("artifacts\Fortuitous.<version>.nupkg").Entries.FullName
```

Then install it somewhere clean and confirm it actually resolves:

```
dotnet new classlib -o /tmp/probe && cd /tmp/probe
dotnet add package Fortuitous --version <version> --source <path-to>/artifacts --prerelease
```

## 7. Tag

The tag names the commit the packages were built from — the same SHA now embedded in them.

```
git tag -a v<version> -m "Fortuitous v<version>"
git push origin v<version>
```

## 8. Push the packages

Push the main package last: if a dependent package is on the feed before the thing it depends on,
a consumer can hit a resolution failure in the gap.

```
dotnet nuget push artifacts/Fortuitous.Json.<version>.nupkg      -s https://api.nuget.org/v3/index.json -k <key>
dotnet nuget push artifacts/Fortuitous.Scenarios.<version>.nupkg -s https://api.nuget.org/v3/index.json -k <key>
dotnet nuget push artifacts/Fortuitous.Generators.<version>.nupkg -s https://api.nuget.org/v3/index.json -k <key>
dotnet nuget push artifacts/Fortuitous.<version>.nupkg           -s https://api.nuget.org/v3/index.json -k <key>
```

`.snupkg` files are pushed automatically alongside their `.nupkg` by `dotnet nuget push`.

**A pushed version is permanent.** NuGet allows unlisting, never deletion or replacement. There is
no fixing a bad package by pushing the same number again.

## 9. After

- Confirm all four listings render their README and show the correct license and repository link.
- `dotnet add package Fortuitous --prerelease` from a machine that has never seen this repository.
- Open a GitHub release against the tag, with the changelog entry as its body.
- Bump `VersionSuffix` in `Directory.Build.props` for the next prerelease, or clear it for the
  release.

---

## Before the prerelease becomes 1.0.0

Two things block the plain `1.0.0`, and neither can be checked by CI. Both are recorded in
[PLATFORMS.md](PLATFORMS.md):

- **A Unity IL2CPP device build**, exercising content loading: `platforms/unity-smoke/Run-UnitySmoke.ps1`.
  The M4-to-M6 serialization regression passed every test and every round trip on this machine, and
  would have failed on the first device build. Passed 2026-12-14 on Windows x64; rerun it on the
  release commit.

The ARM64 half of the CI matrix is a third item worth confirming has actually run green on the
release commit rather than merely being configured.
