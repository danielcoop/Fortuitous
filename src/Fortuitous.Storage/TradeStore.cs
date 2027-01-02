using Fortuitous.Cards;
using Fortuitous.Minting;
using Fortuitous.Trading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fortuitous.Storage;

/// <summary>
/// Carries out a <see cref="Trade"/> between two players, through your <see cref="DbContext"/>.
/// </summary>
/// <remarks>
/// Create one per <see cref="DbContext"/>, and like a <see cref="DbContext"/> do not share it
/// between threads. The model needs
/// <see cref="FortuitousTradingModelBuilderExtensions.AddFortuitousTrading"/>.
/// </remarks>
public sealed class TradeStore
{
    private readonly DbContext _context;
    private readonly Catalogue _catalogue;
    private readonly PlayerStore _players;
    private readonly bool _hasCopies;

    /// <summary>Wraps a context and the content the cards come from.</summary>
    /// <param name="context">Your context.</param>
    /// <param name="catalogue">Used to find cards saved under a retired id.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="InvalidOperationException">The context's model has no player tables, or no table for trades.</exception>
    public TradeStore(DbContext context, Catalogue catalogue)
    {
        _players = new PlayerStore(context, catalogue);

        if (context.Model.FindEntityType(typeof(StoredTrade)) is null)
        {
            throw new InvalidOperationException(
                $"{context.GetType().Name} has no table for trades. Call " +
                $"modelBuilder.{nameof(FortuitousTradingModelBuilderExtensions.AddFortuitousTrading)}() in OnModelCreating.");
        }

        _context = context;
        _catalogue = catalogue;
        _hasCopies = context.Model.FindEntityType(typeof(StoredCopy)) is not null;
    }

    /// <summary>
    /// Moves every card in the trade, together with anything else waiting in the context, in one
    /// transaction. Everything moves or nothing does, and only once for each trade id.
    /// </summary>
    /// <remarks>
    /// It reads what both players have now, so an offer made earlier is checked again here. Whether they
    /// both agreed is for your game to know. Pity counters, currency and free packs stay where they are.
    /// <para>
    /// This calls <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>. After a failure your own
    /// changes are still waiting in the context.
    /// </para>
    /// </remarks>
    /// <param name="tradeId">
    /// Your own id for this trade, up to 128 characters. Choose it when the offer is made, and send the
    /// same one when a request is retried.
    /// </param>
    /// <param name="trade">The trade.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Both players as saved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="trade"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An id is blank or too long, or the trade names one copy twice, by its current id and a retired one.
    /// </exception>
    /// <exception cref="TradeRefusedException">A player does not have what the trade says they give.</exception>
    /// <exception cref="TradeAlreadyCompletedException">This trade id has been used before.</exception>
    /// <exception cref="PlayerConflictException">
    /// One of the players was saved by something else at the same moment. Call this again with the same
    /// id; if you opened a transaction, roll it back first.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The trade names a numbered copy and the model has no minting tables, or the database does not
    /// compare ids exactly.
    /// </exception>
    public async Task<CompletedTrade> CompleteAsync(string tradeId, Trade trade, CancellationToken cancellationToken = default)
    {
        RequireId(tradeId);
        ArgumentNullException.ThrowIfNull(trade);

        if (!_hasCopies && trade.Items.Any(item => item.Number is not null))
        {
            throw new InvalidOperationException(
                $"The trade names a numbered copy, and {_context.GetType().Name} has no table for those. Call " +
                $"modelBuilder.{nameof(FortuitousMintingModelBuilderExtensions.AddFortuitousMinting)}() in OnModelCreating.");
        }

        // Before looking at the cards: the second time, they have already gone.
        if (await WasCompletedAsync(tradeId, cancellationToken).ConfigureAwait(false))
        {
            throw new TradeAlreadyCompletedException(tradeId);
        }

        trade = WithCurrentIds(trade);

        // Each player's version is read before their cards and copies. Everything that takes a card away
        // moves the version on, so if the saves below find it unchanged, this was all still true.
        var first = await _players.LoadAsync(trade.FirstPlayerId, cancellationToken).ConfigureAwait(false);
        var second = await _players.LoadAsync(trade.SecondPlayerId, cancellationToken).ConfigureAwait(false);
        var copies = await ReadCopiesAsync(trade, cancellationToken).ConfigureAwait(false);

        var problems = trade.FindProblems(first.PlayerId, first.Collection, copies.Keys)
            .Concat(trade.FindProblems(second.PlayerId, second.Collection, copies.Keys))
            .ToArray();

        if (problems.Length > 0)
        {
            // The same request may have gone through since the question above.
            throw await WasCompletedBeforeAsync(tradeId, first.PlayerId, cancellationToken).ConfigureAwait(false)
                ? new TradeAlreadyCompletedException(tradeId)
                : new TradeRefusedException(problems);
        }

        var moved = copies
            .Where(copy => trade.GivenBy(copy.Key.PlayerId).Any(item => item.Card == copy.Key.Card && item.Number == copy.Key.Number))
            .Select(copy => (Row: copy.Value, To: copy.Key.PlayerId == first.PlayerId ? second.PlayerId : first.PlayerId))
            .ToList();

        PlayerSnapshot[] players = [first.Exchange(trade), second.Exchange(trade)];

        await SaveAsync(
            new StoredTrade { TradeId = tradeId, FirstPlayerId = first.PlayerId, SecondPlayerId = second.PlayerId },
            players,
            moved,
            cancellationToken).ConfigureAwait(false);

        return new CompletedTrade(players[0].AsSaved(), players[1].AsSaved());
    }

