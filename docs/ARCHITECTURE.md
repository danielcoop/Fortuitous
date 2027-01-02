# Architecture

This page describes how Fortuitous is designed now, and the reason for each decision. Earlier versions are in git history, and the [roadmap](ROADMAP.md) has what is left to do.

These decisions apply to all of version 1. To change one, change it here in the same commit as the code, and give the reason.

## 1. Purpose and scope

Fortuitous is a .NET library for building **collectible card experiences**: authoring cards and sets, defining packs, opening them, and answering questions about what a player owns.

**Primary audience:** indie and game developers building *digital* collectibles. When a decision suits some users and not others, it favours them.

**In scope for core:** content authoring, pack definitions, pack opening, rarity and distribution, deterministic randomness, and collection queries.

**Not in core:**

| Excluded | Why | Where it can live |
|---|---|---|
| Gameplay (decks, zones, turns, rules) | It would make the library many times larger, and cards would need behaviour as well as data | A future `Fortuitous.Play`, possible because a card stays plain data |
| Trading | It needs to own changes and transactions | `Fortuitous.Trading` and `Fortuitous.Storage` |
| Marketplaces | They also need saved offers, locked cards and currency | Your game, until somebody asks |
| Numbering copies (`#47 of 500`) | It needs a saved counter that many players use at once | `Fortuitous.Minting` and `Fortuitous.Storage` |
| Which individual copies a player owns (§2.4) | Every collection query would have to handle two shapes at once | `Fortuitous.Minting` and `Fortuitous.Storage` keep them beside the counts |
| Persistence | Core only defines the question it asks about a collection | `Fortuitous.Storage` |
| Pack prices and currency | A fact about a game's economy, not about the pack | `Fortuitous.Economy` |
| Reveal order and presentation | Core cannot know what kind of app it is in | Your UI, using what the result reports (§4.3) |

Core covers *collecting*: cards, packs, odds and what a player owns. Anything specific to one game is left out.

## 2. Domain model

[Glossary](GLOSSARY.md) defines the words used here, in error messages and in the API.

### 2.0 The catalogue

**Every rule that involves more than one card is checked when a catalogue is built, and nowhere else.** Pools, packs, openings and the JSON loader can then trust the content without checking it again. The loader hands its content to the same builder that code-first content uses.

`Catalogue` is the **aggregate root**. Its constructor checks these rules and throws `CatalogueValidationException` if one is broken:

1. **Set ids are unique.**
2. **A printing belongs to the set it was authored into.**
3. **Card ids are unique across the catalogue**, not just within a set (§3.1).
4. **A previous id is never the live id of another card.** This catches an id reused for a different card, which would otherwise change what saved collections hold without a warning (§3.4).
5. **A previous id is claimed by at most one card.**

Rules about a single value belong to that value's type: a blank id, an uninitialised rarity, or a rarity listed twice on the ladder is refused when the value is constructed. Suspicious but legal content is reported as a `CatalogueDiagnostic`: `CaseOnlyIdCollision`, `CaseOnlyAbstractCardCollision`, `RarityNotOnLadder`.

**Adding a cross-card rule means adding it here and in `Catalogue`'s constructor.** A check placed in a builder, the loader or a pool would be skipped by content built another way.

### 2.1 Cards

A `CardDefinition` is a **specific printing in a specific set**, not an abstract card. The same card can be common in one set and uncommon in another, so rarity and art belong to the printing. Scryfall, MTGJSON and the Pokémon TCG API model it the same way.

- A printing belongs to exactly **one** set.
- It can carry **any tags**, for cycles, subsets, promos and chase groupings.
- Pools draw from printings, never from abstract cards.

### 2.2 Variants

Foil, reverse holo, alternate art and parallels are each **their own `CardDefinition`**, with their own id, rarity and place in a pack.

**Why there is no card × variant grid:** most combinations do not exist. Alternate art often comes only in foil, and many cards have no reverse holo. A grid would need a table of the combinations that do exist, which is the same as separate definitions with an extra step.

Each definition carries a **variant descriptor**, so "any finish?" can still be answered. A generator expands variants when content is authored, right after their base card. A generated variant inherits name, rarity, tags and abstract card. It never inherits `previousIds`, which would make several printings claim one retired id, or `printRun`, because a foil limited to 50 beside a base limited to 500 is ordinary.

