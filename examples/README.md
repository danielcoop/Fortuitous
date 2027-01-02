# Examples

There are sixteen example programs, numbered in the order we suggest reading them. Each folder is named after
what it teaches and has its own content, so you can read any of them without the others. Most are a single
`Program.cs`.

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
| 07 | [`07-json-content`](07-json-content) | The whole document schema, generated constants, error paths, round-tripping, schema versions, checking ids between releases |
| 08 | [`08-testing-with-scenarios`](08-testing-with-scenarios) | `Fortuitous.Scenarios`: scripted draws, provenance assertions, N+1 detection |
| 09 | [`09-interactive-console`](09-interactive-console) | An app you control: open packs, and see the player's collection change the result |
| 10 | [`10-real-product-validation`](10-real-product-validation) | A real product, checked against its published odds |
| 11 | [`11-blazor-pack-opening`](11-blazor-pack-opening) | A web front end: openings run on the server, revealed in 3D in the browser |
| 12 | [`12-unity-pack-opening`](12-unity-pack-opening) | A Unity game: the library as plugin DLLs, an animated opening, an IL2CPP build |
| 13 | [`13-saving-a-player`](13-saving-a-player) | `Fortuitous.Storage`: a player in a database, and two requests at once |
| 14 | [`14-numbered-copies`](14-numbered-copies) | Ignis #1 of 3: selling out, a request sent twice, and numbering without a database |
| 15 | [`15-paying-for-packs`](15-paying-for-packs) | `Fortuitous.Economy`: free packs on a timer, two currencies, bundles, prices in JSON, and a history |
| 16 | [`16-trading-cards`](16-trading-cards) | `Fortuitous.Trading`: a swap, a gift, a stale offer, and a request sent twice |

Examples 01–08 and 13–16 print their results and exit. 09 is interactive, 10 runs a simulation that takes a
few seconds, and 11 is a web app. 12 is a Unity project, so it needs the Unity editor and is not in the
solution.

## Find a feature

Every public type in the runtime packages appears in at least one example.

| Feature | Example |
|---|---|
| `CatalogueBuilder`, `SetBuilder`, sets and printings | 01, 02 |
| `CardId` / `SetId` / `Rarity` / `VariantDescriptor` / `AbstractCardId` / `Tag` | 02 |
| `PityCounterKey` | 04, 06, 08 |
| `Catalogue.GetCard` / `GetSet` / `TryGetSet` | 02, 07 |
| Typed constants generated from a document (`Fortuitous.Generators`) | 07 |
| Variants as separate printings; abstract cards | 02, 03, 07 |
| Tags | 02, 03 |
| `RarityLadder`: ranked, unranked, comparisons | 02, 03 |
| Card id aliases, `Catalogue.Resolve`, `CardResolution` | 02, 09 |
| `CatalogueValidationException` (errors) vs `CatalogueDiagnostic` (suspicions) | 02, 07 |
| `CardFilter`: set, rarity, `RarityAtLeast`, `RarityBetween`, variant, `WithoutVariant`, tag | 03 |
| `CardFilter.SelectFrom` / `Matches` | 03 |
| Declaring names once, as typed constants | 01, and every one after it |
| A filter naming something the catalogue does not hold | 03 |
| `CardPoolBuilder`: `Add`, `AddAll`, `Rest`, `WithoutReplacement` | 03, 09 |
| `Odds.OneIn` / `Odds.Ratio` / `TryGetOneIn`, and `CardPool.TryGetOdds` | 03, 09 |
| `CardPool.DrawsWithoutReplacement` | 03, 07, 09, 10 |
| `PackDefinitionBuilder`, `PackSlot`, `AddSlot` / `AddSlots` | 01, 04 |
| `SlotUpgrade`: a single upgrade | 01, 04 |
| `SlotUpgrade`: **multi-tier chains** | 04, 07, 08, 09 |
| `PityRule`, `PityCounters`, `PackDefinition.PityCounterKeys` | 04, 08 |
| `UpgradeSource`, `OpenedCard.UpgradeTier`, `WasUpgraded` | 04, 09 |
| `ICardCollection`, `OwnedCards`, `OwnedEntry`, `CardCollections` | 05 |
| `DuplicateProtection`: `None`, `ExcludeOwned`, `PreferNew`, and `Exhausted` | 05, 09 |
| `PrintRun`: cards limited to a number of copies | 05, 07, 14 |
| How `OpeningContext` changes the result | 05, 06, 09 |
| `Xoshiro256StarStar`, `IRandomSource`, `RandomSource`, a custom generator | 06 |
| `SeedSource`: sharing seeds between openings, registered as a DI singleton | 06, 09, 11 |
| `OpeningReplayRecord`, `PoolOwnership`, server-side verification | 06 |
| `OpeningContext.WithContentId` / `OpeningReplayRecord.ContentId`: refusing a replay after a content patch | 06 |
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
| `ContentManifest`, `ManifestProblem`: card ids that changed between releases | 07 |
| `CopyStore`, `NumberOrder` (`Fortuitous.Storage`) | 14 |
| `CopyLedger`, `MintedCopy` and the two exceptions (`Fortuitous.Minting`) | 14 |
| `Trade`, `TradeProblem` and the rest of `Fortuitous.Trading`; `TradeStore` (`Fortuitous.Storage`) | 16 |
| Consumer data in side tables (art, flavour text) | 09 |
| Measuring pull rates against a published odds sheet | 08, 10 |

