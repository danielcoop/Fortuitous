using System;
using System.Collections.Generic;
using System.Linq;
using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using UnityEngine;

namespace PackOpening
{
    /// <summary>
    /// Everything Fortuitous does in this example, kept apart from everything Unity draws.
    /// </summary>
    /// <remarks>
    /// The content is authored in code (<see cref="GameContent"/>). The player's collection and
    /// pity counters live here, and every opening is <see cref="PackOpener.Open"/> with a fresh
    /// generator from a shared <see cref="SeedSource"/>: the generator is per opening, the seed
    /// source is what is shared.
    /// </remarks>
    public sealed class GameState : ICardCollection
    {
        /// <summary>Recorded on every opening, so a replay can refuse after a content change.</summary>
        public const string ContentId = "example12-content-2";

        private readonly Dictionary<CardId, int> _counts = new Dictionary<CardId, int>();
        private readonly SeedSource _seeds = new SeedSource();
        private readonly IReadOnlyDictionary<string, PackDefinition> _packs;

        public GameState()
        {
            Catalogue = GameContent.BuildCatalogue();
            _packs = GameContent.BuildPacks(Catalogue);
        }

        public Catalogue Catalogue { get; }

        public PityCounters Pity { get; private set; } = PityCounters.None;

        public bool Protection { get; set; }

        public int PacksOpened { get; private set; }

        public int TotalCards { get; private set; }

        public int Unique => _counts.Count;

        /// <summary>Printings a pack can contain: everything but the promo, which no pool names.</summary>
        public int Pullable => Catalogue.Cards.Count(c => c.Rarity.Value != "promo");

        public string SetName(string setId) => Catalogue.Sets.First(s => s.Id.Value == setId).Name;

        public PackDefinition PackFor(string setId) => _packs[setId];

        public int CountOf(CardId id) => _counts.TryGetValue(id, out var count) ? count : 0;

        /// <summary>The engine's only question about the collection, asked once per pool.</summary>
        public OwnedCards GetOwned(IReadOnlyList<CardId> ids)
        {
            var owned = new List<KeyValuePair<CardId, int>>();
            foreach (var id in ids)
            {
                if (_counts.TryGetValue(id, out var count))
                {
                    owned.Add(new KeyValuePair<CardId, int>(id, count));
                }
            }

            return owned.Count == 0 ? OwnedCards.None : OwnedCards.FromCounts(owned);
        }

        /// <summary>
        /// A presentation rank: the ladder's order, with the off-ladder "secret" tier on top.
        /// Rarity is a label, not a probability, so how dramatic a tier looks is this game's call.
        /// </summary>
        public int Rank(Rarity rarity)
        {
            if (Catalogue.RarityLadder.TryGetRank(rarity, out var rank))
            {
                return rank;
            }

            return rarity == GameContent.Tiers.Secret ? Catalogue.RarityLadder.Ranked.Count : 0;
        }

        private OpeningContext Context() =>
            new OpeningContext(
                this,
                Pity,
                Protection ? DuplicateProtection.PreferNew(factor: 4) : DuplicateProtection.None)
            .WithContentId(ContentId);

        /// <summary>Opens a pack and commits it to the collection and the pity counters.</summary>
        public OpeningInfo Open(string setId, ulong? seed = null)
        {
            var actualSeed = seed ?? _seeds.Next();
            var result = PackOpener.Open(PackFor(setId), Context(), new Xoshiro256StarStar(actualSeed));

            // Read "new" before committing, or every card would already be owned.
            var cards = result.Cards
                .Select(c => new RevealedCard(c, CountOf(c.Card.Id) == 0, Rank(c.Card.Rarity), Number(c.Card)))
                .ToList();

            foreach (var opened in result.Cards)
            {
                _counts[opened.Card.Id] = CountOf(opened.Card.Id) + 1;
            }

            Pity = result.UpdatedPityCounters;
            PacksOpened++;
            TotalCards += result.Cards.Count;

            return new OpeningInfo(setId, actualSeed, result, cards);
        }

        /// <summary>
        /// The first seed from <paramref name="from"/> whose pack would contain a card of at least
        /// <paramref name="minRank"/>, opened against the current context. Opening is a pure
        /// function, so trying a seed changes nothing. Used by the unattended demo, so its
        /// screenshots show the big reveals.
        /// </summary>
        public ulong FindSeed(string setId, int minRank, ulong from = 1)
        {
            var pack = PackFor(setId);
            for (var seed = from; seed < from + 20000; seed++)
            {
                var result = PackOpener.Open(pack, Context(), new Xoshiro256StarStar(seed));
                if (result.Cards.Any(c => Rank(c.Card.Rarity) >= minRank))
                {
                    return seed;
                }
            }

            return from;
        }

