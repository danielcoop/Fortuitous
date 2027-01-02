# Glossary

The words Fortuitous uses in its API, docs and error messages, what each one means here, and the type
that carries it. They are grouped by component (ARCHITECTURE §8.1), in the order you meet them.

When a new concept needs a name, add it here first. If a word here starts to mean two things, treat that
as a problem with the design.

## Cards: `Fortuitous.Cards`

| Term | Meaning | Type |
|---|---|---|
| **Catalogue** | All the content one game knows about: its sets, their printings and the rarity ladder. It is the **aggregate root**: every rule that involves more than one card is checked when a catalogue is built, and nowhere else (ARCHITECTURE §2.0) | `Catalogue` |
| **Set** | A named release. Every printing belongs to exactly one | `SetId` |
| **Printing** (or **card**) | One collectible thing: a card as printed in one set, in one finish. "Card" always means a printing, never the abstract game card | `CardDefinition`, `CardId` |
| **Variant** | A different finish or treatment of a printing, such as foil or alternate art. A variant is a **separate printing** with its own id, not a flag on another one | `VariantDescriptor` |
| **Generated variant** | A variant printing that a JSON document declares on its base card and the loader expands into a separate printing, placed right after the base. It copies the base's name, rarity, tags and abstract card, but **never** its previous ids or print run | the JSON `variants` field |
| **Abstract card** | An optional key shared by several printings of "the same card", for the consumer to group by. Core carries it and never reads it | `AbstractCardId` |
| **Rarity** | A **label** on a printing, not a probability. Pull odds live in pack slots | `Rarity` |
| **Rarity ladder** | The catalogue's declared order of rarities, least rare first | `RarityLadder` |
| **Print run** | How many copies of a printing exist, if there is a limit. A printing with no print run is ordinary: one copy is as good as another (**fungible**) | `PrintRun` |
| **Tag** | Any label you put on a printing, such as a cycle, a season or a chase group. Core gives it no meaning; you filter on it | `Tag` |
| **Ranked / unranked** | A rarity on the ladder is ranked. One off it (a promo, a basic land) is unranked. You can select it only by name, and it never counts as "rare or better" | `RarityLadder.IsRanked` |
| **Previous id** (or **alias**) | An id a printing used to have. Lookup resolves it; reusing one for a different card is a build error | `Catalogue.Resolve`, `CardResolution` |
| **Validation error** | Content that is wrong. The catalogue refuses to build | `CatalogueValidationException` |
| **Diagnostic** | Content that is suspicious but legal, such as two ids differing only in case. The catalogue builds and reports it | `CatalogueDiagnostic` |

## Packs: `Fortuitous.Packs`

| Term | Meaning | Type |
|---|---|---|
| **Filter** | Which printings are allowed into a pool. Four axes (set, rarity, variant, tag): options within an axis are alternatives (OR), and the axes combine with AND | `CardFilter` |
| **Pool** | An ordered list of printings, each with an integer **weight**. What a slot draws from | `CardPool`, `PoolEntry` |
| **Weight** | A pool entry's relative likelihood. Always an integer | `PoolEntry.Weight` |
| **Odds** | An authoring shorthand: "1 in N" or a ratio. Converted exactly to integer weights and readable back out. A pool uses weights or odds, never both | `Odds` |
| **Rest** | In an odds-authored pool, the printings that share whatever probability the explicit odds leave over | `CardPoolBuilder.Rest` |
| **Without replacement** | A pool that never gives the same printing twice in one pack, like a physical booster | `CardPool.DrawsWithoutReplacement` |
| **Pack** | A list of slots. Opening a pack runs every slot once, in order | `PackDefinition` |
| **Slot** | One card position in a pack. It has a pool, and optionally an upgrade | `PackSlot` |
| **Upgrade** | A chance to replace the slot's pool with a better one | `SlotUpgrade` |
| **Tier** / **upgrade chain** | Upgrades nest: rare → mythic → secret. Each tier's odds are relative to the tier below, and a tier is only **reached** when the tier below fires | `SlotUpgrade.Upgrade` |
| **Pity rule** | Forces an upgrade after a run of misses, counted per **counter key** | `PityRule` |
| **Counter key** | Names a pity counter in the player's storage. It is saved data, so its text must never change | `PityCounterKey` |

## Collections: `Fortuitous.Collections`

| Term | Meaning | Type |
|---|---|---|
| **Collection** | What a player owns: a count per printing. It does not say which copies | `ICardCollection`, `OwnedCards` |

## Opening: `Fortuitous.Opening`

