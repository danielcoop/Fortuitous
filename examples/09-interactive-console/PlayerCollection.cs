using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;

namespace Fortuitous.Examples.InteractiveConsole;

/// <summary>
/// The player's collection, held in memory while the program runs.
/// </summary>
/// <remarks>
/// Core has no storage, so what a player owns is up to the consumer. A real product would keep it
/// in a database, as example 13 does.
/// <para>
/// Ownership is a count per printing.
/// </para>
/// <para>
/// <see cref="ICardCollection"/> is all that the engine needs from a consumer's storage. It asks
/// about all of a pool's cards in one call, so a real database gets one query per pool.
/// </para>
/// </remarks>
internal sealed class PlayerCollection : ICardCollection
{
    private readonly Dictionary<CardId, int> _counts = new();

    private PlayerCollection()
    {
    }

    internal static PlayerCollection Instance { get; } = new PlayerCollection();

    /// <summary>How many distinct printings are owned.</summary>
    internal int DistinctPrintings => _counts.Count;

    /// <summary>How many cards are owned in total, duplicates included.</summary>
    internal int TotalCards
    {
        get
        {
            var total = 0;

            foreach (var count in _counts.Values)
            {
                total += count;
            }

            return total;
        }
    }

    internal int PacksOpened { get; private set; }

    /// <summary>
    /// Pity counters after the last opening. Fortuitous keeps nothing between openings: each result
    /// returns the updated counters, and storing them is the consumer's job.
    /// </summary>
    internal PityCounters PityCounters { get; private set; } = PityCounters.None;

    internal void AddOpening(OpeningResult result)
    {
        foreach (var opened in result.Cards)
        {
            _counts.TryGetValue(opened.Card.Id, out var current);
            _counts[opened.Card.Id] = current + 1;
        }

        PityCounters = result.UpdatedPityCounters;
        PacksOpened++;
    }

    /// <summary>
    /// Answers one bulk ownership question. A real product would issue a single query here.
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

    internal int CountOf(CardId id)
    {
        _counts.TryGetValue(id, out var count);
        return count;
    }

    internal bool IsEmpty => _counts.Count == 0;
}
