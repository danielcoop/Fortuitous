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

## 5. Rehearse

`.github/workflows/publish.yml` does the packing, the checking and the pushing. Run by hand it stops
before the pushing:

```
gh workflow run publish.yml
```

It runs the whole CI matrix, packs with `ContinuousIntegrationBuild` (repository-relative source
paths, which is what makes two builds of one commit byte-identical), and then
`scripts/Check-Packages.ps1` confirms, for each of the five runtime packages:

- the assembly and its **XML docs** under `lib/netstandard2.1/` (`lib/net10.0/`
  for `Fortuitous.Storage` and `Fortuitous.Minting`). `GenerateDocumentationFile` has
  produced them since M6, which is not the same as shipping them
- `README.md`, so the NuGet listing is not blank
- a matching `.snupkg` containing the pdb
- the version, and the commit it was built from

`Fortuitous.Generators` is an analyzer and looks different on purpose: the assembly is
`analyzers/dotnet/cs/FortuitousGenerators.dll`, there is **no** `lib/` folder and no `.snupkg`, and the
nuspec declares no dependencies. A `lib/` folder there would deploy the generator with every game.

Finally it builds and runs a new project from the six packages alone. The packages are attached to
the run, to download and look at.

## 6. Tag, which publishes

The tag names the commit the packages are built from, and pushing it starts the release:

```
git tag -a v<version> -m "Fortuitous v<version>"
git push origin v<version>
```

The workflow refuses a tag that does not match the version in `Directory.Build.props`, is not on
`main`, or has no dated changelog entry. It then repeats step 5 and waits.

## 7. Approve

Open the run on GitHub, choose **Review deployments**, tick `nuget` and approve. The packages that
were checked are the ones pushed, `Fortuitous` first, because `Json`, `Scenarios`,
`Storage` and `Minting` depend on it.

**A pushed version is permanent.** NuGet allows unlisting, never deletion or replacement. There is
no fixing a bad package by pushing the same number again. If only some of the six were pushed,
**Re-run failed jobs** sends the rest.

## 8. One-time setup

There is no API key to store or leak. nuget.org trusts the workflow itself
([Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)), which
needs three things to exist:

- **On nuget.org**, under your username → *Trusted Publishing*, a policy: repository owner
  `danielcoop`, repository `Fortuitous`, workflow file `publish.yml` (the name alone), environment
  `nuget`, allowed to push new packages and new versions matching `Fortuitous*`.
- **On GitHub**, an environment named `nuget` with a **required reviewer**. The reviewer is the pause
  in step 7; without one, pushing a tag publishes with no further question.
- **On GitHub**, a repository variable `NUGET_USER` holding the nuget.org username, not the email
  address.

## 9. After

- Confirm all six listings render their README and show the correct license and repository link.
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