## 01: Hello, pack

The smallest complete program. It defines a set, defines a pack and opens it. Read this one first, because
the others build on it.

## 02: The catalogue and card ids

A card is a **printing** and belongs to one set. A foil is a `CardDefinition` of its own. The example shows the
id types, checked lookups, the rarity ladder with one tier left off it, and card id aliases.

It ends with the two kinds of problem found when content loads. An **error** throws, and the content does not
load. For example, reusing a retired id for a different card would change what players own. A **suspicion** is
reported as a diagnostic, and the content still loads.

## 03: Filters and pools

This prints what each `CardFilter` axis matches, so you can see how filters combine. Within an axis, each method
adds an *alternative*. A card has to match every axis you use.

It then shows three ways to write a pool, exact `1 in N` odds converted to integer weights with no rounding, and
drawing **without replacement**. The same six seeds are opened both ways, side by side, so you can compare them.

## 04: Slots, upgrades and bad-luck protection

Upgrades, including **chains with several tiers**: `rare -> mythic -> secret`. Each tier's odds are relative to the
tier below, and each has its own guarantee.

The main part is a run of 24 packs that carries the counters forward. The `mythic` counter moves with every pack,
because every pack attempts that tier. The `secret` counter moves only when the mythic tier fires. So "guaranteed
every 4" on the second tier means every 4 mythics, and not every 4 packs.

## 05: Collections and duplicate protection

`ICardCollection` is all the library needs from your storage. It has one method, which asks about a whole pool at
once, so duplicate protection never sends a query for each card.

The same seed is opened under three protection policies and gives three different packs, because the player's
collection is part of the input.

It ends with two results that look like bugs and are not. A card reports `Exhausted` when the player already owns
everything the slot could offer. And a pack can repeat a card, because protection only looks at what the player
*already owned*.

## 06: Determinism and replay

To get the same result you need the same seed, **content, algorithm version and context**. If the collection
changes, the same seed can open a different pack.

The example builds a small server-side verifier on the replay record. It accepts a match, reports a mismatch, and
refuses a record made with a different algorithm. It then plugs in a second generator of its own.

## 07: Content in JSON

One document uses every feature of the schema: generated variants, all three kinds of pool, `withoutReplacement` and
a nested upgrade tier. The document is `emberfall.json`, and `Fortuitous.Generators` turns it into the `Content`
class the program uses.

The example then shows what happens when a document is wrong. `JsonContentException` gives the path that failed
(`packs[0].slots[2].upgrade.upgrade.pool`), and unknown properties are rejected. Content that breaks a rule of the
library raises `CatalogueValidationException`, from the same code that checks content written in C#.

It ends with schema versions and writing. A version-1 document still loads, but a document cannot use a field newer
than the version it declares. It also shows what changes when you write a document back out.

## 08: Testing your content

This uses every part of `Fortuitous.Scenarios`, written as you would write xUnit tests. You script the draws, so you
do not have to search for a seed that gives the result you want. A script throws if it runs out of values or a value
is out of range, so it cannot drift away from the engine and test something else.

It ends with `RecordingCardCollection`, which counts how often the engine asks about the collection. The engine should
ask once per *pool* and not once per *card* (ARCHITECTURE §6), and nothing in an `OpeningResult` would show you that.

## 09: Interactive console

```
dotnet run --project examples/09-interactive-console
```

| Command | Effect |
|---|---|
| `sets` | List the available sets |
| `open <setid>` | Open a pack, such as `open emberfall` |
| `open <setid> <seed>` | Open a pack from a fixed seed, reproducibly |
| `collection` | Show what you own, with per-set completion |
| `protection` | Toggle duplicate protection on or off |
| `help` | Show the command list |
| `exit` | Quit |

Try this: run `open emberfall 12345` twice, and you get the same pack both times. Then type `protection` and run it
again. The pack is different, because duplicate protection now takes your collection into account. That seed also
takes the rare slot up two tiers.

The booster has three commons that never repeat within a pack. Its rare slot upgrades to a mythic 1 time in 8, and 1
in 4 of those become a secret. Each tier has a guarantee. The mythic pool is written as odds, with the foil at
`1 in 5`. The flavour text under a rare comes from the example's own `Dictionary<CardId, string>`, because
`CardDefinition` has no art, stats or flavour text.

