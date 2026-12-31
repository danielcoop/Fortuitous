# Versioning policy

Fortuitous follows [SemVer 2.0](https://semver.org), with one extra rule for changes to the random generator.

## Changes to the generator

**A change to `Xoshiro256StarStar.AlgorithmId` is always a major version.**

If the generator's output changes, everyone's code still compiles and the public API is the same, so SemVer
would allow a patch. But **every saved seed would stop reproducing its opening.** A player's replay would
show different cards, and you could not check what was in a pack somebody paid for.

## Which number changes

| Change | Version | Why |
|---|---|---|
| `AlgorithmId` changes, because the generator's sequence did | **Major** | Every persisted seed replays differently |
| `RandomSource.NextBounded` rejection behaviour changes | **Major** | Consumes a different number of raw draws, so every later value shifts. It needs a new `AlgorithmId` too (ARCHITECTURE §5.2) |
| Draw order changes: which draws are taken, or in what order | **Major** | Every later value shifts (CONTRIBUTING §4) |
| A shipped mechanic changes what a pool looks like at the selection roll | **Major** | This covers duplicate protection, pity and drawing without replacement. The same seed gives a different card |
| A new **opt-in** pool or slot property, off by default | **Minor** | Turning it on changes results; leaving it off changes nothing, and every existing golden file stays byte-identical |
| A public type or member added | **Minor** | Nothing breaks, but it cannot be removed later without a major version |
| A public type or member removed or changed | **Major** | Breaks compilation |
| `Fortuitous.Generators` names a constant differently for the same id | **Major** | Breaks compilation wherever the old name is used, and no approved listing moves. The rules are in [Typed constants](CONSTANTS.md) |
| A `Fortuitous.Json` schema version bump | **Major** if old documents stop loading; **minor** if they still do | The promise covers the JSON format and not the C# classes behind it (ARCHITECTURE §8). Adding one optional field, with older versions read unchanged, is minor |
| A new `CatalogueDiagnostic` code | **Minor** | A diagnostic does not stop content loading, so valid content stays valid |
| Performance work with byte-identical golden files | **Patch** | Same results, less work |
| Documentation, tests, benchmarks | **Patch** | |

When a release changes the algorithm, the first line of its changelog entry says so.

## Checking for API changes

`tests/Fortuitous.Tests/PublicApi/*.approved.txt` lists the public API of every shipped assembly, and a test
fails if the API no longer matches. **Read the diff of these files before you choose a version number.**

- **Removed or changed line:** a major version. It breaks everyone who used that member.
- **Added line:** a minor version. You cannot remove the member later without a major version, so decide
  now whether it is worth having.
- **No diff:** the API is the same. Behaviour may still have changed, and the golden files show that.

If the change is intended, regenerate the API listing or the golden files:

```
FORTUITOUS_REGENERATE_PUBLIC_API=1 dotnet test    # then review the diff, commit, re-run clean
FORTUITOUS_REGENERATE_GOLDEN=1 dotnet test
```

Both replace the expected files with the current behaviour and then **fail on purpose**, so that you notice and
review the change.

## Prerelease versions

A prerelease sorts below its release, so `1.0.0-rc.1` < `1.0.0-rc.2` < `1.0.0`. NuGet hides prereleases unless
you ask for them.

A prerelease that fixes the one before it can change only the suffix, such as `-rc.2`. If the public API
changes during a release candidate, the version before the suffix changes too.

## Your content is not versioned

**Using the same version of Fortuitous does not guarantee the same packs.** You also need the same seed, content
and context (ARCHITECTURE §5.1), and Fortuitous's version number says nothing about your content. Two games on
`Fortuitous 1.0.0` with different content get different packs from the same seed. Save an id for your content
with each seed, as [the determinism guarantee](DETERMINISM.md) explains.
