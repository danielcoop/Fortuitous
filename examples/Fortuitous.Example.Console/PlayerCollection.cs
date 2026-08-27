namespace Fortuitous.Example.ConsoleApp;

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
/// Cards here are fungible, so ownership is a count per printing. Individually identifiable
/// cards are a per-definition choice in the architecture, but instances are not implemented yet.
/// </para>
/// </remarks>
internal sealed class PlayerCollection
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

    internal void AddOpening(OpeningResult result)
    {
        foreach (var opened in result.Cards)
        {
            _counts.TryGetValue(opened.Card.Id, out var current);
            _counts[opened.Card.Id] = current + 1;
        }

        PacksOpened++;
    }

    internal int CountOf(CardId id)
    {
        _counts.TryGetValue(id, out var count);
        return count;
    }

    internal bool IsEmpty => _counts.Count == 0;
}