| Term | Meaning | Type |
|---|---|---|
| **Opening** | Running a pack once. A pure function of pack, context and random source | `PackOpener.Open`, `OpeningResult` |
| **Context** | Everything the caller supplies besides the pack and the randomness: the collection, pity counters, duplicate-protection policy and content id | `OpeningContext` |
| **Pity counter** | The number of consecutive misses for one counter key. It comes in on the context, and the updated value comes back on the result | `PityCounters` |
| **Duplicate protection** | A policy that reshapes a pool around what the player already owns: `ExcludeOwned` removes owned printings, `PreferNew` makes unowned ones N times as likely | `DuplicateProtection` |
| **Exhausted** | The player already owned every candidate, so a duplicate was unavoidable. The slot drew from the pool as authored, and the result says so | `DuplicateProtectionOutcome.Exhausted` |
| **Reshape** | Changing a pool's entries or weights before the selection roll. Reshaping never consumes a random draw | — |
| **Provenance** | Why a card came out: slot, pool, upgrade tier, and whether it came from a roll or from pity | `OpenedCard`, `UpgradeSource` |
| **Replay record** | What an opening read, so that it can be run again: the algorithm id, ownership per pool, pity counters as read, and content id | `OpeningReplayRecord` |
| **Owned entry** | One printing the opening read as owned, and how many copies. Part of the replay record | `OwnedEntry` |
| **Content id** | The caller's name for the content an opening ran against. Recorded on the result, never read by selection | `OpeningContext.WithContentId` |

## Randomness: `Fortuitous.Randomness`

| Term | Meaning | Type |
|---|---|---|
| **Random source** (or **generator**) | Supplies bounded draws. It changes with every draw, so make one per opening and **never share it** | `IRandomSource`, `Xoshiro256StarStar` |
| **Seed** | The number a generator starts from. The caller saves it; the engine never sees it | `ulong` |
| **Seed source** | What an app shares instead of a generator. It is thread-safe and gives each opening a fresh seed | `SeedSource` |
| **Algorithm id** | Names a generator and its version. Every result carries it, so a replay can refuse to run on a different generator | `IRandomSource.AlgorithmId` |
| **Draw** / **roll** | One bounded value taken from the generator. Per slot: one **upgrade roll** per tier reached, then one **selection roll** | `IRandomSource.NextBounded` |

## Across the library

| Term | Meaning |
|---|---|
| **Determinism contract** | Same seed + same content + same algorithm version + same context → same result, on every platform (ARCHITECTURE §5.1) |
| **Document** | A JSON content file. A **document error** (`JsonContentException`) means the file is wrong and names the path; a **validation error** means the content is wrong |
| **Generated constant** | A typed value made at compile time from a name in a document, such as `Content.Cards.Mewtwo` ([Typed constants](CONSTANTS.md)) |
| **Golden file** | A checked-in expected outcome. If one stops matching, determinism broke. Do not just regenerate it |
| **Side table** | Consumer data such as art, stats or flavour text, kept outside core and keyed by `CardId` |

## Economy: `Fortuitous.Economy`

| Term | Meaning | Type |
|---|---|---|
| **Currency** | Something the game invented to spend, such as coins. Never real money | `CurrencyId` |
| **Purse** | What one player has to spend: their currencies and their free packs | `Purse` |
| **Free pack supply** | Free openings that come back by a rule. Several packs can share one | `FreePackId`, `FreePackSupply`, `FreePackRule` |
| **Price list** | What every pack costs | `PriceList`, `PackQuote` |
| **Bundle** | Several of one pack for one price | `BundlePrice` |
| **Purse history** | What changed in a player's purse, and why. Off unless asked for | `PurseHistoryEntry` |

## Numbered copies: `Fortuitous.Minting` and `Fortuitous.Storage`

| Term | Meaning | Type |
|---|---|---|
| **Copy** | One numbered instance of a printing, such as #47 of 500 | `MintedCopy` |
| **Mint** | To give the copies in an opening their numbers. A second step, after the opening | `CopyLedger.Mint`, `CopyStore.MintAsync` |
| **Ledger** | Every copy issued so far, for a game that keeps its own save file | `CopyLedger` |
| **Number order** | Whether numbers are given out in order or shuffled | `NumberOrder` |
| **Opening id** | The caller's own id for one opening, so that a request sent twice counts once | `string` |

## Trading: `Fortuitous.Trading` and `Fortuitous.Storage`

| Term | Meaning | Type |
|---|---|---|
| **Trade** | What two players have agreed to give each other. Only a description until it is completed | `Trade`, `TradeItem` |
| **Offer** | A trade still waiting for an answer. Your game keeps these | |
| **Complete** | To carry a trade out: both sides move, or neither | `TradeStore.CompleteAsync` |
| **Trade id** | The caller's own id for one trade, so that a request sent twice counts once | `string` |
