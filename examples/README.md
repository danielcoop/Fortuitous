# Examples

Fifteen example programs, numbered in the order they are worth reading. Each folder is named after
what it teaches, and each is **self-contained** — one `Program.cs` you can read start to finish,
with its own content, rather than a shared sample library you have to go and find.

```
dotnet run --project examples/01-hello-pack
```

| # | Example | What it teaches |
|---|---|---|
| 01 | [`01-hello-pack`](01-hello-pack) | The whole library in one file: cards, a pack, an opening |
| 02 | [`02-catalogue-and-identity`](02-catalogue-and-identity) | Printings, variants, ids, the rarity ladder, aliases, load-time validation |
| 03 | [`03-filters-and-pools`](03-filters-and-pools) | Every filter axis, three ways to author a pool, exact odds, without-replacement |
| 04 | [`04-slots-and-upgrades`](04-slots-and-upgrades) | Slots, **multi-tier upgrade chains**, a pity rule per tier, provenance |
| 05 | [`05-collections-and-duplicates`](05-collections-and-duplicates) | `ICardCollection`, owned cards, the three duplicate-protection policies |
| 06 | [`06-determinism-and-replay`](06-determinism-and-replay) | The four terms of the contract, the replay record, server-side verification, your own PRNG |
| 07 | [`07-json-content`](07-json-content) | The whole document schema, generated constants, error paths, round-tripping, schema versions |
| 08 | [`08-testing-with-scenarios`](08-testing-with-scenarios) | `Fortuitous.Scenarios`: scripted draws, provenance assertions, N+1 detection |
| 09 | [`09-interactive-console`](09-interactive-console) | An app you drive yourself — open packs, watch the context change the outcome |
| 10 | [`10-real-product-validation`](10-real-product-validation) | A real product, modelled end to end and checked against its published odds |
| 11 | [`11-blazor-pack-opening`](11-blazor-pack-opening) | A web front end: openings run on the server, revealed in 3D in the browser |
| 12 | [`12-unity-pack-opening`](12-unity-pack-opening) | A Unity game: the library as plugin DLLs, an animated opening, an IL2CPP build |
| 13 | [`13-saving-a-player`](13-saving-a-player) | `Fortuitous.Storage`: a player in a database, and two requests at once |
| 14 | [`14-numbered-copies`](14-numbered-copies) | Ignis #1 of 3: selling out, a request sent twice, and numbering without a database |
| 15 | [`15-paying-for-packs`](15-paying-for-packs) | `Fortuitous.Economy`: free packs on a timer, two currencies, bundles, prices in JSON, and a history |

01 through 08, and 13 through 15, print and exit, so they are also readable as output. 09 is interactive. 10 runs a
simulation and takes a minute. 11 is a web app. 12 is a Unity project, not a `dotnet` project:
it needs the Unity editor, and is not in the solution.

---

## Where each feature is demonstrated

Every public type in the shipped runtime assemblies appears in at least one example. If you are
looking for one thing in particular:

