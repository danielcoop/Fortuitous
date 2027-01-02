using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Economy;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Trading;

namespace Fortuitous.Storage;

/// <summary>
/// What one player owned when they were loaded, plus every opening applied since.
/// </summary>
/// <remarks>
/// Immutable. The engine needs a collection that cannot change while a pack is being opened
/// (ARCHITECTURE.md §6), which a live query cannot promise, so it reads this instead.
/// <see cref="Apply"/> returns a new snapshot, and nothing reaches the database until
/// <see cref="PlayerStore.SaveAsync(PlayerSnapshot, CancellationToken)"/>.
/// </remarks>
public sealed class PlayerSnapshot
{
    // As stored, by the id each row was saved under.
    private readonly IReadOnlyDictionary<string, int> _cardRows;
    private readonly IReadOnlyDictionary<string, uint> _counterRows;

    // The same rows as a save would leave them. One at zero goes.
    private readonly IReadOnlyDictionary<string, int> _newCardRows;

    // Every stored id that is not its card's current one, by the current one.
    private readonly ILookup<CardId, string> _retiredIds;

    private PlayerSnapshot(
        string playerId,
        long version,
        IReadOnlyDictionary<string, int> cardRows,
        IReadOnlyDictionary<string, uint> counterRows,
        IReadOnlyList<KeyValuePair<CardId, int>> cards,
        PityCounters pityCounters,
        IReadOnlyDictionary<string, int> newCardRows,
        ILookup<CardId, string> retiredIds,
        Purse storedPurse,
        Purse purse,
        IReadOnlyList<PurseChange> purseChanges)
    {
        PlayerId = playerId;
        Version = version;
        _cardRows = cardRows;
        _counterRows = counterRows;
        Cards = cards;
        Collection = CardCollections.FromCounts(cards);
        PityCounters = pityCounters;
        _newCardRows = newCardRows;
        _retiredIds = retiredIds;
        StoredPurse = storedPurse;
        Purse = purse;
        PurseChanges = purseChanges;
    }

    /// <summary>The player, as named when they were loaded.</summary>
    public string PlayerId { get; }

    /// <summary>Every printing owned and how many copies, ordered by card id.</summary>
    /// <remarks>
    /// Copies saved under a retired id are counted under the printing's current one. An id the
    /// catalogue does not know at all is kept as it is, so removing a card from content never loses
    /// what players own.
    /// </remarks>
    public IReadOnlyList<KeyValuePair<CardId, int>> Cards { get; }

    /// <summary>The same cards, in the shape the engine reads.</summary>
    public ICardCollection Collection { get; }

    /// <summary>The misses standing against each pity counter.</summary>
    public PityCounters PityCounters { get; }

    /// <summary>
    /// The player's currencies and free packs. Saved only when the model has
    /// <see cref="FortuitousEconomyModelBuilderExtensions.AddFortuitousEconomy"/>.
    /// </summary>
    public Purse Purse { get; }

    internal long Version { get; }

    /// <summary>The purse as it stands in the database, to tell what a save has to write.</summary>
    internal Purse StoredPurse { get; }

    /// <summary>Every step the purse took since loading, for the history.</summary>
    internal IReadOnlyList<PurseChange> PurseChanges { get; }

    internal static PlayerSnapshot Load(
        string playerId,
        long version,
        IReadOnlyDictionary<string, int> cardRows,
        IReadOnlyDictionary<string, uint> counterRows,
        Purse purse,
        Catalogue catalogue)
    {
        var counts = new Dictionary<CardId, int>();
        var retired = new List<(CardId Current, string Stored)>();

        foreach (var row in cardRows)
        {
            var id = new CardId(row.Key);
            var current = catalogue.TryGetCard(id, out var card) ? card.Id : id;
            Add(counts, current, row.Value);

            if (current != id)
            {
                retired.Add((current, row.Key));
            }
        }

        return new PlayerSnapshot(
            playerId,
            version,
            cardRows,
            counterRows,
            Ordered(counts),
            PityCounters.From(counterRows.Select(row => (new PityCounterKey(row.Key), row.Value)).ToArray()),
            cardRows,
            retired.OrderBy(row => row.Stored, StringComparer.Ordinal).ToLookup(row => row.Current, row => row.Stored),
            purse,
            purse,
            []);
    }