        /// <summary>
        /// Each bad-luck counter of a set's booster, with its threshold. The three rare slots share
        /// their counters, so each key is listed once.
        /// </summary>
        public IReadOnlyList<PityMeter> PityMeters(string setId)
        {
            var meters = new List<PityMeter>();
            var seen = new List<PityCounterKey>();
            foreach (var slot in PackFor(setId).Slots)
            {
                for (var tier = slot.Upgrade; tier != null; tier = tier.Upgrade)
                {
                    if (tier.Pity != null && !seen.Contains(tier.Pity.CounterKey))
                    {
                        seen.Add(tier.Pity.CounterKey);
                        var name = tier.Pool.Name.Substring(tier.Pool.Name.IndexOf(':') + 1);
                        meters.Add(new PityMeter(name, Pity.MissesFor(tier.Pity.CounterKey), tier.Pity.Threshold,
                            $"{tier.Numerator} in {tier.Denominator}"));
                    }
                }
            }

            return meters;
        }

        /// <summary>Collector number among the set's designs: a foil shares its base card's number.</summary>
        private string Number(CardDefinition card)
        {
            var set = Catalogue.Sets.First(s => s.Id == card.Set);
            var designs = set.Cards.Where(c => c.Variant?.Value != "foil").ToList();
            var design = card.Variant?.Value == "foil" ? card.AbstractCard?.Value : card.Id.Value;
            var index = designs.FindIndex(c => c.Id.Value == design) + 1;
            return $"{index:D2}/{designs.Count:D2}";
        }
    }

    public sealed class OpeningInfo
    {
        public OpeningInfo(string setId, ulong seed, OpeningResult result, IReadOnlyList<RevealedCard> cards)
        {
            SetId = setId;
            Seed = seed;
            Result = result;
            Cards = cards;
        }

        public string SetId { get; }

        public ulong Seed { get; }

        public OpeningResult Result { get; }

        public IReadOnlyList<RevealedCard> Cards { get; }
    }

    /// <summary>One card out of an opening, with what this game needs to stage it.</summary>
    public sealed class RevealedCard
    {
        public RevealedCard(OpenedCard opened, bool isNew, int rank, string number)
        {
            Opened = opened;
            IsNew = isNew;
            Rank = rank;
            Number = number;
            Design = CardDesigns.For(opened.Card.Variant?.Value == "foil" ? opened.Card.AbstractCard?.Value : opened.Card.Id.Value);
        }

        public OpenedCard Opened { get; }

        public CardDefinition Card => Opened.Card;

        public bool IsNew { get; }

        /// <summary>0 common, 1 uncommon, 2 rare, 3 mythic, 4 secret.</summary>
        public int Rank { get; }

        public string Number { get; }

        public CardDesign Design { get; }

        public bool IsFoil => Card.Variant?.Value == "foil";

        public bool IsSecret => Rank >= 4;

        /// <summary>Provenance in a sentence: which slot, and whether and how it upgraded.</summary>
        public string Provenance()
        {
            var tier = Opened.UpgradeTier;
            var how = Opened.UpgradeSource == UpgradeSource.Pity ? "guaranteed by bad-luck protection" : "rolled";
            var upgrade = tier == 0
                ? "no upgrade"
                : $"upgraded {tier} tier{(tier > 1 ? "s" : "")} into {Opened.PoolName.Substring(Opened.PoolName.IndexOf(':') + 1)}, {how}";
            var protection = Opened.DuplicateProtection == DuplicateProtectionOutcome.Applied
                ? "\nDuplicate protection reshaped this pool"
                : Opened.DuplicateProtection == DuplicateProtectionOutcome.Exhausted ? "\nEvery candidate was owned" : string.Empty;
            return $"{Opened.SlotName} slot · {upgrade}{protection}";
        }
    }

    public readonly struct PityMeter
    {
        public PityMeter(string tier, uint misses, uint threshold, string odds)
        {
            Tier = tier;
            Misses = misses;
            Threshold = threshold;
            Odds = odds;
        }

        public string Tier { get; }

        public uint Misses { get; }

        public uint Threshold { get; }

        public string Odds { get; }
    }
}