| Feature | Example |
|---|---|
| `CatalogueBuilder`, `SetBuilder`, sets and printings | 01, 02 |
| `CardId` / `SetId` / `Rarity` / `VariantDescriptor` / `AbstractCardId` / `Tag` | 02 |
| `PityCounterKey` | 04, 06, 08 |
| `Catalogue.GetCard` / `GetSet` / `TryGetSet` | 02, 07 |
| Typed constants generated from a document (`Fortuitous.Generators`) | 07 |
| Variants as separate printings; abstract cards | 02, 03, 07 |
| Tags | 02, 03 |
| `RarityLadder` — ranked, unranked, comparisons | 02, 03 |
| Card id aliases, `Catalogue.Resolve`, `CardResolution` | 02, 09 |
| `CatalogueValidationException` (errors) vs `CatalogueDiagnostic` (suspicions) | 02, 07 |
| `CardFilter` — set, rarity, `RarityAtLeast`, `RarityBetween`, variant, `WithoutVariant`, tag | 03 |
| `CardFilter.SelectFrom` / `Matches` | 03 |
| Declaring names once, as typed constants | 01, and every one after it |
| A filter naming something the catalogue does not hold | 03 |
| `CardPoolBuilder` — `Add`, `AddAll`, `Rest`, `WithoutReplacement` | 03, 09 |
| `Odds.OneIn` / `Odds.Ratio` / `TryGetOneIn`, and `CardPool.TryGetOdds` | 03, 09 |
| `CardPool.DrawsWithoutReplacement` | 03, 07, 09, 10 |
| `PackDefinitionBuilder`, `PackSlot`, `AddSlot` / `AddSlots` | 01, 04 |
| `SlotUpgrade` — a single upgrade | 01, 04 |
| `SlotUpgrade` — **multi-tier chains** | 04, 07, 08, 09 |
| `PityRule`, `PityCounters`, `PackDefinition.PityCounterKeys` | 04, 08 |
| `UpgradeSource`, `OpenedCard.UpgradeTier`, `WasUpgraded` | 04, 09 |
| `ICardCollection`, `OwnedCards`, `OwnedEntry`, `CardCollections` | 05 |
| `DuplicateProtection` — `None`, `ExcludeOwned`, `PreferNew`, and `Exhausted` | 05, 09 |
| `PrintRun` — cards limited to so many copies | 05, 07, 14 |
| `OpeningContext` as an input, not ambient state | 05, 06, 09 |
| `Xoshiro256StarStar`, `IRandomSource`, `RandomSource`, a custom generator | 06 |
| `SeedSource` — share seeds, never a generator; registered as a DI singleton | 06, 09, 11 |
| `OpeningReplayRecord`, `PoolOwnership`, server-side verification | 06 |
| `OpeningContext.WithContentId` / `OpeningReplayRecord.ContentId` — refusing a replay after a content patch | 06 |
| `JsonContent.Read` / `Write` / `SchemaVersion`, `LoadedContent` | 07, 10 |
| `JsonContentException` and its document paths | 07 |
| Schema versions 2 and 3, and reading an older document | 07 |
| `ScriptedRandomSource`, `RandomSources.AlwaysLowest` / `AlwaysHighest` | 08 |
| `OpeningResultAssert` (all of it), `OpeningAssertionException` | 08 |
| `RecordingCardCollection` and N+1 detection | 08 |
| `PlayerStore`, `PlayerSnapshot`, `PlayerConflictException` (`Fortuitous.Storage`) | 13, 14, 15 |
| `Purse`, `PriceList`, `FreePackRule` and the rest of `Fortuitous.Economy` | 15 |
| `OpeningAlreadySavedException`, `PlayerStore.WasSavedAsync`, `PurseHistoryEntry` | 15 |
| `JsonPrices` | 15 |
| `CopyStore`, `NumberOrder` (`Fortuitous.Storage`) | 14 |
| `CopyLedger`, `MintedCopy` and the two exceptions (`Fortuitous.Minting`) | 14 |
| Consumer data in side tables (art, flavour text) | 09 |
| Measuring pull rates against a published odds sheet | 08, 10 |

---

## 01 — Hello, pack

The smallest complete program: define a set, define a pack, open it. Read this one first even if
you skip the rest; everything later is this with one idea added at a time.

## 02 — The catalogue, and what identity means

A card is a **printing**, 1:1 with a set — a foil is its own `CardDefinition`, not a flag. Shows
the id value types and why they are types rather than strings, checked lookups, the rarity ladder with a tier
deliberately left off it, and card id aliases.

Ends on the distinction that runs through the whole library: a load-time **error** throws and the
content does not load (a retired id reused for a different card silently rewrites what players
own); a load-time **suspicion** surfaces as a diagnostic and the content still loads.

## 03 — Filters and pools

Every `CardFilter` axis with its matches printed, so the AND/OR rule is visible rather than
described: within an axis each method adds an *alternative*, and the four axes are ANDed.

Then the three ways to author a pool, exact `1 in N` odds converting to integer weights with no
rounding anywhere, and drawing **without replacement** — shown as the same six seeds opened both
ways, so the difference is a column you can read.

## 04 — Slots, upgrades and bad-luck protection

The upgrade mechanic in full, including **multi-tier chains**: `rare -> mythic -> secret`, each
tier's odds relative to the tier below and each carrying its own guarantee.

The centre of it is a run of 24 packs with the counters carried forward. Read the two counters
against each other: `mythic` moves every pack because every pack attempts that tier, while
`secret` moves only when the mythic tier fires — because a tier is *attempted* only when the tier
below it succeeds. That is what "guaranteed every 4" means on a second tier, and it is not
"every 4 packs".

## 05 — The player: collections and duplicate protection

