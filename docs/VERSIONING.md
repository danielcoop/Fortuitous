# Versioning policy

Fortuitous follows [SemVer 2.0](https://semver.org) — and SemVer is not sufficient on its own,
because the most disruptive change this library can make is one SemVer has no vocabulary for. This
document says what a version number is allowed to mean here, written down before it is needed
rather than improvised under pressure.

---

## The rule SemVer does not cover

**A change to `Xoshiro256StarStar.AlgorithmId` is a major version, whatever SemVer would permit.**

Changing the generator's output sequence breaks no compilation, removes no member, and changes no
signature. Every consumer's code builds. Nothing in the approved API listing moves. By the letter of
SemVer it is a patch.

It is also the single worst thing that can happen to a consumer of this library: **every seed they
have persisted stops reproducing its opening.** A player's replay shows different cards. A support
investigation into "I did not get the card the log says I got" finds nothing wrong. An audit of a
paid pack cannot be answered. That is more disruptive than most breaking API changes, and the
version number has to say so.

So:

| Change | Version | Why |
|---|---|---|
| `AlgorithmId` bump — the generator's sequence changes | **Major** | Every persisted seed replays differently |
| `RandomSource.NextBounded` rejection behaviour changes | **Major** | Consumes a different number of raw draws, so it reshapes every sequence downstream — this is why it bumps `AlgorithmId` (ARCHITECTURE §5.2) |
| Draw order changes — which draws are taken, or in what order | **Major** | Same effect as the above, reached by a different route (CONTRIBUTING §4) |
| A shipped mechanic changes what a pool looks like at the selection roll | **Major** | Duplicate protection, pity, without-replacement. Same seed, different card |
| A new **opt-in** pool or slot property, off by default | **Minor** | M5.1's precedent: turning it on changes results, leaving it off changes nothing, and every pre-existing golden file came through byte-identical |
| A public type or member added | **Minor** | Additive to the approved listing, and permanent once shipped |
| A public type or member removed or changed | **Major** | Breaks compilation |
| `Fortuitous.Generators` names a constant differently for the same id | **Major** | Breaks compilation wherever the old name is used, and no approved listing moves. The rules are in [CONSTANTS.md](CONSTANTS.md) |
| A `Fortuitous.Json` schema version bump | **Major** if old documents stop loading; **minor** if they still do | The schema is the committed contract, not the DTOs (§8). Version 2's precedent: one optional field added, version 1 read unchanged, therefore minor |
| A new `CatalogueDiagnostic` code | **Minor** | Diagnostics are non-fatal and additive; content that was valid stays valid |
| Performance work with byte-identical golden files | **Patch** | M7's precedent |
| Documentation, tests, benchmarks | **Patch** | |

**The changelog says it first.** When a release changes the algorithm, that fact is the opening line
of the entry — not a bullet in the middle of it. A consumer skimming release notes must not be able
to miss it.

---

## The approved API listing is the breaking-change detector

`tests/Fortuitous.Tests/PublicApi/*.approved.txt` pins the public surface of every shipped assembly
and fails the build on any change to it. That makes it the release checklist's most reliable input:
**read its diff rather than relying on somebody remembering what they changed.**

- A line **removed or changed** → major. It breaks every consumer who used it.
- A line **added** → minor, and permanent. An added member can never be withdrawn without a major,
  so the listing's diff is also the last chance to decide the commitment is worth making.
- **No diff** → the surface is unchanged, which says nothing about behaviour. The golden files are
  what speak to behaviour, and they are read separately.

Both files are regenerated deliberately, never automatically:

```
FORTUITOUS_REGENERATE_PUBLIC_API=1 dotnet test    # then review the diff, commit, re-run clean
FORTUITOUS_REGENERATE_GOLDEN=1 dotnet test
```

Both rewrite the expectation from current behaviour and then **fail on purpose**, so a regeneration
cannot pass unnoticed in the same run that caused it.

---

## Prerelease versions

`1.0.0-rc.1` is the first published version. Prerelease identifiers sort below the release they
precede, so `1.0.0-rc.1` < `1.0.0-rc.2` < `1.0.0`, and NuGet hides prereleases from default listings
unless a consumer opts in.

**What the prerelease is saying.** The public surface is frozen and pinned, the engine is finished,
pack outcomes are pinned against golden files on x64 and ARM64 — and two things listed in ROADMAP M8
remained genuinely unverified rather than merely unlisted: no Unity device build had run, and
nothing outside this repository had consumed the library. The `-rc` suffix is what those two facts
sound like as a version number. The first was settled on 2026-12-14 by a Unity IL2CPP player build
(PLATFORMS.md). The second still stands.

**What ends the prerelease.** A Unity device build on IL2CPP, per [PLATFORMS.md](PLATFORMS.md) (done 2026-12-14, Windows x64) — the manual steps CI cannot perform. The M4-to-M6 serialization
regression would have failed first on a device and nowhere else, which is the standing argument for
not calling this `1.0.0` until a device has run it.

Prereleases may fix a defect in a previous prerelease with a bumped suffix (`-rc.2`) rather than a
new version prefix. The API listing still governs: a surface change during rc means the prefix moves
too.

---

## What a version number does not promise

**A version match is not a determinism guarantee.** The contract is *same seed + same content + same
algorithm version + same context* (ARCHITECTURE §5.1), and **content is not part of any version
number Fortuitous publishes.** Two consumers on `Fortuitous 1.0.0` with different content get
different openings from the same seed, correctly. Persist the content identity alongside the seed;
see [DETERMINISM.md](DETERMINISM.md).

This is the one place the versioning policy hands a responsibility back to the consumer rather than
absorbing it, and it does so deliberately: core owns no content.