### 2.3 Abstract cards

`CardDefinition` carries an **optional `AbstractCardId`**. Every reprint and variant of "the same card" points directly at one id.

**Its stability is not guaranteed.** Core carries it and never reads it: nothing looks it up, filters on it or stores a collection under it. Reusing one merges two groups in a consumer's own UI, which is visible and fixable, so it does not get the alias protection `CardId` has (§3.4). A consumer who saves one must migrate it themselves.

Two abstract ids that differ only by case are reported as a diagnostic, because that is nearly always a mistake. One id shared by many printings is not reported, and neither is one that equals a card id. Both are normal.

### 2.4 Collections and print runs

**A collection is a count per printing.** It does not say which copies a player holds. The collection interface is the one part a consumer must implement over their own storage, so making it handle counts *and* individual copies would cost everyone, for something the engine never asks. Adding copies later would not break it.

**A printing can declare how many copies exist.** `CardDefinition.PrintRun` is null for an ordinary card, `PrintRun.Unlimited` when copies are told apart, or `PrintRun.Limited(500)`. A run of 1 is legal. It is in core because it is a published fact about the printing, like rarity, and because duplicate protection reads it (§4.2).

**Core never assigns a number.** That takes shared, finite state, so it happens after the opening, outside core (§8).

### 2.5 Rarity

A card's rarity is a **label**, and the odds of pulling it are in the **pack's slots**. A Magic rare is hard to pull because the pack has one rare slot and ten common ones.

- The same card can be common in a starter pack and rare in a premium pack.
- Rebalancing a pack **never touches card data**.
- Tiers are **defined by the user**, never a fixed enum.

#### The rarity ladder

- **The catalogue declares an ordered rarity ladder**, so adding a tier is one edit.
- **Tiers not on the ladder are unranked.** They are legitimate and have no order. Real products need this: Magic's "special" and "bonus" rarities sit outside common to mythic. Each is reported once as a `RarityNotOnLadder` diagnostic, in case it is a misspelling.
- **"Rare or better" matches only ranked tiers.** A slot that wants promos must name them.

Because of the last rule, a promo can never reach a slot that did not ask for it. The downside is that a slot meant to hold "anything good" leaves these tiers out.

### 2.6 Consumer data

Core carries **no** consumer data. Art, stats, flavour text and game-specific fields live in the consumer's own tables, keyed by `CardId`.

String property bags were rejected because they are untyped. `CardDefinition<TData>` was rejected because the type parameter would spread through pools, slots, packs, results and collections.

## 3. Identity

### 3.1 Card ids

`CardId` is an **opaque value type over a string**, compared **ordinally**, and **unique across the catalogue**.

Core fixes how ids are represented and compared, not their format. `charizard` and a UUID are both valid and can be mixed. Concerns such as index performance belong to storage, which core does not own.

> **Ordinal comparison is mandatory.** .NET's default comparison depends on the machine's culture. Ordering a pool with it would give different results in different locales and break §5.

#### Typed names

Every public authoring, filtering, pity, collection and assertion member takes the value type: `CardId`, `SetId`, `Rarity`, `VariantDescriptor`, `AbstractCardId`, `Tag` or `PityCounterKey`. None has a string overload. Strings enter in two places: a value type's constructor, and a JSON document.

- **No string overloads beside the typed ones.** Autocomplete would offer the string and examples would copy it, so many people would never use the typed form.
- **No implicit conversion from string.** It would let every raw string back in. `NoRawStringAuditTests` fails on one, and on any new string parameter that is not on its short list of labels.
- **No enums.** `ToString()` gives `Mythic` where content says `mythic`, IL2CPP can strip the names, and renaming a member silently changes saved text.
- **Some things stay text:** pool, slot and pack names, which only appear in results and diagnostics; display names; and the content id (§5.4).

The cost is a longer first example. `Fortuitous.Generators` removes it for content authored in JSON (§8).

### 3.2 Choosing ids

Safe renames and global uniqueness depend on how a consumer assigns ids. Core can check and warn, but it cannot prevent every mistake.

Consumers who save collections should prefer opaque, time-ordered ids (UUIDv7 or ULID). Random v4 GUIDs fragment clustered database indexes.

### 3.3 Keeping ids stable