`ICardCollection` is the whole of what the library asks of your storage: one method, deliberately
**bulk-shaped** so protection can never become an N+1 inside the selection loop.

Then the same seed under three protection policies, producing three different packs — the clearest
demonstration that the context is an *input* to the opening and not a decoration on it. Ends on
two things people file bugs about and neither is one: `Exhausted` when a player owns everything a
slot could offer, and a pack that repeats a card because protection guards against what you
*already owned*, not against the pack in progress.

## 06 — Determinism, and replaying an opening you did not run

The contract has four terms, not one: same seed **+ same content + same algorithm version + same
context**. Change the collection and the same seed is legitimately a different opening.

Builds a small server-side verifier over the replay record — verify, mismatch, and refuse-because-
the-algorithm-moved-on — and ends by plugging in a second PRNG to show the seam is real.

## 07 — Authoring content in JSON

One document using every authoring form the schema has, loaded and opened. Shows generated
variants, all three pool forms, `withoutReplacement`, and a nested upgrade tier. The document is a
file, `emberfall.json`, and `Fortuitous.Generators` turns it into the `Content` class the program uses.

Then the failure modes, because they are half of what a content format is for: a `JsonContentException`
names the failing path (`packs[0].slots[2].upgrade.upgrade.pool`), unknown properties are rejected
rather than ignored, and a broken *domain* rule still raises `CatalogueValidationException` from
the very same code that raises it for code-first content.

Ends on schema versioning — a version-1 document still loads, and a document may not use a field
newer than the version it declares — and on what writing normalises.

## 08 — Testing your content, without hunting for seeds

Every part of `Fortuitous.Scenarios`, written the way real xUnit tests would be. Script the draws
directly instead of searching for a seed that happens to produce what you want; both exhaustion
and out-of-range values throw, so a script that drifts out of step with the engine fails loudly
rather than silently testing something else.

Ends on `RecordingCardCollection`, which counts the bulk questions the engine asked. That count is
the only way to see the property ARCHITECTURE §6 exists to protect — nothing in an `OpeningResult`
would ever reveal a collection questioned once per *card* instead of once per *pool*.

## 09 — Interactive console

```
dotnet run --project examples/09-interactive-console
```

| Command | Effect |
|---|---|
| `sets` | List the available sets |
| `open <setid>` | Open a pack — e.g. `open emberfall` |
| `open <setid> <seed>` | Open a pack from a fixed seed, reproducibly |
| `collection` | Show what you own, with per-set completion |
| `protection` | Toggle duplicate protection on or off |
| `help` | Show the command list |
| `exit` | Quit |

Two things are worth doing by hand here. Run `open emberfall 12345` twice and get the identical
pack — then type `protection` and run it a third time and get a different one, because the
collection is part of the context the opening is a pure function of. And keep opening until the
rare slot goes two tiers up; `open emberfall 12345` does it immediately.

The pack is a three-common booster whose commons never repeat within a pack, with a rare slot that
upgrades to mythic 1 in 8 and then to the secret tier 1 in 4 of those, a guarantee on each tier.
The mythic pool is authored as odds — the foil is `1 in 5` — and the flavour text under a rare
pull comes from the example's own `Dictionary<CardId, string>`, not from `CardDefinition`: core
carries no art, stats or flavour text by design.

**What it is not.** The collection is an in-memory singleton that lives only as long as the
process. Fortuitous owns no storage; a real product would back `PlayerCollection` with a database,
and `GetOwned` would be a single `WHERE card_id IN (...)`.

## 10 — Real product validation

The M5 validation milestone: a **real product, modelled end to end and checked against its
publisher's own published odds**.

```
dotnet run --project examples/10-real-product-validation              # 200,000 packs
dotnet run --project examples/10-real-product-validation -- 50000 7   # count, seed
```

