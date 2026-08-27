# Examples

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
| `help` | Show the command list |
| `exit` | Quit |

### What it demonstrates

**Determinism.** Run `open emberfall 12345` twice and you get the identical pack. Every opening prints the seed it used, so any result can be reproduced exactly. This is the library's central promise, and the reason it ships its own PRNG rather than using `System.Random`.

**Provenance.** Each card reports the slot that produced it, the pool it was drawn from, and whether the slot's upgrade fired. The rare slot upgrades to mythic 1 in 8 — when it does, the output shows the slot keeping its own name while the *pool* becomes the mythic one.

**Rarity as a label.** Cards carry a rarity; the pull odds live in the pack's slots. The catalogue declares the ladder `common < uncommon < rare < mythic`. Emberfall also has a `promo` card, deliberately left off the ladder — it exists in the set and shows in your collection, but no pack slot names it, so it can never be pulled.

**Variants as separate printings.** `Ignis, the First Flame` exists twice: a regular printing and a foil one, each its own card definition, linked by a shared abstract card id. They have separate entries in your collection, and the mythic pool weights the regular printing 4 to the foil's 1.

**Consumer data in side tables.** The flavour text shown under rare and mythic pulls comes from a `Dictionary<CardId, string>` in the example, not from `CardDefinition`. The library carries no art, stats, or flavour text — that is the consumer's, by design.

**Aliases.** `Obsidian Colossus` was renamed from `obsidian-giant`. The old id still resolves through `Catalogue.TryGetCard`, which is what lets a collection saved before a rename keep working.

### What it is not

The collection is an in-memory singleton that lives only as long as the process — it is a sample, not a pattern to copy. Fortuitous owns no storage and generates no ambient state; a real product would back the collection with a database.

The collection abstraction the library will define (ROADMAP M2) does not exist yet, so this example implements ownership entirely on its own.

### A note on pool construction

The example builds its pools directly from `CardPool` and `PoolEntry` rather than using `PackDefinitionBuilder.PoolByRarity`, because that helper matches on rarity across the **whole catalogue** — with two sets loaded, an Emberfall pack would draw Tidebreak cards. Set-scoped pool filters are tracked in ROADMAP M2.