An id in a saved collection must keep its meaning. It can go wrong in four ways:

| Failure | How it shows |
|---|---|
| A renamed id | Lookups fail |
| A tool that gives every card a new id | Every lookup fails |
| **An id reused for a different card** | **No error: collections hold the wrong card** |
| A card that slowly becomes a different one | It cannot be detected |

### 3.4 Aliases

`CardDefinition` carries **`previousIds`**, the ids it used to have, so that a rename is recorded.

**An ordinary lookup resolves a retired id**, so saved collections survive renames with no work from the consumer. `Catalogue.Resolve` also says whether an id was redirected, for migration tools.

- **No chains.** A definition lists *all* its previous ids, so resolving is one lookup.
- **Aliases never appear in pools**, so they cannot affect determinism.
- **Aliases are checked across the catalogue**, against live ids and each other. This is what catches an id reused for a different card.

Opening a pack never resolves ids, because pools hold direct references.

## 4. Packs and openings

### 4.1 Pack structure

A pack is an ordered list of **slots**. Each draws from a filtered pool using integer weights, and may have an **upgrade**, such as "the rare slot becomes a mythic 1 in 8".

**Slots are independent, and there are no rules across slots.** A rule such as "never two mythics" would make generation able to fail and retry, and rejecting and redrawing skews the weights an author wrote.

So by default **a pack can contain the same card twice**. Three common slots sharing a pool can all produce the same common. Duplicate protection does not change this: it looks at what the player *already owned*, not at the pack in progress.

#### Drawing without replacement

A pool can opt in to never dealing the same printing twice in one pack: `CardPoolBuilder.WithoutReplacement()`, or `"withoutReplacement": true` in JSON. Physical products need it. A *Bloomburrow* booster cannot contain the same common twice, while independent slots produced one in 23.2% of packs ([Validation against a real product](REAL-PRODUCT-VALIDATION.md)).

- **It reshapes the pool before the single roll.** Cards already dealt are removed, and the remaining odds are the authored ones over what is left. It takes no extra draws.
- **It is opt-in** because it changes the result of every seed that draws from the pool.
- **Running out is a build-time error.** A pack with more slots reaching a pool than the pool has entries is refused when it is built, because content alone decides that.

#### Upgrade chains

An upgrade may carry an upgrade of its own:

```
rare  --1 in 8-->  mythic  --1 in 25-->  secret
       pity: 30              pity: 200
```

- **Upgrades are nested.** Each tier's odds are relative to the tier below, as published odds sheets are written. In a list, "1 in 25" could mean of all packs or of mythics.
- **One upgrade roll is taken for each tier reached**, and a tier is reached when the one below it fires. A chained slot therefore uses a varying number of rolls, which is still deterministic. A slot with one upgrade always uses exactly one.
- **Pity is per tier, and counts attempts at that tier.** "Guaranteed at 30" on a second tier means 30 mythics, not 30 packs. A tier reached through pity still gets its own upgrade roll.
- **Two tiers of one chain may not share a counter key.** The lower tier would reset the counter and the upper one would write it again, so it would record neither. This is a build-time error. Two *slots* may share a key on purpose.
- **The chain only chooses the pool.** Reshaping then happens in a fixed order: remove what the pack already dealt, apply duplicate protection, then roll once.

### 4.2 Opening a pack

```
open(packDefinition, context, rng) → OpeningResult
```

Opening is a pure function. The collection, the pity counters and the duplicate-protection policy arrive in an **explicit `OpeningContext`**. Updated counters leave on the result (`UpdatedPityCounters`), and the engine keeps nothing between openings. That is what makes openings repeatable and safe to run in parallel. A caller who does not save the counters never reaches the guarantee, which looks like bad luck.

**Pity thresholds count attempts, not packs.** An attempt is one slot resolving an upgrade that carries the rule. A pack with two slots sharing a key advances it twice. Counting packs would make a guarantee depend on the pack's shape.

**A pack declares its counter keys** (`PackDefinition.PityCounterKeys`, covering every tier), so a consumer can check them against storage. A key that does not match reads as zero misses for ever, and core cannot tell that from a new player. Deriving keys from pack and slot names was rejected, because renaming a slot would then lose saved progress.