    /// <summary>
    /// The context to open this player's next pack with: their collection and pity counters.
    /// </summary>
    /// <param name="duplicateProtection">How to treat cards the player already owns. None by default.</param>
    /// <returns>A context for <see cref="PackOpener.Open"/>.</returns>
    public OpeningContext CreateContext(DuplicateProtection? duplicateProtection = null) =>
        new(Collection, PityCounters, duplicateProtection);

    /// <summary>
    /// Pays for one pack from <see cref="Purse"/>. Changes nothing in the database. A free one is
    /// always used first, and currency is only ever taken when it is named.
    /// </summary>
    /// <param name="prices">The price list.</param>
    /// <param name="pack">The pack about to be opened.</param>
    /// <param name="now">The time, from your server and never from the player's device.</param>
    /// <param name="payWith">The currency to take if there is no free one. Leave it out for free packs only.</param>
    /// <returns>A new snapshot; this one is unchanged.</returns>
    /// <exception cref="ArgumentNullException">The price list or the pack is null.</exception>
    /// <exception cref="ArgumentException">The list has no such price.</exception>
    /// <exception cref="NoFreePackException">There is no free one, and no currency was named.</exception>
    /// <exception cref="InsufficientFundsException">There is no free one, and too little of the currency.</exception>
    public PlayerSnapshot Pay(PriceList prices, PackDefinition pack, DateTimeOffset now, CurrencyId? payWith = null)
    {
        var paid = Purse.Pay(prices, pack, now, payWith);

        // Paying either takes currency or uses a free pack, never both.
        var used = Changes(Purse, paid, pack.Name).Any()
            ? null
            : paid.FreePacks.First(supply => !Purse.FreePacks.Contains(supply));

        return used is null
            ? WithPurse(paid, pack.Name)
            : With(paid, [new PurseChange(true, used.Id.Value, -1, used.Count, pack.Name)]);
    }

    /// <summary>
    /// Pays for several of one pack at its bundle price, from <see cref="Purse"/>. Changes nothing in
    /// the database. Then open that many, applying each result before opening the next.
    /// </summary>
    /// <param name="prices">The price list.</param>
    /// <param name="pack">The pack about to be opened.</param>
    /// <param name="packs">How many. The list must have a bundle of exactly this size.</param>
    /// <param name="payWith">The currency to take. Free packs are not used.</param>
    /// <returns>A new snapshot; this one is unchanged.</returns>
    /// <exception cref="ArgumentNullException">The price list or the pack is null.</exception>
    /// <exception cref="ArgumentException">The list has no such bundle.</exception>
    /// <exception cref="InsufficientFundsException">The player does not have that much.</exception>
    public PlayerSnapshot PayForBundle(PriceList prices, PackDefinition pack, uint packs, CurrencyId payWith) =>
        WithPurse(Purse.PayForBundle(prices, pack, packs, payWith), $"{packs} x {pack?.Name}");

    /// <summary>
    /// Replaces the player's purse, as after <see cref="Economy.Purse.Add"/>. Changes nothing in the database.
    /// </summary>
    /// <param name="purse">The new purse, made from <see cref="Purse"/>.</param>
    /// <param name="reason">
    /// What it was for, such as a purchase or a quest. Kept only in the history, if you turned it on.
    /// Call this once for each thing that happened: each call is a line of its own.
    /// </param>
    /// <returns>A new snapshot; this one is unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="purse"/> is null.</exception>
    public PlayerSnapshot WithPurse(Purse purse, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(purse);

        return With(purse, Changes(Purse, purse, reason));
    }