**What it models.** The *Bloomburrow* Play Booster (Magic: The Gathering, August 2024). Card data
comes from [Scryfall](https://scryfall.com) — 261 playable printings and 20 seasonal full-art
basics, matching the published 261-card main set exactly. The pack structure and odds come from
Wizards' ["Collecting Bloomburrow"](https://magic.wizards.com/en/news/feature/collecting-bloomburrow).

**What it reports.** Three verdicts, never two:

- `ok` / `OFF` — measured against a figure somebody published.
- `info` — no published figure exists to compare against. Deliberately *not* allowed to look like
  passing.

Rows are grouped by how firm their source is, because they are not equally firm: the seasonal land
distribution is official and precise, the 1-in-7 mythic rate is widely reported but not official,
and the wildcard slot rarity split is **not published anywhere** — so the simulation reports what
it predicts under a stated assumption, and infers what the real number must be for the published
average to hold.

**What it found.** Every published figure reproduces within tolerance. One structural property did
not: a real booster cannot deal the same common twice, and Fortuitous — where slots are
independent by design — produced one in **23.2% of packs**. That fired a trigger written down in
ARCHITECTURE §4.1 long before the evidence existed, and the escape hatch it named was adopted;
the rate is now 0.000% with every published figure still reproduced.

Full write-up, including two places the filter API could not express a real product and one
divergence that turned out to be the validator's own fault:
**[docs/M5-FINDINGS.md](../docs/M5-FINDINGS.md)**.

### Regenerating the content

`bloomburrow.json` is checked in — an example that needs the network to start is an example that
stops working the day the API changes. To rebuild it from Scryfall:

```
cd examples/10-real-product-validation && python import-scryfall.py
```

The importer makes two decisions worth knowing about, both explained in its header and in the
findings: basic lands are **relabelled** from Scryfall's `common` to `land` (the printed rarity
and the rarity a pack slot needs are not the same thing), and every pool is written as an
**explicit entry list** rather than a filter, because a generated foil inherits its base card's
rarity and the filter would otherwise reach it.

## 11 — Blazor pack opening

```
dotnet run --project examples/11-blazor-pack-opening
```

Opens http://localhost:5111. Two sets of its own: **Gloomwood**, a bioluminescent night forest, and
**Skyreach**, a sky of floating islands and airships. Each has its own booster shape and odds,
including a mythic → secret upgrade chain with pity on both tiers, without-replacement commons, a
foil one mythic in four or five, a retired id kept as an alias, and a promo that is not in packs.
They are presented as a game, each set in a world of its own (a dark forest, open sky over a sea of
cloud): you tear the foil pack open with a swipe, flip each card with a build-up scaled to its
rarity, then get the whole pack in a grid you can orbit, rearrange and inspect card by card. Each
card's art is a small animated 3D scene built in code; there are no image files. three.js is
vendored under `wwwroot/lib/three` (MIT).

**What it shows about the library.** The opening runs on the server, in `PlayerSession`, the moment
the wrapper tears. It is committed to the collection before the first card moves, so reveal order is
presentation only. Closing the tab mid-reveal cannot reroll a pack. The browser receives flat
records and never holds a seed it chose or a collection it could edit. The sidebar shows each
card's slot, pool, upgrade tier and whether pity fired, plus the pity counters and the replay record.
A seed box lets you replay an opening, and turning on duplicate protection shows the same seed giving
a different pack.

**Consumer data in a side table.** Every card's art key, type line and flavour live in
`Game/CardDesigns.cs`, keyed by `CardId`; core never sees them.

**What it is not.** The player lives as long as the browser tab (a scoped service per Blazor
circuit). A real product would persist it.

## 12 — Unity pack opening

Open the folder in Unity Hub and press Play; the editor builds the library into the project the
first time. Or build an IL2CPP Windows player without the editor: `./examples/12-unity-pack-opening/Build.ps1 -Run`.

A Unity game (Unity 6.7, Universal Render Pipeline) with two sets of sixteen designs and their foils,
sold in ten-card boosters. You charge the foil pack until it bursts, the cards spin out face down,
and each one hints at its rarity before you turn it: rares glow, mythics and secrets tremble, then
come forward, slow time and flash. The finished pack is two rows you can drag cards around in and
orbit. Every texture, mesh and effect is
made in code; there are no art assets.

**What it shows about the library.** How a Unity project consumes it: Unity does not read NuGet packages,
so the editor runs `dotnet publish` on `Fortuitous.Json` and copies the DLLs into `Assets/Plugins`. Content is
code-first: foils as variant printings linked by `AbstractCardId`, dedicated foil slots, and three
rare slots each carrying a rare → mythic → secret `SlotUpgrade` chain with pity on both tiers. `GameState` is the whole of the library's part. It holds the collection (as
`ICardCollection`), the pity counters and a `SeedSource`, and opens a pack with a fresh generator per
opening. Reveal order is presentation: the pack is committed before the first card moves. The HUD
shows the bad-luck counters and the replay record, including the content id.

See [its README](12-unity-pack-opening/README.md) for requirements and controls.