**Duplicate protection applies to every slot**, because it describes the player, not the pack. Turning it off for one slot is not supported. It could be added as an optional argument without breaking anyone, if a consumer's product needs it.

- `ExcludeOwned` removes owned printings from the pool, and `PreferNew` makes unowned ones more likely. Both reshape the pool before the roll and never redraw.
- When everything in a pool is owned, the pool is drawn as authored and the card reports `Exhausted`. This happens at run time because it depends on the player.
- **A limited printing is not a duplicate of itself.** Owning `#47 of 500` does not make `#48` a repeat, so it stays in the pool and counts as new. An unlimited one has no such exception.
- **That holds only while the pool offers something new.** Otherwise a player who had finished the ordinary cards would pull the limited card from every pack.

### 4.3 The result

`OpeningResult` returns the cards **and how each was obtained**: slot, pool, how far up the upgrade chain it went, whether that tier came from a roll or from pity, and what duplicate protection did.

`UpgradeTier` is 0 for no upgrade, 1 for the slot's own, and 2 for the one nested in that. `UpgradeSource` describes the tier that produced the card. How the lower tiers fired is not reported, and could be added later.

A game can use this for reveals, analytics and a "why did I get this?" screen. Cards are in **slot order**, and core defines no reveal order.

What you need to run the opening again is in the replay record (§5.4).

### 4.4 Odds

The model stores **integer weights**. Authors may write `1 in N`, which is converted exactly when the pool is built and can be read back for display. A pool uses weights or odds, never both.

## 5. Randomness and determinism

### 5.1 Contract

> **Same seed + same content + same algorithm version + same context → same result**, across processes, platforms, and machines.

The context counts because duplicate protection reshapes a pool before the roll. The same seed under a different collection is a different opening. [The determinism guarantee](DETERMINISM.md) is the version for consumers.

### 5.2 The generator

Core ships a small, specified generator behind a **pluggable interface**, `IRandomSource`. It is xoshiro256\*\* seeded through SplitMix64, and its id is `xoshiro256**/1`. Changing its output, or how `NextBounded` rejects values, means a new id and a major version ([Versioning policy](VERSIONING.md)).

> **`System.Random` is not safe for this.** Microsoft does not guarantee that a seeded `Random` gives the same sequence across .NET versions, so a saved seed could stop reproducing its opening.

`IRandomSource` asks only for a bounded draw. The raw `Next()` is on the `RandomSource` base class, because a scripted test double has no raw sequence to give.

**Make a generator for each opening, and share a `SeedSource`.** `Xoshiro256StarStar` has no locking, on purpose. With a lock, sharing one would look safe, but openings running together would mix their draws and none would match its seed. `SeedSource` is thread-safe, and takes seeds from the operating system's cryptographic generator so that one cannot be predicted from another.

### 5.3 Implementation rules

Breaking any of these breaks the contract in §5.1 without a warning, and every test still passes on the machine that wrote the code:

1. **Integer arithmetic only in the selection path.** Floating point can differ between platforms, so a comparison near a boundary would resolve differently on ARM and x64.
2. **No unordered iteration in selection.** `HashSet` and `Dictionary` order must never reach a pool.
3. **Ordinal string comparison only** (§3.1).
4. **Draw order is part of the contract.** Per slot: one upgrade roll for each tier reached, then the selection roll. Pity, duplicate protection and drawing without replacement take no draws.

[CONTRIBUTING.md](../CONTRIBUTING.md) has the full rules, and `SelectionPathAuditTests` enforces the first three on every build.

### 5.4 The replay record

Every result reports what the opening used:

- the **algorithm id**, so that a replay can refuse to run on a different generator;
- the **ownership it read**, per pool. This is bounded by the pack, so nobody has to save a player's whole collection for each opening;
- the **pity counters as it read them**. `UpdatedPityCounters` is what they became, which cannot reproduce a guarantee that fired;
- the **content id**, if the caller supplied one with `OpeningContext.WithContentId`.

**The content id is an opaque string that selection never reads.** Core does not own content and cannot name a version of it. Without the id, a content patch would make every saved seed replay differently with no warning.

**The seed is the caller's to save.** The engine receives an `IRandomSource` and never sees a seed. Test doubles report ids of their own, so a scripted result is visibly not replayable.

**There is no single saved "replay envelope".** It would need core to decide how a consumer identifies packs and players, which is persistence policy (§11).

