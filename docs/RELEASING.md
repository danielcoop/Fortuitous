# Release checklist

These are the steps for a release. [Versioning policy](VERSIONING.md) says how to choose the version number.

## 1. Commit everything

Every package contains the repository URL *and the current commit SHA*, and a debugger uses that SHA to find the
source. If you pack with uncommitted changes, the package names a commit that does not have its code, and a
debugger shows the wrong source without a warning.

```
git status --short          # must be empty
git log --oneline -1        # this SHA is what goes in the package
```

## 2. Build and test

```
dotnet build -c Release
dotnet test -c Release
```

The build is also the lint step. A warning, a style problem or an undocumented public member (CS1591) fails it.

## 3. Check coverage

```
dotnet test --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory TestResults
pwsh ./scripts/Check-Coverage.ps1
```

CI runs this too, so a commit that passed CI has already passed it. It also fails when an assembly is *missing*
from the report, which catches a renamed package or a broken filter. See [Code coverage](COVERAGE.md).

## 4. Choose the version number

Read these two diffs. If either shows a change, decide what it means before you touch the tests.

```
git diff tests/Fortuitous.Tests/PublicApi/    # the breaking-change detector
git diff tests/Fortuitous.Tests/Golden/       # the determinism detector
```

- **A line was removed or changed in an API listing:** a major version. It breaks everyone who used it.
- **A line was added:** a minor version. You cannot remove the member later without a major version, so
  decide now whether it is worth having.
- **A golden file changed:** stop. If you meant to change the behaviour, the release is at least a minor
  version, and the changelog says what changed and for whom. If you did not, it is a determinism bug, so do not
  release.
- **`AlgorithmId` changed:** a major version, and the first line of the changelog entry says so.

## 5. Update the changelog

Do this before you tag. Give the entry in [CHANGELOG.md](../CHANGELOG.md) the version, and change `unreleased` to
the release date. If the algorithm changed, say so in the first line.

## 6. Rehearse

`.github/workflows/publish.yml` packs, checks and publishes. If you run it by hand, it stops before publishing:

```
gh workflow run publish.yml
```

It runs all of CI, then packs with `ContinuousIntegrationBuild`, which makes two builds of one commit
byte-identical. `scripts/Check-Packages.ps1` then checks that each of the seven runtime packages has:

- the assembly and its **XML docs** under `lib/netstandard2.1/` (`lib/net10.0/`
  for `Fortuitous.Storage`)
- `README.md` and `icon.png`, for the NuGet listing
- a matching `.snupkg` containing the pdb
- the right version, and the commit it was built from

`Fortuitous.Generators` is an analyzer, so its package is different. The assembly is
`analyzers/dotnet/cs/FortuitousGenerators.dll`, there is **no** `lib/` folder and no `.snupkg`, and the
nuspec declares no dependencies. With a `lib/` folder, the generator would ship inside every game.

Finally, it builds and runs a new project that uses only the eight packages. You can download the packages from
the run.

## 7. Push the tag

Pushing the tag starts the release, and the packages are built from the commit it names:

```
git tag -a v<version> -m "Fortuitous v<version>"
git push origin v<version>
```

The workflow refuses a tag that does not match the version in `Directory.Build.props`, is not on
`main`, or has no dated changelog entry. It then repeats step 6 and waits.

## 8. Approve

Open the run on GitHub, choose **Review deployments**, tick `nuget` and approve. The workflow
publishes the packages it checked, each after the ones it depends on: `Fortuitous` first, `Economy` before `Json`, and
`Minting` before `Trading`, and all of those before `Storage`. It then creates the GitHub release from the changelog entry.

**A published version is permanent.** On NuGet you can unlist a version, but you cannot delete it or replace it. If only
some of the eight packages were published, **Re-run failed jobs** sends the rest.

## 9. Check the release

- Check that all eight pages on nuget.org show the README, the license and the repository link.
- Run `dotnet add package Fortuitous` on a machine that has never had this repository. Add `--prerelease` for
  a prerelease.
- Check that the tag has a GitHub release, with the changelog entry as its text.
- Check that the website shows the new version's guides. A prerelease does not update it. To correct the
  website between releases, run `gh workflow run docs.yml`. That publishes everything on `main`, including
  guides to features that are not released yet.
- Set the next version in `Directory.Build.props`. A prerelease also needs a `VersionSuffix`.

## Extra checks for a stable release

CI cannot check this:

- **The Unity example works as an IL2CPP build of the release commit:**
  `examples/12-unity-pack-opening/Build.ps1 -Run`. It does not load JSON, which last passed in IL2CPP on
  2026-12-31, with the generator ([Unity and Godot](PLATFORMS.md)). Check those again if `Fortuitous.Json` has
  changed how it serializes, or the generator has changed.

Also confirm that the ARM64 jobs passed on the release commit.

## One-time setup

There is no API key. nuget.org trusts the workflow itself
([Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)), which needs:

- **On nuget.org**, under your username → *Trusted Publishing*, a policy: repository owner
  `danielcoop`, repository `Fortuitous`, workflow file `publish.yml` (the name alone), environment
  `nuget`, allowed to push new packages and new versions matching `Fortuitous*`.
- **On GitHub**, an environment named `nuget` with a **required reviewer**. That is what makes the workflow wait
  in step 8. Without a reviewer, pushing a tag publishes straight away. The environment accepts only
  `v*` tags, so a workflow run on a branch cannot publish.
- **On GitHub**, the environment `github-pages` accepts `main` and `v*` tags, so that a release can publish
  the website.
- **On GitHub**, a tag ruleset that stops `v*` tags being moved or deleted. A tag pushed by mistake stays,
  so check the version before pushing it.
- **On GitHub**, a repository variable `NUGET_USER` holding the nuget.org username, not the email
  address.