    /// <summary>
    /// Adds an opening's cards and moves the pity counters on. Changes nothing in the database.
    /// </summary>
    /// <remarks>
    /// To open several packs, apply each result before opening the next, so that each one sees what
    /// the last one gave.
    /// </remarks>
    /// <param name="result">An opening made with <see cref="CreateContext"/> on this snapshot.</param>
    /// <returns>A new snapshot; this one is unchanged.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The opening read different pity counters from this snapshot's, so applying it would undo or
    /// repeat the player's progress.
    /// </exception>
    public PlayerSnapshot Apply(OpeningResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var misses = PityCounters.Keys.ToDictionary(key => key, key => PityCounters.MissesFor(key));

        // Only the counters this pack can move. The rest are the player's, whatever the context said.
        foreach (var key in result.Pack.PityCounterKeys)
        {
            var before = PityCounters.MissesFor(key);
            var after = result.UpdatedPityCounters.MissesFor(key);

            if (after == before)
            {
                continue;
            }

            var read = result.ReplayRecord?.PityCountersRead.MissesFor(key) ?? 0;

            if (read != before)
            {
                throw new ArgumentException(
                    $"This opening read {read} misses for pity counter '{key}', but the player has {before}. " +
                    $"Open with {nameof(CreateContext)} from the snapshot it is applied to.",
                    nameof(result));
            }

            misses[key] = after;
        }

        var counts = new Dictionary<CardId, int>(Cards);
        var rows = new Dictionary<string, int>(_newCardRows, StringComparer.Ordinal);

        foreach (var opened in result.Cards)
        {
            Add(counts, opened.Card.Id, 1);
            Add(rows, opened.Card.Id.Value, 1);
        }

        return new PlayerSnapshot(
            PlayerId,
            Version,
            _cardRows,
            _counterRows,
            Ordered(counts),
            PityCounters.From(misses.Where(entry => entry.Value > 0).Select(entry => (entry.Key, entry.Value)).ToArray()),
            rows,
            _retiredIds,
            StoredPurse,
            Purse,
            PurseChanges);
    }

    /// <summary>
    /// Takes away this player's side of a trade and adds the other's. The caller has checked that they
    /// have it, and that the trade uses current card ids.
    /// </summary>
    internal PlayerSnapshot Exchange(Trade trade)
    {
        var counts = new Dictionary<CardId, int>(Cards);
        var rows = new Dictionary<string, int>(_newCardRows, StringComparer.Ordinal);

        foreach (var item in trade.GivenBy(PlayerId))
        {
            Add(counts, item.Card, -item.Count);
            var left = item.Count;

            // The copies may be spread over a retired id's row as well.
            foreach (var id in _retiredIds[item.Card].Prepend(item.Card.Value))
            {
                var taken = Math.Min(left, rows.GetValueOrDefault(id));

                if (taken > 0)
                {
                    rows[id] -= taken;
                    left -= taken;
                }
            }
        }

        foreach (var item in trade.Items.Where(item => item.PlayerId != PlayerId))
        {
            Add(counts, item.Card, item.Count);
            Add(rows, item.Card.Value, item.Count);
        }

        return new PlayerSnapshot(
            PlayerId, Version, _cardRows, _counterRows, Ordered(counts), PityCounters, rows, _retiredIds, StoredPurse, Purse, PurseChanges);
    }

    /// <summary>The card rows a save has to write, with whether each one already exists. Zero means the row goes.</summary>
    internal IEnumerable<(string CardId, int Count, bool Exists)> ChangedCards()
    {
        foreach (var (id, count) in _newCardRows)
        {
            var exists = _cardRows.TryGetValue(id, out var stored);

            if (count != stored)
            {
                yield return (id, count, exists);
            }
        }
    }

