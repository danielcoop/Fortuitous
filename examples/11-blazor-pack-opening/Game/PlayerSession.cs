using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Examples.BlazorPackOpening.Game;

/// <summary>
/// One player: what they own, their pity counters, and their opening history. Scoped to the
/// Blazor circuit, so each browser tab is a fresh player.
/// </summary>
/// <remarks>
/// Openings run here, on the server. The browser asks for a pack and is told what was in it;
/// it never holds a seed it chose or a collection it could edit, which is the shape a real
/// product needs, and the replay record on every result is what lets a server verify an
/// opening after the fact (example 06).
/// <para>
/// The opening is committed — added to the collection, counters stored — the moment it runs,
/// before a single card is shown. Reveal order is presentation; it must never be the thing
/// that decides what the player owns, or closing the tab mid-reveal would reroll the pack.
/// </para>
/// </remarks>
public sealed class PlayerSession : ICardCollection
{
    private readonly Dictionary<CardId, int> _counts = new();
    private readonly List<HistoryEntry> _history = new();

    private readonly SeedSource _seeds;

    public PlayerSession(GameContent content, SeedSource seeds)
    {
        Content = content;
        _seeds = seeds;
    }

    public GameContent Content { get; }

    /// <summary>
    /// Pity counters as of the last opening. Fortuitous keeps no state between openings: each
    /// result hands back the updated counters, and storing them is the consumer's job.
    /// </summary>
    public PityCounters PityCounters { get; private set; } = PityCounters.None;

    public bool DuplicateProtectionOn { get; set; }

    public int PacksOpened { get; private set; }

    public int TotalCards { get; private set; }

    public IReadOnlyList<HistoryEntry> History => _history;

    public int CountOf(CardId id) => _counts.TryGetValue(id, out var count) ? count : 0;

    /// <summary>
    /// Answers one bulk ownership question per pool. A real product would issue one query.
    /// </summary>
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
    /// Opens a pack. With a seed the opening is reproducible — as long as the context matches
    /// too: the collection, the pity counters and the protection policy are all inputs.
    /// </summary>
    public OpeningView Open(string setId, ulong? seed)
    {
        var pack = Content.Packs[setId];
        var actualSeed = seed ?? _seeds.Next();

        var context = new OpeningContext(
            this,
            PityCounters,
            DuplicateProtectionOn ? DuplicateProtection.PreferNew(factor: 4) : DuplicateProtection.None);

        var result = PackOpener.Open(pack, context, new Xoshiro256StarStar(actualSeed));

        // Read "new" before committing, or every card would already be owned.
        var cards = result.Cards
            .Select(opened => new RevealedCard(
                opened.SlotIndex,
                FaceOf(opened.Card),
                CountOf(opened.Card.Id) == 0,
                opened.SlotName,
                opened.PoolName,
                opened.UpgradeTier,
                opened.UpgradeSource.ToString(),
                opened.DuplicateProtection.ToString()))
            .ToList();

        Commit(result);

        var best = result.Cards
            .OrderByDescending(c => Content.PresentationRank(c.Card.Rarity))
            .First();

        // Null only on a hand-built result; PackOpener.Open always supplies one.
        var record = result.ReplayRecord!;

        _history.Insert(0, new HistoryEntry(
            PacksOpened,
            actualSeed,
            Content.Catalogue.Sets.First(s => s.Id.Value == setId).Name,
            best.Card.Name,
            best.Card.Rarity.Value,
            DuplicateProtectionOn,
            record.AlgorithmId,
            record.PityCountersRead.Keys
                .Select(key => $"{key} = {record.PityCountersRead.MissesFor(key)}")
                .ToList()));

        return new OpeningView(actualSeed.ToString(System.Globalization.CultureInfo.InvariantCulture), setId, cards);
    }

    public CardFace FaceOf(CardDefinition card)
    {
        var design = CardDesigns.For(card);
        var set = Content.Catalogue.Sets.First(s => s.Id == card.Set);
        var position = 0;

        for (var i = 0; i < set.Cards.Count; i++)
        {
            if (set.Cards[i].Id == card.Id)
            {
                position = i + 1;
                break;
            }
        }

        return new CardFace(
            card.Id.Value,
            card.Name,
            design.TypeLine,
            design.Flavour,
            design.Art,
            card.Rarity.Value,
            Content.PresentationRank(card.Rarity),
            card.Variant?.Value,
            set.Id.Value,
            set.Name,
            $"{position:D2}/{set.Cards.Count:D2}");
    }

    public PackView PackViewOf(string setId)
    {
        var pack = Content.Packs[setId];
        var set = Content.Catalogue.Sets.First(s => s.Id.Value == setId);

        return new PackView(
            setId,
            set.Name,
            pack.Name,
            pack.Slots.Select(s => s.Name).ToList(),
            DescribeSlots(pack));
    }

    /// <summary>
    /// Every counter the pack can advance, read straight off its upgrade chains. A tier that is
    /// never reached never advances its counter — which is why the secret meter moves only on
    /// packs whose rare slot already went mythic.
    /// </summary>
    public IReadOnlyList<PityMeter> PityMetersFor(string setId)
    {
        var meters = new List<PityMeter>();

        foreach (var slot in Content.Packs[setId].Slots)
        {
            for (var tier = slot.Upgrade; tier is not null; tier = tier.Upgrade)
            {
                if (tier.Pity is null)
                {
                    continue;
                }

                meters.Add(new PityMeter(
                    tier.Pity.CounterKey.Value,
                    TierName(tier.Pool),
                    $"{tier.Numerator} in {tier.Denominator}",
                    PityCounters.MissesFor(tier.Pity.CounterKey),
                    tier.Pity.Threshold));
            }
        }

        return meters;
    }

    private void Commit(OpeningResult result)
    {
        foreach (var opened in result.Cards)
        {
            _counts[opened.Card.Id] = CountOf(opened.Card.Id) + 1;
        }

        TotalCards += result.Cards.Count;
        PityCounters = result.UpdatedPityCounters;
        PacksOpened++;
    }

    private static IReadOnlyList<string> DescribeSlots(PackDefinition pack)
    {
        var lines = new List<string>();
        var i = 0;

        while (i < pack.Slots.Count)
        {
            var slot = pack.Slots[i];
            var run = 1;

            while (i + run < pack.Slots.Count && ReferenceEquals(pack.Slots[i + run].Pool, slot.Pool)
                && pack.Slots[i + run].Upgrade is null && slot.Upgrade is null)
            {
                run++;
            }

            var line = run > 1 ? $"{run} × {slot.Name}" : $"1 × {slot.Name}";

            if (slot.Pool.DrawsWithoutReplacement)
            {
                line += ", never repeated";
            }

            for (var tier = slot.Upgrade; tier is not null; tier = tier.Upgrade)
            {
                var guarantee = tier.Pity is null ? string.Empty : $", sure by {tier.Pity.Threshold}";
                line += $" → {TierName(tier.Pool)} {tier.Numerator} in {tier.Denominator}{guarantee}";
            }

            lines.Add(line);
            i += run;
        }

        return lines;
    }

    /// <summary>"gloomwood:mythic" → "mythic". Pool names are the example's own convention.</summary>
    private static string TierName(CardPool pool)
    {
        var colon = pool.Name.LastIndexOf(':');
        return colon < 0 ? pool.Name : pool.Name[(colon + 1)..];
    }
}