    /// <summary>Whether a trade id has been carried out before.</summary>
    /// <param name="tradeId">The id given to <see cref="CompleteAsync"/>.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>True when that trade is done.</returns>
    /// <exception cref="ArgumentException"><paramref name="tradeId"/> is blank or too long.</exception>
    /// <exception cref="InvalidOperationException">The database does not compare ids exactly.</exception>
    public async Task<bool> WasCompletedAsync(string tradeId, CancellationToken cancellationToken = default)
    {
        RequireId(tradeId);

        var stored = await _context.Set<StoredTrade>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.TradeId == tradeId, cancellationToken).ConfigureAwait(false);

        if (stored is not null)
        {
            PlayerStore.RequireExact("trade", tradeId, stored.TradeId);
        }

        return stored is not null;
    }

    private async Task SaveAsync(
        StoredTrade trade,
        PlayerSnapshot[] players,
        IReadOnlyList<(StoredCopy Row, string To)> copies,
        CancellationToken cancellationToken)
    {
        foreach (var player in players)
        {
            _players.RequireStorable(player, "trade");
        }

        var rows = new List<EntityEntry>();

        try
        {
            foreach (var player in players)
            {
                _players.Write(player, openingId: null, Track);
            }

            foreach (var (row, to) in copies)
            {
                var copy = _context.Entry(row);
                Track(copy, EntityState.Unchanged);
                copy.Property(stored => stored.PlayerId).CurrentValue = to;
            }

            Track(_context.Entry(trade), EntityState.Added);

            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error)
        {
            if (await WasCompletedBeforeAsync(trade.TradeId, players[0].PlayerId, cancellationToken).ConfigureAwait(false))
            {
                throw new TradeAlreadyCompletedException(trade.TradeId, error);
            }

            foreach (var player in players)
            {
                if (await _players.WasSavedSinceAsync(player, cancellationToken).ConfigureAwait(false))
                {
                    throw new PlayerConflictException(player.PlayerId, error);
                }
            }

            if (PlayerStore.IsAbout(error, rows) || PlayerStore.WasCancelledByTheDatabase(error.InnerException))
            {
                throw new PlayerConflictException(players[0].PlayerId, error);
            }

            throw;
        }
        finally
        {
            // Never left tracked, so the context can load, save or retry these players again.
            for (var i = rows.Count - 1; i >= 0; i--)
            {
                rows[i].State = EntityState.Detached;
            }
        }

        void Track(EntityEntry row, EntityState state)
        {
            row.State = state;
            rows.Add(row);
        }
    }

    /// <summary>The same trade with every retired card id replaced by the current one.</summary>
    private Trade WithCurrentIds(Trade trade)
    {
        var builder = Trade.Between(trade.FirstPlayerId, trade.SecondPlayerId);

        foreach (var item in trade.Items)
        {
            var id = CurrentId(item.Card);
            _ = item.Number is { } number ? builder.GivesCopy(item.PlayerId, id, number) : builder.Gives(item.PlayerId, id, item.Count);
        }

        return builder.Build();
    }

    /// <summary>The numbered copies both players have of the cards in the trade, each with its row.</summary>
    private async Task<Dictionary<MintedCopy, StoredCopy>> ReadCopiesAsync(Trade trade, CancellationToken cancellationToken)
    {
        if (!_hasCopies)
        {
            return [];
        }

        var players = new[] { trade.FirstPlayerId, trade.SecondPlayerId };
        var cards = trade.Items.Select(item => item.Card).Distinct()
            .SelectMany(id => _catalogue.TryGetCard(id, out var card) ? card.PreviousIds.Prepend(card.Id) : [id])
            .Select(id => id.Value)
            .ToList();

        var rows = await _context.Set<StoredCopy>().AsNoTracking()
            .Where(row => players.Contains(row.PlayerId) && cards.Contains(row.CardId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // The run size is not needed to tell whose a copy is.
        return rows.ToDictionary(row => new MintedCopy(
            CurrentId(new CardId(row.CardId)), checked((uint)row.Number), runSize: null, row.PlayerId, row.OpeningId, row.Position));
    }

    private CardId CurrentId(CardId id) => _catalogue.TryGetCard(id, out var card) ? card.Id : id;

    /// <summary>
    /// Whether this trade id is taken. Asked with an update that changes nothing, because inside a
    /// caller's transaction MySQL answers a query with what the transaction first saw.
    /// </summary>
    private async Task<bool> WasCompletedBeforeAsync(string tradeId, string playerId, CancellationToken cancellationToken)
    {
        try
        {
            return await _context.Set<StoredTrade>()
                .Where(row => row.TradeId == tradeId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.FirstPlayerId, row => row.FirstPlayerId), cancellationToken)
                .ConfigureAwait(false) > 0;
        }
        catch (Exception error) when (PlayerStore.WasCancelledByTheDatabase(error))
        {
            // Asking was itself caught up in another save, and the transaction is gone. Trying again
            // will find out.
            throw new PlayerConflictException(playerId, error);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Some databases refuse every query once a transaction has failed. The caller's own error is
            // then the one to report.
            return false;
        }
    }

    private static void RequireId(string tradeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tradeId);
        PlayerStore.RequireFits(tradeId, "Trade id", nameof(tradeId));
    }
}
