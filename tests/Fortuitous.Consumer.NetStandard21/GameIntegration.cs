using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Economy;
using Fortuitous.Json;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Consumer
{
    /// <summary>
    /// A game's integration layer, compiled the way Unity and Godot would compile it.
    /// </summary>
    /// <remarks>
    /// <b>This project exists to fail to build.</b> It asserts nothing at runtime; the assertion
    /// is that every line below compiles under <c>netstandard2.1</c> at <c>LangVersion 8.0</c>,
    /// which is the profile ARCHITECTURE §9 committed the library to and the reason core is not
    /// <c>net10.0</c>. The test suite targets <c>net10.0</c> and therefore cannot notice a public
    /// API that quietly requires something newer — a <c>record</c> in a signature, a generic-math
    /// constraint, an <c>init</c>-only setter a C# 8 caller cannot set.
    /// <para>
    /// It touches every package a game can load, because a game that can consume the engine but not
    /// the content loader is a game hand-writing its own loader (§8).
    /// </para>
    /// </remarks>
    public sealed class GameIntegration
    {
        private static readonly SetId Emberfall = new SetId("emberfall");
        private static readonly VariantDescriptor Foil = new VariantDescriptor("foil");
        private static readonly Tag Chase = new Tag("chase");

        private readonly Catalogue _catalogue;
        private readonly PackDefinition _booster;

        /// <summary>Builds content in code, the way a game with a small card list would.</summary>
        public GameIntegration()
        {
            _catalogue = new CatalogueBuilder()
                .WithRarityLadder(Tier.Common, Tier.Uncommon, Tier.Rare)
                .AddSet(Emberfall, "Emberfall", set => set
                    .AddCard(new CardId("ember-001"), "Ember Moth", Tier.Common)
                    .AddCard(new CardId("ember-001-foil"), "Ember Moth", Tier.Common, Foil)
                    .AddCard(new CardId("ember-002"), "Cinder Vole", Tier.Common)
                    .AddCard(new CardId("ember-010"), "Kiln Warden", Tier.Uncommon)
                    .AddCard(new CardId("ember-020"), "Forge Herald", Tier.Rare, tags: new[] { Chase }))
                .Build();

            var builder = new PackDefinitionBuilder(_catalogue, "Booster");
            var emberfall = CardFilter.Any.FromSet(Emberfall);

            var commons = builder.Pool("commons", emberfall.Rarity(Tier.Common).WithoutVariant());
            var rares = builder.Pool("rares", emberfall.RarityAtLeast(Tier.Rare));
            var foils = builder.Pool("foils", emberfall.Variant(Foil));
            var chase = builder.Pool("chase", emberfall.Tagged(Chase));

            // Two tiers on one slot, each with its own guarantee: the rare slot becomes a chase
            // 1 in 8, and a chase becomes a foil chase 1 in 5 of those. The five-argument
            // constructor is the one a C# 8 caller has to be able to reach.
            var foilChase = new SlotUpgrade(1, 5, foils, new PityRule(Pity.FoilChase, 12), null);

            _booster = builder
                .AddSlots(2, "common", commons)
                .AddSlot("foil", foils)
                .AddSlot("rare", rares, new SlotUpgrade(1, 8, chase, new PityRule(Pity.Chase, 10), foilChase))
                .Build();
        }

        /// <summary>Every rarity tier the game uses, each spelt once.</summary>
        private static class Tier
        {
            internal static readonly Rarity Common = new Rarity("common");
            internal static readonly Rarity Uncommon = new Rarity("uncommon");
            internal static readonly Rarity Rare = new Rarity("rare");
        }

        /// <summary>Persisted counter keys: rename the field freely, never the text.</summary>
        private static class Pity
        {
            internal static readonly PityCounterKey Chase = new PityCounterKey("chase");
            internal static readonly PityCounterKey FoilChase = new PityCounterKey("foil-chase");
        }

        /// <summary>The content release this integration serves; recorded on every opening.</summary>
        public const string ContentVersion = "booster-2026.12";

        /// <summary>Opens a pack from a persisted seed and the player's stored state.</summary>
        /// <remarks>
        /// The full replay shape of §5.4: a seed, the counters as stored, and the collection.
        /// Everything the caller must persist to reproduce this is either passed in here or
        /// handed back on the result.
        /// </remarks>
        public OpeningResult Open(ulong seed, ICardCollection collection, PityCounters counters)
        {
            var context = new OpeningContext(collection, counters, DuplicateProtection.PreferNew(3))
                .WithContentId(ContentVersion);

            return PackOpener.Open(_booster, context, new Xoshiro256StarStar(seed));
        }

        /// <summary>Whether a stored opening ran against the content this integration serves.</summary>
        public static bool IsCurrentContent(OpeningReplayRecord record) =>
            string.Equals(record.ContentId, ContentVersion, StringComparison.Ordinal);

        /// <summary>Opens a pack with a fresh seed from a shared <see cref="SeedSource"/>.</summary>
        /// <remarks>
        /// The seed source is the thing a host shares across requests; the generator is built
        /// per opening inside <see cref="Open"/>. The seed comes back so the caller can persist it.
        /// </remarks>
        public OpeningResult OpenWithFreshSeed(SeedSource seeds, ICardCollection collection, PityCounters counters, out ulong seed)
        {
            seed = seeds.Next();
            return Open(seed, collection, counters);
        }

        /// <summary>The counter keys to validate against player storage at load time (§4.2).</summary>
        public IReadOnlyList<PityCounterKey> CounterKeys => _booster.PityCounterKeys;

        /// <summary>Loads content from a document, the way a game shipping JSON would.</summary>
        /// <remarks>
        /// Exercises the source-generated serializer path under the AOT analyzers. A reflection
        /// resolver would work in the Unity editor and fail on an IL2CPP device build (§9).
        /// </remarks>
        public static LoadedContent LoadFromJson(string json) => JsonContent.Read(json);

        /// <summary>Writes the catalogue back out, for a content pipeline or a diff.</summary>
        public string WriteContent() => JsonContent.Write(_catalogue, new[] { _booster });

        /// <summary>
        /// A game's own test helper, built on <c>Fortuitous.Scenarios</c> — which must therefore
        /// be consumable from the same profile.
        /// </summary>
        public OpeningResult OpenWithScript(params ulong[] draws)
        {
            var result = PackOpener.Open(_booster, OpeningContext.Empty, new ScriptedRandomSource(draws));

            OpeningResultAssert.CardCount(result, 4);
            return result;
        }

        /// <summary>
        /// Asserts how far up its chain the rare slot went, the way a game's own test would.
        /// </summary>
        public void AssertRareSlotReached(OpeningResult result, int tier) =>
            OpeningResultAssert.UpgradedToTier(result, 3, tier);

        /// <summary>Reads provenance off a result, the way a reveal sequence would (§4.3).</summary>
        public string Describe(OpeningResult result)
        {
            var text = string.Empty;

            foreach (var opened in result.Cards)
            {
                var mark = opened.WasUpgraded
                    ? opened.UpgradeSource == UpgradeSource.Pity
                        ? " (pity, tier " + opened.UpgradeTier + ")"
                        : " (upgraded, tier " + opened.UpgradeTier + ")"
                    : string.Empty;

                text += opened.Card.Name + mark + "\n";
            }

            return text;
        }

        /// <summary>A set with every optional field in use, including limited copies (§2.4).</summary>
        public static Catalogue BuildCollectorSet()
        {
            var ignis = new AbstractCardId("ignis");
            var numbered = new CardDefinition(
                new CardId("gold-001"), "Ignis", new SetId("gold"), Tier.Rare, PrintRun.Limited(500));

            try
            {
                return new CatalogueBuilder()
                    .WithRarityLadder(Tier.Common, Tier.Rare)
                    .AddSet(numbered.Set, "Gold", set => set
                        .AddCard(numbered.Id, numbered.Name, numbered.Rarity, PrintRun.Limited(500), abstractCard: ignis)
                        .AddCard(new CardId("gold-001-foil"), "Ignis", Tier.Rare, PrintRun.Unlimited, Foil, ignis))
                    .Build();
            }
            catch (CatalogueValidationException error)
            {
                throw new InvalidOperationException("The gold set is wrong.", error);
            }
        }

        /// <summary>What a card's page would say about how many copies exist.</summary>
        public static string DescribeRun(CardDefinition card)
        {
            if (!(card.PrintRun is PrintRun run))
            {
                return "ordinary";
            }

            return run.Size is uint size ? "one of " + size : "numbered";
        }

        /// <summary>Resolves a stored card id, following a rename (§3.4), and names its set and rank.</summary>
        public string Look(CardId stored)
        {
            CardResolution found = _catalogue.Resolve(stored);

            if (!found.Found)
            {
                return "unknown";
            }

            SetDefinition set = _catalogue.GetSet(found.Card.Set);
            RarityLadder ladder = _catalogue.RarityLadder;

            return set.Name + (ladder.TryGetRank(found.Card.Rarity, out var rank) ? " " + rank : string.Empty);
        }

        /// <summary>Content warnings, for a build log.</summary>
        public static IEnumerable<string> Warnings(LoadedContent content)
        {
            foreach (CatalogueDiagnostic warning in content.Diagnostics)
            {
                yield return warning.Code + ": " + warning.Message;
            }
        }

        /// <summary>Loads a document a player supplied, where a mistake is expected.</summary>
        public static bool TryLoad(string json, out string problem)
        {
            try
            {
                JsonContent.Read(json);
                problem = string.Empty;
                return true;
            }
            catch (JsonContentException error)
            {
                problem = error.Message;
                return false;
            }
        }

        /// <summary>An odds-authored pool, and the odds page a store has to publish.</summary>
        public string PublishedOdds()
        {
            CardPool pool = new CardPoolBuilder(_catalogue, "odds")
                .Add(new CardId("ember-020"), Odds.OneIn(8))
                .Rest(CardFilter.Any.Rarity(Tier.Common))
                .Build();

            var text = string.Empty;

            for (var i = 0; i < pool.Entries.Count; i++)
            {
                PoolEntry entry = pool.Entries[i];
                text += entry.Card.Name + ": " + (pool.TryGetOdds(i, out var odds) ? odds.ToString() : "?") + "\n";
            }

            foreach (PackSlot slot in _booster.Slots)
            {
                text += slot.Name + " draws from " + slot.Pool.Name + "\n";
            }

            return text;
        }

        /// <summary>What support would read out of a stored opening (§5.4).</summary>
        public static string Explain(OpeningResult result, DuplicateProtection policy)
        {
            var text = policy.Mode == DuplicateProtectionMode.None ? "unprotected\n" : policy + "\n";

            foreach (OpenedCard card in result.Cards)
            {
                if (card.DuplicateProtection == DuplicateProtectionOutcome.Exhausted)
                {
                    text += card.SlotName + ": nothing new was left\n";
                }
            }

            foreach (PoolOwnership pool in result.ReplayRecord.Ownership)
            {
                foreach (OwnedEntry owned in pool.Owned)
                {
                    text += pool.PoolName + ": had " + owned.Count + " of " + owned.Card + "\n";
                }
            }

            return text;
        }

        /// <summary>A game's test: force the upgrade, and count how often storage was asked.</summary>
        public int CollectionReads()
        {
            var collection = new RecordingCardCollection(new CardId("ember-001"));
            var context = new OpeningContext(collection, PityCounters.None, DuplicateProtection.ExcludeOwned);

            try
            {
                OpeningResultAssert.Upgraded(PackOpener.Open(_booster, context, RandomSources.AlwaysLowest), 3);
            }
            catch (OpeningAssertionException)
            {
                return -1;
            }

            return collection.Calls + CardCollections.Empty.GetOwned(Array.Empty<CardId>()).DistinctOwned;
        }

        /// <summary>Pays for a pack: a free one if there is one, and gems if not.</summary>
        public Purse Pay(Purse purse, DateTimeOffset now)
        {
            var gems = new CurrencyId("gems");
            var daily = new FreePackId("daily");
            PriceList prices = new PriceListBuilder()
                .FreePacks(daily, FreePackRule.Every(TimeSpan.FromHours(12), 2))
                .Pack(_booster, AskGems)
                .Build();

            void AskGems(PackPriceBuilder pack) => pack.Free(daily).Price(gems, 5).Bundle(10, gems, 45);

            PackQuote quote = prices.Quote(purse, _booster, now);

            foreach (Price price in quote.Prices)
            {
                Console.WriteLine(price.Amount + " " + price.Currency);
            }

            foreach (BundlePrice bundle in quote.Bundles)
            {
                Console.WriteLine(bundle.Packs + " for " + bundle.Price.Amount);
            }

            foreach (FreePackSupply supply in purse.FreePacks)
            {
                Console.WriteLine(supply.Count + " at " + supply.AsOf);
            }

            try
            {
                return purse.Pay(prices, _booster, now, gems);
            }
            catch (NoFreePackException wait)
            {
                Console.WriteLine(wait.NextFreePackAt);
            }
            catch (InsufficientFundsException shortfall)
            {
                Console.WriteLine(shortfall.Needed - shortfall.Held);
            }

            return purse;
        }

        /// <summary>Reads prices from a file, buys ten packs, and ends the wait for a free one.</summary>
        public Purse BuyTen(Purse purse, string pricesJson, DateTimeOffset now)
        {
            PriceList prices = JsonPrices.Read(pricesJson, new[] { _booster });

            return purse
                .PayForBundle(prices, _booster, 10, new CurrencyId("gems"))
                .ShortenWait(prices, _booster, now, TimeSpan.FromHours(1))
                .SkipWait(prices, _booster, now);
        }

        /// <summary>Numbers an opening's limited cards, keeping the ledger in the game's own save file.</summary>
        public CopyLedger Number(CopyLedger ledger, string openingId, OpeningResult result)
        {
            try
            {
                ledger = CopyLedger.From(ledger.Copies).Mint(openingId, "me", result);
            }
            catch (PrintRunSoldOutException soldOut)
            {
                Console.WriteLine(soldOut.Card + " " + soldOut.RunSize);
            }
            catch (OpeningAlreadyMintedException repeated)
            {
                Console.WriteLine(repeated.OpeningId);
            }

            foreach (MintedCopy copy in ledger.FindOpening(openingId))
            {
                Console.WriteLine(copy.Card + " #" + copy.Number);
            }

            return ledger;
        }

        /// <summary>A game's own generator, such as one a console platform requires.</summary>
        public sealed class PlatformRandom : RandomSource
        {
            private ulong _state = 1;

            /// <inheritdoc />
            public override string AlgorithmId => "platform/1";

            /// <inheritdoc />
            public override ulong Next() => _state = (_state * 6364136223846793005UL) + 1442695040888963407UL;
        }

        /// <summary>
        /// A collection over the game's own storage — the one interface a consumer implements.
        /// </summary>
        /// <remarks>
        /// Bulk-shaped on purpose (§6): the engine asks once per pool per opening, so this method
        /// is not an N+1 against the game's save file however large the pool is.
        /// </remarks>
        public sealed class SaveFileCollection : ICardCollection
        {
            private readonly Dictionary<CardId, int> _counts = new Dictionary<CardId, int>();

            /// <summary>Records that the player owns <paramref name="count"/> of a printing.</summary>
            public void Record(CardId cardId, int count) => _counts[cardId] = count;

            /// <inheritdoc />
            public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
            {
                var owned = new List<KeyValuePair<CardId, int>>();

                for (var i = 0; i < ids.Count; i++)
                {
                    if (_counts.TryGetValue(ids[i], out var count) && count > 0)
                    {
                        owned.Add(new KeyValuePair<CardId, int>(ids[i], count));
                    }
                }

                return OwnedCards.FromCounts(owned);
            }
        }
    }
}