    /// <summary>The counter rows a save has to write. Zero misses means the row goes.</summary>
    internal IEnumerable<(string CounterKey, uint Misses, bool Exists)> ChangedCounters()
    {
        foreach (var (key, stored) in _counterRows)
        {
            var misses = PityCounters.MissesFor(new PityCounterKey(key));

            if (misses != stored)
            {
                yield return (key, misses, true);
            }
        }

        foreach (var key in PityCounters.Keys)
        {
            if (!_counterRows.ContainsKey(key.Value))
            {
                yield return (key.Value, PityCounters.MissesFor(key), false);
            }
        }
    }

    /// <summary>The balance rows a save has to write. Zero means the row goes.</summary>
    internal IEnumerable<(string CurrencyId, long Amount, bool Exists)> ChangedBalances() =>
        StoredPurse.Balances.Concat(Purse.Balances)
            .Select(entry => entry.Key)
            .Distinct()
            .Where(id => Purse.BalanceOf(id) != StoredPurse.BalanceOf(id))
            .Select(id => (id.Value, Purse.BalanceOf(id), StoredPurse.BalanceOf(id) != 0));

    /// <summary>The free-pack rows a save has to write. One that is gone was never there: a supply cannot be removed.</summary>
    internal IEnumerable<(FreePackSupply Supply, bool Exists)> ChangedFreePacks()
    {
        foreach (var supply in Purse.FreePacks)
        {
            var stored = StoredPurse.FreePacks.FirstOrDefault(other => other.Id == supply.Id);

            if (stored is null || stored.Count != supply.Count || stored.AsOf != supply.AsOf)
            {
                yield return (supply, stored is not null);
            }
        }
    }

    /// <summary>This player as they stand once <see cref="ChangedCards"/> and the rest are stored.</summary>
    internal PlayerSnapshot AsSaved()
    {
        var cardRows = _newCardRows.Where(row => row.Value > 0).ToDictionary(StringComparer.Ordinal);

        return new PlayerSnapshot(
            PlayerId,
            Version + 1,
            cardRows,
            PityCounters.Keys.ToDictionary(key => key.Value, key => PityCounters.MissesFor(key), StringComparer.Ordinal),
            Cards,
            PityCounters,
            cardRows,
            _retiredIds,
            Purse,
            Purse,
            []);
    }

    /// <summary>Summarises the player for diagnostics.</summary>
    /// <returns>Text such as <c>player 'ada': 12 printing(s), 1 pity counter(s)</c>.</returns>
    public override string ToString() => $"player '{PlayerId}': {Cards.Count} printing(s), {PityCounters}";

    private PlayerSnapshot With(Purse purse, IEnumerable<PurseChange> changes) =>
        new(PlayerId, Version, _cardRows, _counterRows, Cards, PityCounters, _newCardRows, _retiredIds, StoredPurse, purse, [.. PurseChanges, .. changes]);

    private static IEnumerable<PurseChange> Changes(Purse before, Purse after, string? reason) =>
        before.Balances.Concat(after.Balances)
            .Select(entry => entry.Key)
            .Distinct()
            .Order()
            .Where(id => after.BalanceOf(id) != before.BalanceOf(id))
            .Select(id => new PurseChange(false, id.Value, after.BalanceOf(id) - before.BalanceOf(id), after.BalanceOf(id), reason));

    private static void Add<TId>(Dictionary<TId, int> counts, TId id, int copies)
        where TId : notnull
    {
        counts.TryGetValue(id, out var current);
        counts[id] = checked(current + copies);
    }

    private static KeyValuePair<CardId, int>[] Ordered(Dictionary<CardId, int> counts) =>
        counts.Where(entry => entry.Value > 0).OrderBy(entry => entry.Key).ToArray();
}

/// <summary>One line for the history: a currency that changed, or a free pack that was used.</summary>
internal sealed record PurseChange(bool IsFreePack, string ItemId, long Change, long Balance, string? Reason);
