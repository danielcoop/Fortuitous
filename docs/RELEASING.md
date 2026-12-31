# Release checklist

The rules a version number must obey are in [VERSIONING.md](VERSIONING.md). These are the steps for
releasing one, with the reason for each.

---

## 1. The tree must be committed before anything is packed

`PublishRepositoryUrl` puts the repository URL *and the current commit SHA* into every package, and
Source Link uses that SHA to send a debugger to the source. Packing a dirty tree produces a package that
names a commit without the code inside it, so a debugger silently shows the wrong source.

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
release: it also fails when an assembly is *missing* from the report, which catches a renamed package or
a broken filter. See [COVERAGE.md](COVERAGE.md).

## 3. Read the two diffs that decide the version number

If either diff shows a change, decide what it means before you touch the tests.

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

[CHANGELOG.md](../CHANGELOG.md) gets the version and the date. If the algorithm changed, say so in the first line. Change `unreleased` to the release date.

## 5. Rehearse

`.github/workflows/publish.yml` does the packing, the checking and the pushing. Run by hand it stops
before the pushing:

```
gh workflow run publish.yml
```

It runs the whole CI matrix, packs with `ContinuousIntegrationBuild` (repository-relative source
paths, which is what makes two builds of one commit byte-identical), and then
`scripts/Check-Packages.ps1` confirms, for each of the six runtime packages:

- the assembly and its **XML docs** under `lib/netstandard2.1/` (`lib/net10.0/`
  for `Fortuitous.Storage`). Building
  them is not the same as shipping them
- `README.md` and `icon.png`, for the NuGet listing
- a matching `.snupkg` containing the pdb
- the version, and the commit it was built from

`Fortuitous.Generators` is an analyzer and looks different on purpose: the assembly is
`analyzers/dotnet/cs/FortuitousGenerators.dll`, there is **no** `lib/` folder and no `.snupkg`, and the
nuspec declares no dependencies. A `lib/` folder there would deploy the generator with every game.

Finally it builds and runs a new project from the seven packages alone. The packages are attached to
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
were checked are the ones pushed, each after the ones it
depends on: `Fortuitous` first, `Economy` before `Json`, and `Minting` and `Economy` before `Storage`.

**A pushed version is permanent.** NuGet allows unlisting, never deletion or replacement. There is
no fixing a bad package by pushing the same number again. If only some of the seven were pushed,
**Re-run failed jobs** sends the rest.

## 8. One-time setup

There is no API key to store or leak. nuget.org trusts the workflow itself
([Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)), which
needs these to exist:

- **On nuget.org**, under your username → *Trusted Publishing*, a policy: repository owner
  `danielcoop`, repository `Fortuitous`, workflow file `publish.yml` (the name alone), environment
  `nuget`, allowed to push new packages and new versions matching `Fortuitous*`.
- **On GitHub**, an environment named `nuget` with a **required reviewer**. The reviewer is the pause
  in step 7; without one, pushing a tag publishes with no further question. The environment accepts only
  `v*` tags, so a workflow run on a branch cannot publish.
- **On GitHub**, a tag ruleset that stops `v*` tags being moved or deleted. A tag pushed by mistake stays,
  so check the version before pushing it.
- **On GitHub**, a repository variable `NUGET_USER` holding the nuget.org username, not the email
  address.

## 9. After

- Confirm all seven listings render their README and show the correct license and repository link.
- `dotnet add package Fortuitous` from a machine that has never seen this repository. Add `--prerelease` for
  a prerelease.
- Open a GitHub release against the tag, with the changelog entry as its body.
- Bump `VersionSuffix` in `Directory.Build.props` for the next prerelease, or clear it for the
  release.

---

## Before a release that is not a prerelease

CI cannot check this:

- **The Unity example works as an IL2CPP build of the release commit:**
  `examples/12-unity-pack-opening/Build.ps1 -Run`. It does not load JSON, which last passed in IL2CPP on
  2026-12-31, with the generator ([PLATFORMS.md](PLATFORMS.md)). Check those again if `Fortuitous.Json` has
  changed how it serializes, or the generator has changed.

Also confirm that the ARM64 jobs passed on the release commit.
