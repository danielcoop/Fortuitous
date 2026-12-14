using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;

namespace Fortuitous.Examples.InteractiveConsole;

/// <summary>
/// The player's collection, held in memory for the lifetime of the process.
/// </summary>
/// <remarks>
/// Fortuitous owns no storage: it generates pack contents and stops there. What a player owns
/// is the consumer's concern, which is why this type lives in the example rather than in the
/// library. A real product would back this with a database.
/// <para>
/// A singleton because this is a sample. Nothing in Fortuitous requires or encourages one —
/// the library never reaches for ambient state.
/// </para>
/// <para>
/// Cards here are fungible, so ownership is a count per printing — which is the whole of what
/// v1 models. Individually identifiable instances are deferred to post-v1 (ARCHITECTURE §2.4).
/// </para>
/// <para>
/// It implements <see cref="ICardCollection"/>, which is the whole of what Fortuitous asks of a
/// consumer's storage. The interface is bulk-shaped: the engine asks about a pool's cards in
/// one call rather than one card at a time, so duplicate protection never turns into an N+1
/// against a real database.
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
    /// Pity counters as of the last opening. Fortuitous keeps no state between openings: each
    /// result reports the updated counters, and storing them is the consumer's job.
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