## 6. Collections

Core defines **only the question the engine asks**: given the printings in a pool, which does the player own, and how many? The consumer implements `ICardCollection` over their own storage, or uses `Fortuitous.Storage`.

**It is asked once per pool, not once per card.** Asking per card would send the consumer's database a query for every candidate, inside the selection loop.

Questions a UI asks, such as "how much of this set do I have?", are not on the interface, because the engine never asks them and the consumer can answer them directly.

> **An implementation must be a pure read, and core cannot enforce it.** If a collection changes during an opening, the opening cannot be replayed, and nothing reports it. Hand the engine an immutable snapshot to be certain.

## 7. Validation and content stability

### 7.1 Checks when content loads

**Errors:** broken rules from §2.0, and malformed ids.
**Warnings:** card ids or abstract card ids that differ only by case, and a rarity that is not on the ladder.

#### Unknown names in a pool

`new Rarity("raer")` is a valid rarity, so types cannot catch a misspelling. Building a pool therefore refuses a set the catalogue does not hold, a rarity neither on the ladder nor on any card, a variant or tag no card carries, and a comparison with an unranked bound. This applies even when the filter's other names match, because the pool would otherwise be built with a tier missing.

`CardFilter.SelectFrom` does not refuse. It is a search, and "no foils" is a valid answer.

#### Filters

`CardFilter` has four axes: set, rarity, variant and tag. Each call adds an *alternative* within its axis, and the axes are ANDed. A `Func<CardDefinition, bool>` was rejected because it could not be written in JSON. A card carrying *both* of two tags cannot be asked for, because that would be the only exception to these rules.

#### Exceptions

- **The document is wrong:** an unknown schema version, a missing field, a slot naming a pool that does not exist. `JsonContentException`, with the path that failed.
- **The content is wrong:** a duplicate id, an alias collision. `CatalogueValidationException`, raised by the *same code* as for content written in C#.

Each rule is therefore in one place. If the loader repeated the checks, the two copies could end up different.

#### The JSON schema

- **Unknown properties are rejected**, because `"rarties"` would otherwise load with every rarity missing.
- **The schema is at version 3.** Version 2 added nested upgrades and version 3 added `printRun`. Older versions are still read, and a document may not use a field newer than the version it declares.
- **Writing turns every pool into explicit entries**, because a built pool no longer knows whether a filter or odds produced it. The written document opens the same packs.

### 7.2 Content manifest

An id that changed without being declared shows only when two versions of the content are compared. `ContentManifest` is the older version: a checked-in list of every released id, compared with the new content in the consumer's own test ([Checking card ids](MANIFEST.md)). It is optional, and nothing else reads it.

- **An id is compared by set, name and variant.** Name alone collides across reprints. The whole definition would raise so many alarms that people stop reading them, and rarity or tags do not change which card a player owns.
- **The three are not a unique key.** A set can hold several printings that share them, so a match is only ever a suggestion.
- **One difference is a warning and two are an error.** A corrected spelling changes one. An id that now means another card usually changes more, or the old card is found under a new id.
- **A previous id is taken at its word**, because somebody wrote it on purpose.
- **Removed ids are kept as retired.** Aliases (§3.4) catch reuse only while a card still lists the old id.
- **It is not a content hash.** It leaves out everything that affects an opening but not ownership, so it cannot serve as the content id of a replay (§5.4).

## 8. Packaging

| Package | Target | Contents |
|---|---|---|
| `Fortuitous` | `netstandard2.1` | Domain model, builders, pack engine, generator, collection interface |
| `Fortuitous.Json` | `netstandard2.1` | Content schema and price lists: loading, validation and writing. Depends on `Fortuitous.Economy` |
| `Fortuitous.Economy` | `netstandard2.1` | Pack prices in the game's own currencies, and free packs on a timer ([Prices and free packs](ECONOMY.md)) |
| `Fortuitous.Minting` | `netstandard2.1` | Numbers copies, `#47 of 500`, with no database ([Numbering copies](MINTING.md)) |
| `Fortuitous.Scenarios` | `netstandard2.1` | Scripted randomness, forced outcomes, and assertions over provenance |
| `Fortuitous.Storage` | `net10.0` | Saves players, currency, free packs and numbered copies with EF Core, and carries out trades ([Saving players](STORAGE.md)) |
| `Fortuitous.Trading` | `netstandard2.1` | Describes a trade between two players and checks it, with no database ([Trading](TRADING.md)) |
| `Fortuitous.Generators` | `netstandard2.0` analyzer | Typed constants from a content document ([Typed constants](CONSTANTS.md)). Never deployed |

