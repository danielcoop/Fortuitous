# Examples

| Example | What it is for |
|---|---|
| [`Fortuitous.Example.Console`](#fortuitousexampleconsole) | Learn the model interactively — open packs, watch provenance, see determinism hold |
| [`Fortuitous.Example.RealWorld`](#fortuitousexamplerealworld) | Check the model against reality — a real product, real card data, published odds |

---

## Fortuitous.Example.Console

An interactive console app: open packs from two sample sets and inspect what you own.

```
dotnet run --project examples/Fortuitous.Example.Console
```

### Commands

| Command | Effect |
|---|---|
| `sets` | List the available sets |
| `open <setid>` | Open a pack — e.g. `open emberfall` |
| `open <setid> <seed>` | Open a pack from a fixed seed, reproducibly |
| `collection` | Show what you own, with per-set completion |
| `protection` | Toggle duplicate protection on or off |
| `help` | Show the command list |
| `exit` | Quit |

### What it demonstrates

**Determinism.** Run `open emberfall 12345` twice and you get the identical pack. Every opening prints the seed it used, so any result can be reproduced exactly. This is the library's central promise, and the reason it ships its own PRNG rather than using `System.Random`.

**The context is an input, not a footnote.** Type `protection` and open that same seed again: the pack is different. Duplicate protection reads your collection, so the collection is part of what the opening is a pure function *of*. Replaying an opening months later means replaying the context alongside the seed — which is exactly why the library refuses to hide either one inside the opener.

**Provenance.** Each card reports the slot that produced it, the pool it was drawn from, whether the slot's upgrade fired, and whether duplicate protection touched the draw. The rare slot upgrades to mythic 1 in 8 — when it does, the output shows the slot keeping its own name while the *pool* becomes the mythic one.

**Bad-luck protection.** The mythic upgrade is guaranteed by the sixteenth pack. The library keeps no state between openings: each result hands back the updated pity counters, the example stores them on its collection, and the next opening passes them in. Miss counts print under a pack whenever any stand against you.

**Odds authoring.** The mythic pool is written as odds rather than weights — the foil is `1 in 5`, and `Rest(...)` gives the remainder to the regular printing. Conversion to integer weights is exact, so the pool draws at precisely the odds written.

**Rarity as a label.** Cards carry a rarity; the pull odds live in the pack's slots. The catalogue declares the ladder `common < uncommon < rare < mythic`. Emberfall also has a `promo` card, deliberately left off the ladder — it exists in the set and shows in your collection, but no pack slot names it, so it can never be pulled.

**Variants as separate printings.** `Ignis, the First Flame` exists twice: a regular printing and a foil one, each its own card definition, linked by a shared abstract card id. They have separate entries in your collection, and the mythic pool prices the foil at `1 in 5` by name.

**Consumer data in side tables.** The flavour text shown under rare and mythic pulls comes from a `Dictionary<CardId, string>` in the example, not from `CardDefinition`. The library carries no art, stats, or flavour text — that is the consumer's, by design.

**Aliases.** `Obsidian Colossus` was renamed from `obsidian-giant`. The old id still resolves through `Catalogue.TryGetCard`, which is what lets a collection saved before a rename keep working.

### What it is not

The collection is an in-memory singleton that lives only as long as the process — it is a sample, not a pattern to copy. Fortuitous owns no storage and generates no ambient state; a real product would back the collection with a database.

`PlayerCollection` implements `ICardCollection`, which is the whole of what the library asks of a consumer's storage. The interface is deliberately bulk-shaped: the engine asks about a pool's cards in one call rather than one card at a time, so duplicate protection never becomes an N+1 query inside the selection loop. A real implementation would issue a single `WHERE card_id IN (...)`.

### A note on pool construction

Every pool is scoped to its own set with `CardFilter.Any.FromSet(id)`. A catalogue holds every set a game has shipped, so an unscoped filter would let a Tidebreak card fall out of an Emberfall pack — invisible while one set is loaded, and wrong the moment a second arrives.

---

## Fortuitous.Example.RealWorld

The M5 validation milestone: a **real product, modelled end to end and checked against its publisher's own published odds**.

```
dotnet run --project examples/Fortuitous.Example.RealWorld            # 200,000 packs
dotnet run --project examples/Fortuitous.Example.RealWorld -- 50000 7 # count, seed
```

**What it models.** The *Bloomburrow* Play Booster (Magic: The Gathering, August 2024). Card data comes from [Scryfall](https://scryfall.com) — 261 playable printings and 20 seasonal full-art basics, matching the published 261-card main set exactly. The pack structure and odds come from Wizards' ["Collecting Bloomburrow"](https://magic.wizards.com/en/news/feature/collecting-bloomburrow).

**What it reports.** Three verdicts, never two:

- `ok` / `OFF` — measured against a figure somebody published.
- `info` — no published figure exists to compare against. Deliberately *not* allowed to look like passing.

Rows are grouped by how firm their source is, because they are not equally firm: the seasonal land distribution is official and precise, the 1-in-7 mythic rate is widely reported but not official, and the wildcard slot rarity split is **not published anywhere** — so the simulation reports what it predicts under a stated assumption, and infers what the real number must be for the published average to hold.

**What it found.** Every published figure reproduces within tolerance. One structural property does not: a real booster cannot deal the same common twice, and Fortuitous — where slots are independent by design — produces one in **23.2% of packs**. That fired a trigger written down in ARCHITECTURE §4.1 long before the evidence existed, and the escape hatch is being adopted.

Full write-up, including two places the filter API could not express a real product and one divergence that turned out to be the validator's own fault: **[docs/M5-FINDINGS.md](../docs/M5-FINDINGS.md)**.

### Regenerating the content

`bloomburrow.json` is checked in — an example that needs the network to start is an example that stops working the day the API changes. To rebuild it from Scryfall:

```
cd examples/Fortuitous.Example.RealWorld && python import-scryfall.py
```

The importer makes two decisions worth knowing about, both explained in its header and in the findings: basic lands are **relabelled** from Scryfall's `common` to `land` (the printed rarity and the rarity a pack slot needs are not the same thing), and every pool is written as an **explicit entry list** rather than a filter, because a generated foil inherits its base card's rarity and `CardFilter` has no variant axis to exclude it.