The collection is kept in memory and is lost when you exit. In a real product, `PlayerCollection` would use a database,
and `GetOwned` would be a single `WHERE card_id IN (...)`.

## 10: Real product validation

This models a real product, opens it many times, and compares the results with the publisher's odds.

```
dotnet run --project examples/10-real-product-validation              # 200,000 packs
dotnet run --project examples/10-real-product-validation -- 50000 7   # count, seed
```

**What it models.** The *Bloomburrow* Play Booster (Magic: The Gathering, August 2024). Card data
comes from [Scryfall](https://scryfall.com): 261 playable printings, which matches the published size of the main
set, and 20 seasonal full-art basics. The pack structure and odds come from
Wizards' ["Collecting Bloomburrow"](https://magic.wizards.com/en/news/feature/collecting-bloomburrow).

**What it reports.** Each row gets one of three results:

- `ok` or `OFF`: compared with a published figure.
- `info`: there is no published figure to compare with, so the row does not count as a pass.

Rows are grouped by how reliable their source is. The seasonal land odds are official. The 1-in-7 mythic rate is
widely reported but not official. The rarities in the wildcard slots are **not published anywhere**, so the simulation
states its assumption, reports what that predicts, and works out what the real number must be for the published average
to hold.

**What it shows.** Every published figure is reproduced within tolerance. The commons are drawn without
replacement, because a real booster cannot contain the same common twice; without that, 23.2% of these
packs would.

The results, and what a real product needs from its content, are in
**[Validation against a real product](../docs/REAL-PRODUCT-VALIDATION.md)**.

### Regenerating the content

`bloomburrow.json` is checked in, so the example runs without a network and does not depend on Scryfall's API. To
rebuild it from Scryfall:

```
cd examples/10-real-product-validation && python import-scryfall.py
```

The importer makes two choices, which its header explains:

- It changes the rarity of basic lands from Scryfall's `common` to `land`, because they have a slot of their own in the
  pack.
- It lists every pool entry instead of using a filter. A filter works too if it says `WithoutVariant()`, because a
  generated foil has its base card's rarity.

## 11: Blazor pack opening

```
dotnet run --project examples/11-blazor-pack-opening
```

Open http://localhost:5111. There are two sets: **Gloomwood**, a glowing forest at night, and **Skyreach**, a sky of
floating islands and airships. Each has its own booster and odds, with:

- a mythic → secret upgrade chain, and pity on both tiers
- commons that never repeat in a pack
- a foil for one mythic in four or five
- a retired id kept as an alias
- a promo that is not in packs

You swipe to tear the pack open and flip the cards one by one, with a longer build-up for rarer cards. The whole pack
then appears in a grid that you can orbit, rearrange and inspect. Each card's art is a small animated 3D scene made in
code, so there are no image files. A copy of three.js (MIT) is in `wwwroot/lib/three`.

**What it shows about the library.** The opening runs on the server, in `PlayerSession`, the moment
the wrapper tears. The cards are in the collection before the first one moves, so closing the tab during the reveal
cannot reroll a pack. The browser is only sent the results: it cannot choose a seed or edit the collection. The sidebar
shows each card's slot, pool, upgrade tier and whether pity fired, plus the pity counters and the replay record.
A seed box lets you replay an opening, and turning on duplicate protection shows the same seed giving
a different pack.

**Where the art is.** Each card's art key, type line and flavour text are in `Game/CardDesigns.cs`, keyed by `CardId`.
The library never sees them.

The player lasts only as long as the browser tab (a scoped service per Blazor circuit). A real product would save it.

## 12: Unity pack opening

Open the folder in Unity Hub and press Play; the editor builds the library into the project the
first time. Or build an IL2CPP Windows player without the editor: `./examples/12-unity-pack-opening/Build.ps1 -Run`.

A Unity game (Unity 6.7, Universal Render Pipeline) with two sets of sixteen designs and their foils,
sold in ten-card boosters. You hold the foil pack until it bursts, and the cards spin out face down. Rares glow before you
turn them. Mythics and secrets tremble, then come forward, slow time and flash. Afterwards you can drag the cards around
and orbit them. Every texture, mesh and effect is made in code, so there are no art files.

**What it shows about the library.** Unity does not read NuGet packages, so the editor runs `dotnet publish` on
`Fortuitous.Json` and copies the DLLs into `Assets/Plugins`. The content is written in C#. Foils are variant printings
linked by `AbstractCardId`, with slots of their own, and each of the three rare slots has a rare → mythic → secret
`SlotUpgrade` chain with pity on both tiers.

All opening goes through `GameState`. It holds the collection (as `ICardCollection`), the pity counters and a
`SeedSource`, and makes a new generator for each opening. The pack is saved to the collection before the first card
moves. The screen shows the bad-luck counters and the replay record, including the content id.

See [its README](12-unity-pack-opening/README.md) for requirements and controls.