Possible later packages are in the roadmap: verifiable openings and `Fortuitous.Play`.

**Anything a game must run targets `netstandard2.1`.** A game has to load its content, so `Fortuitous.Json` does. A game does not run EF Core, so `Fortuitous.Storage` can need .NET 10, the oldest version its EF Core supports.

**Core does not depend on a serializer.** Its types have no serialization attributes, and `Fortuitous.Json` owns the schema. The schema's C# classes are internal, because what we promise to keep is the JSON format.

**Core is one assembly.** Splitting it would make internal members public for good, starting with `CardPool`'s constructor, and give Unity more DLLs to place. Namespaces and `StructureAuditTests` show and enforce the same boundaries (§8.1). `Fortuitous.Json` is not split into reading and writing either, because nobody has measured a saving.

**Engine outputs cannot be made by hand.** `OpeningResult`, `OpenedCard`, `CardPool` and `PoolEntry` have internal constructors, because a hand-built one would describe an opening that never happened. The public API of every package is pinned to a checked-in listing.

### `Fortuitous.Generators`

It references none of the other packages. It repeats one rule from the loader, the id of a generated variant, and a test holds the two together. When two ids would get the same constant name, neither gets one: choosing a winner would mean that adding a card could point an existing constant at a different one.

### `Fortuitous.Storage`

- **The engine gets a snapshot, never a live query**, because §6 needs a pure read.
- **A save carries the version it was loaded at.** Otherwise two openings that read the same pity counter would both grant the guarantee.
- **It works inside the consumer's own `DbContext`**, so charging for a pack and granting it succeed or fail together.
- **Its tables are internal**, so their shape is not public API.

### `Fortuitous.Minting`

- **Numbering happens after an opening, never inside one.** Taking a number changes shared state, so an opening that did it could not be replayed.
- **A pack that contains a sold-out card is refused whole.** Granting a copy without a number would make the print run untrue. Leaving sold-out cards out of the draw would mean changing core, and two players could still race for the last copy.
- **The caller's opening id makes a retry safe.** The replay record cannot, because it holds no seed and two openings can have identical ones.
- **A print run cannot change once copies exist.** `PrintRun.Unlimited` copies are numbered too.
- **There are two implementations and no shared interface.** `CopyLedger` is an immutable value for a save file. `CopyStore`, in Storage, applies the same rules in a database transaction. They do not work alike, and an interface would be a permanent commitment nobody has asked for.
- **Shuffled numbers in a database are a permutation of the counter.** The counter goes up by one as usual, and a secret key for each card turns "the nth issued" into a number. Picking from the numbers left would need a read that two players could make at once. The permutation can never change, because a run part-way through would repeat numbers; `NumberShuffleTests` pins it. `CopyLedger` holds every copy in memory, so it picks at random from a source the caller passes.

### `Fortuitous.Economy`

- **It handles no real money.** Payments, refunds and receipts carry legal and security duties that belong to the game.
- **Time is passed in and the clock is never read**, for the same reason randomness is. A server must pass its own time.
- **Currency is taken only when the call names it**, so a "free pack" button can never charge.
- **The purse is saved under the player's version**, because an opening changes both.
- **One opening id is charged once.** Saving and numbering share it.
- **Bundles never use free packs.** Mixing them would need a rule for half a bundle.
- **`ShortenWait` and `SkipWait` charge nothing.** What a shorter wait costs is the game's decision.
- **Prices in JSON are a separate document** with its own version, because they change more often than cards.
- **History is off unless asked for**, because it only grows.

### `Fortuitous.Trading`

- **A trade is a value, and completing it is a separate step.** A game client can show and check one without a database. Only Storage moves anything, because two save files cannot agree on who owns a card.
- **Both players are saved in one `SaveChanges`, each under their own version.** Everything that takes a card away from a player moves their version on, so an unchanged version proves that the cards and numbered copies read a moment earlier are still theirs.
- **Offers are the game's, and lock nothing.** Who may accept, and for how long, differs in every game. Ownership is checked when the trade is completed, so a stale offer is refused and never wrong.
- **A numbered copy must be named.** Moving "one of them" would leave a player with more numbers than cards, or move a number nobody agreed to give.
- **The caller's trade id makes a retry safe**, as an opening id does.
- **Currency is not in a trade yet.** It can be added without breaking anything.

### 8.1 Namespaces

Core has **one namespace per component**, and each is the folder its source sits in:

| Namespace | Holds |
|---|---|
| `Fortuitous.Cards` | Ids (`CardId`, `SetId`, `AbstractCardId`), `Rarity`, `VariantDescriptor`, `Tag`, `PrintRun`, `CardDefinition`, `Catalogue` and its builders, `RarityLadder`, diagnostics |
| `Fortuitous.Packs` | `PackDefinition`, `PackSlot`, `SlotUpgrade`, `CardPool`, `CardFilter`, `Odds`, `PityRule`, `PityCounterKey` |
| `Fortuitous.Opening` | `PackOpener`, `OpeningContext`, `OpeningResult`, `OpenedCard`, `OpeningReplayRecord`, pity counters and duplicate protection |
| `Fortuitous.Collections` | `ICardCollection`, `OwnedCards`, `CardCollections` |
| `Fortuitous.Randomness` | `IRandomSource`, `RandomSource`, `Xoshiro256StarStar`, `SeedSource` |

Every other package has a single namespace, named after the package.

Components depend on each other in **one direction**:

```
Cards  ←  Packs  ←  Opening  →  Collections → Cards
                       ↓
                   Randomness
```

`StructureAuditTests` enforces this on every build, together with "namespace = folder". A doc link may point anywhere, but is written fully qualified so that a file's `using` lines show only what its *code* depends on.

**Why per component:** a type's namespace says which part of the engine it belongs to, and a new type has to answer that before it can be written. The cost is a few more `using` lines.

**Why these names:** `Identity` suggests user accounts and `Content` already means a JSON document here, so both are `Cards`. `Randomness` avoids hiding `System.Random`.

## 9. Platform constraints

**Core targets `netstandard2.1` only.** Unity runs a .NET Standard 2.1 API profile and Godot 4.2+ targets .NET 8, so neither could use a `net10.0` library.

**Unity is tested, and Godot is not.** An IL2CPP build with stripping High opened every pack identically to the golden files on 2026-12-14 (Unity 6000.7.0f1, Windows x64). The same target should work in Godot, but nobody has run it. [Unity and Godot](PLATFORMS.md) has the details.

Because of this target:

- The library cannot use `Guid.CreateVersion7()`, `Random.Shared`, generic math or recent performance APIs.
- It needs an `IsExternalInit` polyfill, for `init` accessors and `record` types.
- **`LangVersion` must be 9 or higher.** `netstandard2.1` defaults to C# 8, under which the `System.Text.Json` generator fails with `SYSLIB1221`.

**Serialization must be source-generated**, because IL2CPP and AOT strip what reflection needs. Settings go on `[JsonSourceGenerationOptions]` and calls name a generated `JsonTypeInfo`. Building a `JsonSerializerOptions` by hand can lose the generated resolver, and `System.Text.Json` then falls back to reflection without saying so. `PlatformConsumptionTests` checks the resolver in use *after* real work, because the fallback happens on first use.

### Requirements by integration

| Integration | Requirement |
|---|---|
| Unity and Godot | Safe for AOT and IL2CPP, no reliance on reflection |
| ASP.NET Core | Catalogues safe to share between threads, and a seed source that can be a singleton |
| Real-world importers | A content schema that survives messy data (Scryfall, Pokémon TCG API) |
| Simulation | High throughput |

## 10. Performance

**Optimise only what has been measured.** [Benchmarks](BENCHMARKS.md) has the numbers.

- **There is no low-allocation opening path.** An unprotected eleven-slot opening takes about 690 ns and 1.6 KB, so recording where each card came from costs almost nothing. If one were ever added, it would have to give identical results.
- **A reshaped pool is built once per opening and shared by every slot that draws from it.** This cannot change a result, because the reshape depends only on the pool, the policy and the ownership read. `ReshapedPoolCacheTests` compares it with the uncached path.
- **Pools without replacement are never cached.** They change after every draw, so a cached one would deal the same card twice. Rebuilding them for each slot makes a booster with seven such slots about 15 times slower, or 65 times with duplicate protection.
- **Duplicate protection still costs about 25 times an unprotected opening**, from building each reshaped pool once. Making that cheaper needs its own measurement first (ROADMAP M16).

## 11. Design principles

1. **Add an extension point only when something needs it.** One is easy to add later and hard to remove once public.
2. **Core does not save anything, or decide how it is saved.** A package outside core can.
3. **State is always passed in**, even when hiding it would be more convenient.
4. **Determinism is a promise to users**, and changing it needs a major version.
5. **Core covers collecting and leaves gameplay out.**

## 12. Open questions

None. An open question is listed here with what would settle it.

## 13. Decision index

The decisions in force, newest first, with the date each was made. Replace a row when a decision changes.

| Date | Decision | Section |
|---|---|---|
| 2027-01-02 | `Fortuitous.Trading`: a swap between two players, with no saved offers, locks or currency | §8 |
| 2027-01-02 | The content manifest compares set, name and variant, and is optional | §7.2 |
| 2027-01-02 | Coverage is gated for core, Economy, Json, Minting, Storage and Trading | [Code coverage](COVERAGE.md) |
| 2026-12-30 | `Fortuitous.Economy`: prices in the game's currencies and free packs, never real money | §8 |
| 2026-12-30 | Copies can be numbered in order or shuffled; in order is the default | §8 |
| 2026-12-30 | Numbering rules live in `Fortuitous.Minting`; the EF Core version lives in `Fortuitous.Storage` | §8 |
| 2026-12-30 | Copies are numbered after the opening, and a sold-out card refuses the whole pack | §8 |
| 2026-12-30 | A printing can declare its print run; generated variants do not inherit it | §2.2, §2.4 |
| 2026-12-30 | A limited printing is never a duplicate while its pool holds something new | §4.2 |
| 2026-12-30 | `Fortuitous.Storage` on EF Core and `net10.0` | §8 |
| 2026-12-25 | The authoring surface is typed only | §3.1 |
| 2026-12-25 | A pool may not name what the catalogue does not hold | §7.1 |
| 2026-12-25 | `Fortuitous.Generators`: typed constants from a content document | §8 |
| 2026-12-14 | One namespace per component | §8.1 |
| 2026-12-14 | `Catalogue` is the aggregate root | §2.0 |
| 2026-12-14 | The replay record carries a caller-supplied content id | §5.4 |
| 2026-12-14 | Generators are per opening; `SeedSource` is what is shared | §5.2 |
| 2026-12-14 | Unity is tested, and Godot is not | §9 |
| 2026-08-31 | Upgrades chain, with one roll per tier reached and pity per tier | §4.1 |
| 2026-08-31 | Reshaped pools are cached within one opening, except those without replacement | §10 |
| 2026-08-31 | `AbstractCardId` has no stability guarantee | §2.3 |
| 2026-08-31 | A rarity off the ladder is a diagnostic, not an error | §2.5 |
| 2026-08-31 | A new `AlgorithmId` is a major version | §5.2 |
| 2026-08-30 | Drawing without replacement is an opt-in pool property | §4.1 |
| 2026-08-30 | Duplicate protection applies to every slot | §4.2 |
| 2026-08-30 | Filters are declarative, with set, rarity, variant and tag axes | §7.1 |
| 2026-08-30 | Engine outputs and schema classes are internal, and the public API is pinned | §8 |
| 2026-08-30 | Source-generated serialization is enforced by a test | §9 |
| 2026-08-30 | No low-allocation opening path | §10 |
| 2026-08-29 | A collection is a count per printing | §2.4 |
| 2026-08-29 | The context is part of the determinism contract | §5.1 |
| 2026-08-29 | Pity counts attempts, and packs declare their counter keys | §4.2 |
| 2026-08-29 | Results carry a replay record, with no sealed envelope | §5.4 |
| 2026-08-29 | Document errors and content errors are different exceptions | §7.1 |
| 2026-08-29 | Unknown JSON properties are rejected, and writing normalises pools | §7.1 |
| 2026-08-29 | `Fortuitous.Json` targets `netstandard2.1` | §8 |
