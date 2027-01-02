using System.Data.Common;
using Fortuitous.Cards;
using Fortuitous.Economy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fortuitous.Storage;

/// <summary>
/// Loads and saves players through your <see cref="DbContext"/>.
/// </summary>
/// <remarks>
/// Create one per <see cref="DbContext"/>, and like a <see cref="DbContext"/> do not share it
/// between threads. The model needs
/// <see cref="FortuitousStorageModelBuilderExtensions.AddFortuitousStorage"/>.
/// </remarks>
public sealed class PlayerStore
{
    private readonly DbContext _context;
    private readonly Catalogue _catalogue;
    private readonly TimeProvider _clock;
    private readonly bool _hasEconomy;
    private readonly bool _keepsHistory;

    /// <summary>Wraps a context and the content the players' cards come from.</summary>
    /// <param name="context">Your context.</param>
    /// <param name="catalogue">Used to count copies saved under a retired card id with the current one.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="InvalidOperationException">The context's model has no Fortuitous tables.</exception>
    public PlayerStore(DbContext context, Catalogue catalogue)
        : this(context, catalogue, TimeProvider.System)
    {
    }

    /// <summary>Wraps a context as the other constructor does, with a clock of your own, as in a test.</summary>
    /// <param name="context">Your context.</param>
    /// <param name="catalogue">Used to count copies saved under a retired card id with the current one.</param>
    /// <param name="clock">Dates the entries in the purse history. Nothing else reads it.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">The context's model has no Fortuitous tables.</exception>
    public PlayerStore(DbContext context, Catalogue catalogue, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(catalogue);

        if (context.Model.FindEntityType(typeof(StoredPlayer)) is null)
        {
            throw new InvalidOperationException(
                $"{context.GetType().Name} has no Fortuitous tables. Call " +
                $"modelBuilder.{nameof(FortuitousStorageModelBuilderExtensions.AddFortuitousStorage)}() in OnModelCreating.");
        }

        _context = context;
        _catalogue = catalogue;
        _clock = clock;
        _keepsHistory = context.Model.FindEntityType(typeof(StoredPurseChange)) is not null;
        _hasEconomy = context.Model.FindEntityType(typeof(StoredBalance)) is not null;
    }

    /// <summary>
    /// Loads everything one player owns. A player who has never been saved owns nothing.
    /// </summary>
    /// <param name="playerId">Your own id for the player, as text: up to 128 characters.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The player as they stand now.</returns>
    /// <exception cref="ArgumentException"><paramref name="playerId"/> is blank or too long.</exception>
    /// <exception cref="InvalidOperationException">
    /// The database answered with a different player, because it does not compare ids exactly.
    /// </exception>
    public async Task<PlayerSnapshot> LoadAsync(string playerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerId);
        RequireFits(playerId, "Player id", nameof(playerId));

        // The version first. If another save lands between these queries, the snapshot carries the
        // older version and its own save is refused, rather than a torn read being written back.
        var version = await ReadVersionAsync(playerId, cancellationToken).ConfigureAwait(false);

        var cards = await _context.Set<StoredCard>().AsNoTracking()
            .Where(row => row.PlayerId == playerId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var counters = await _context.Set<StoredPityCounter>().AsNoTracking()
            .Where(row => row.PlayerId == playerId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var purse = _hasEconomy ? await ReadPurseAsync(playerId, cancellationToken).ConfigureAwait(false) : Purse.Empty;

        return PlayerSnapshot.Load(
            playerId,
            version,
            cards.ToDictionary(row => row.CardId, row => row.Count, StringComparer.Ordinal),
            counters.ToDictionary(row => row.CounterKey, row => checked((uint)row.Misses), StringComparer.Ordinal),
            purse,
            _catalogue);
    }

    /// <summary>
    /// Saves every opening applied to a snapshot, together with anything else waiting in the
    /// context, in one transaction.
    /// </summary>
    /// <remarks>
    /// This calls <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>, so charging for a
    /// pack and granting its cards succeed or fail together. After a failure your own changes are
    /// still waiting in the context, as they are after any failed save.
    /// </remarks>
    /// <param name="snapshot">The player, with the openings applied.</param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>The player as saved. Use this one, not <paramref name="snapshot"/>, to carry on.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    /// <exception cref="ArgumentException">A card id or pity counter key is longer than 128 characters.</exception>
    /// <exception cref="PlayerConflictException">
    /// The player was saved by something else since loading, or the database cancelled this save to
    /// let another through.
    /// </exception>
    public Task<PlayerSnapshot> SaveAsync(PlayerSnapshot snapshot, CancellationToken cancellationToken = default) =>
        SaveAsync(snapshot, opening: null, cancellationToken);

    /// <summary>
    /// Saves as <see cref="SaveAsync(PlayerSnapshot, CancellationToken)"/> does, once only for each
    /// opening id. A request sent twice is granted and charged once.
    /// </summary>
    /// <remarks>
    /// Needs <see cref="FortuitousEconomyModelBuilderExtensions.AddFortuitousEconomy"/> or
    /// <see cref="FortuitousMintingModelBuilderExtensions.AddFortuitousMinting"/>, and adds one small
    /// row for each opening. If <see cref="CopyStore"/> numbers the same opening, save first and give
    /// both the same id.
    /// </remarks>
    /// <param name="snapshot">The player, with the opening applied.</param>
    /// <param name="openingId">
    /// Your own id for this opening, up to 128 characters. Choose it before opening, and send the same
    /// one when a request is retried.
    /// </param>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>The player as saved. Use this one, not <paramref name="snapshot"/>, to carry on.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    /// <exception cref="ArgumentException">An id is blank, or longer than 128 characters.</exception>
    /// <exception cref="InvalidOperationException">The model has no table for openings.</exception>
    /// <exception cref="OpeningAlreadySavedException">This opening id has been saved before.</exception>
    /// <exception cref="PlayerConflictException">
    /// The player was saved by something else since loading, or the database cancelled this save to
    /// let another through.
    /// </exception>
    public Task<PlayerSnapshot> SaveAsync(PlayerSnapshot snapshot, string openingId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(openingId);
        RequireFits(openingId, "Opening id", nameof(openingId));
        ArgumentNullException.ThrowIfNull(snapshot);
        RequireOpenings();

        return SaveAsync(
            snapshot,
            new StoredOpening { OpeningId = openingId, PlayerId = snapshot.PlayerId, AwaitsNumbers = true },
            cancellationToken);
    }

    /// <summary>Whether an opening id has been saved before.</summary>
    /// <remarks>
    /// Ask before <see cref="PlayerSnapshot.Pay"/>. A request sent again finds the money already spent,
    /// and would otherwise be told there is not enough of it. This is for a better answer, not for
    /// safety: two requests can both be told no, and saving is what lets only one through.
    /// </remarks>
    /// <param name="openingId">The id given to <see cref="SaveAsync(PlayerSnapshot, string, CancellationToken)"/>.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>True when that opening is done.</returns>
    /// <exception cref="ArgumentException"><paramref name="openingId"/> is blank or too long.</exception>
    /// <exception cref="InvalidOperationException">
    /// The model has no table for openings, or the database does not compare ids exactly.
    /// </exception>
    public async Task<bool> WasSavedAsync(string openingId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(openingId);
        RequireFits(openingId, "Opening id", nameof(openingId));
        RequireOpenings();

        var opening = await _context.Set<StoredOpening>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.OpeningId == openingId, cancellationToken).ConfigureAwait(false);

        if (opening is not null)
        {
            RequireExact("opening", openingId, opening.OpeningId);
        }

        return opening is not null;
    }

    /// <summary>What happened to a player's currency and free packs, newest first.</summary>
    /// <remarks>
    /// Free packs are listed when they are used, not when they arrive. Deleting the player deletes this.
    /// </remarks>
    /// <param name="playerId">The player.</param>
    /// <param name="take">The most entries to return.</param>
    /// <param name="skip">How many of the newest to leave out, for reading further back.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The entries. Empty for a player who has none.</returns>
    /// <exception cref="ArgumentException"><paramref name="playerId"/> is blank or too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Either number is negative.</exception>
    /// <exception cref="InvalidOperationException">The history is not turned on.</exception>
    public async Task<IReadOnlyList<PurseHistoryEntry>> FindPurseHistoryAsync(
        string playerId,
        int take = 100,
        int skip = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerId);
        RequireFits(playerId, "Player id", nameof(playerId));
        ArgumentOutOfRangeException.ThrowIfNegative(take);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);

        if (!_keepsHistory)
        {
            throw new InvalidOperationException(
                $"{_context.GetType().Name} keeps no purse history. Call " +
                $"modelBuilder.{nameof(FortuitousEconomyModelBuilderExtensions.AddFortuitousEconomy)}(keepHistory: true) in OnModelCreating.");
        }

        var rows = await _context.Set<StoredPurseChange>().AsNoTracking()
            .Where(row => row.PlayerId == playerId)
            .OrderByDescending(row => row.Version).ThenByDescending(row => row.Line)
            .Skip(skip).Take(take)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var row in rows)
        {
            RequireExact("player", playerId, row.PlayerId);
        }

        return rows.ConvertAll(row => new PurseHistoryEntry(row));
    }

    private void RequireOpenings()
    {
        if (_context.Model.FindEntityType(typeof(StoredOpening)) is null)
        {
            throw new InvalidOperationException(
                $"{_context.GetType().Name} has no table for openings. Call " +
                $"modelBuilder.{nameof(FortuitousEconomyModelBuilderExtensions.AddFortuitousEconomy)}() in OnModelCreating.");
        }
    }

    private async Task<PlayerSnapshot> SaveAsync(PlayerSnapshot snapshot, StoredOpening? opening, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        RequireStorable(snapshot, nameof(snapshot));

        var rows = new List<EntityEntry>();

        try
        {
            Write(snapshot, opening?.OpeningId, Track);

            if (opening is not null)
            {
                Track(_context.Entry(opening), EntityState.Added);
            }

            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error)
        {
            // Before asking about the player: two copies of one request also conflict over the player,
            // and "already done" is the more useful answer.
            if (opening is not null && await WasSavedBeforeAsync(opening, cancellationToken).ConfigureAwait(false))
            {
                throw new OpeningAlreadySavedException(opening.OpeningId, error);
            }

            if (IsAbout(error, rows) || WasCancelledByTheDatabase(error.InnerException) || await WasSavedSinceAsync(snapshot, cancellationToken).ConfigureAwait(false))
            {
                throw new PlayerConflictException(snapshot.PlayerId, error);
            }

            throw;
        }
        finally
        {
            // Never left tracked, so the context can load, save or retry this player again.
            for (var i = rows.Count - 1; i >= 0; i--)
            {
                rows[i].State = EntityState.Detached;
            }
        }

        return snapshot.AsSaved();

        void Track(EntityEntry row, EntityState state)
        {
            row.State = state;
            rows.Add(row);
        }
    }

    /// <summary>Refuses a snapshot this model has no room for, before anything is tracked.</summary>
    internal void RequireStorable(PlayerSnapshot snapshot, string parameter)
    {
        var cards = snapshot.ChangedCards().ToList();
        var counters = snapshot.ChangedCounters().ToList();
        var balances = snapshot.ChangedBalances().ToList();
        var freePacks = snapshot.ChangedFreePacks().ToList();

        if (!_hasEconomy && balances.Count + freePacks.Count > 0)
        {
            throw new InvalidOperationException(
                $"{_context.GetType().Name} has nowhere to save the player's purse. Call " +
                $"modelBuilder.{nameof(FortuitousEconomyModelBuilderExtensions.AddFortuitousEconomy)}() in OnModelCreating.");
        }

        foreach (var card in cards)
        {
            RequireFits(card.CardId, "Card id", parameter);
        }

        foreach (var counter in counters)
        {
            RequireFits(counter.CounterKey, "Pity counter key", parameter);
        }

        foreach (var balance in balances)
        {
            RequireFits(balance.CurrencyId, "Currency id", parameter);
        }

        // One that came and went in the same save changes no balance, and still has a line.
        foreach (var change in snapshot.PurseChanges)
        {
            RequireFits(change.ItemId, change.IsFreePack ? "Free pack id" : "Currency id", parameter);
        }

        foreach (var (supply, _) in freePacks)
        {
            RequireFits(supply.Id.Value, "Free pack id", parameter);
        }
    }

    /// <summary>Hands over every row that changed, for the caller to save and then let go of.</summary>
    internal void Write(PlayerSnapshot snapshot, string? openingId, Action<EntityEntry, EntityState> track)
    {
        var player = _context.Entry(new StoredPlayer { PlayerId = snapshot.PlayerId, Version = snapshot.Version + 1 });
        track(player, snapshot.Version == 0 ? EntityState.Added : EntityState.Modified);

        // What the update looks for. Without a match nothing is written.
        player.Property(row => row.Version).OriginalValue = snapshot.Version;

        foreach (var (cardId, count, exists) in snapshot.ChangedCards())
        {
            track(
                _context.Entry(new StoredCard { PlayerId = snapshot.PlayerId, CardId = cardId, Count = count }),
                count == 0 ? EntityState.Deleted : exists ? EntityState.Modified : EntityState.Added);
        }

        foreach (var (key, misses, exists) in snapshot.ChangedCounters())
        {
            track(
                _context.Entry(new StoredPityCounter { PlayerId = snapshot.PlayerId, CounterKey = key, Misses = misses }),
                misses == 0 ? EntityState.Deleted : exists ? EntityState.Modified : EntityState.Added);
        }

        foreach (var (id, amount, exists) in snapshot.ChangedBalances())
        {
            track(
                _context.Entry(new StoredBalance { PlayerId = snapshot.PlayerId, CurrencyId = id, Amount = amount }),
                amount == 0 ? EntityState.Deleted : exists ? EntityState.Modified : EntityState.Added);
        }

        foreach (var (supply, exists) in snapshot.ChangedFreePacks())
        {
            var row = new StoredFreePacks
            {
                PlayerId = snapshot.PlayerId,
                FreePackId = supply.Id.Value,
                Count = supply.Count,
                AsOfTicks = supply.AsOf.UtcTicks,
            };

            track(_context.Entry(row), exists ? EntityState.Modified : EntityState.Added);
        }

        for (var line = 0; _keepsHistory && line < snapshot.PurseChanges.Count; line++)
        {
            var change = snapshot.PurseChanges[line];

            track(
                _context.Entry(new StoredPurseChange
                {
                    PlayerId = snapshot.PlayerId,
                    Version = snapshot.Version + 1,
                    Line = line,
                    IsFreePack = change.IsFreePack,
                    ItemId = change.ItemId,
                    Change = change.Change,
                    Balance = change.Balance,
                    Reason = change.Reason,
                    OpeningId = openingId,
                    AtTicks = _clock.GetUtcNow().UtcTicks,
                }),
                EntityState.Added);
        }
    }

    /// <summary>Whether a save failed because one of these rows was not as expected.</summary>
    internal static bool IsAbout(DbUpdateException error, IReadOnlyList<EntityEntry> rows) =>
        error is DbUpdateConcurrencyException
        && error.Entries.Any(entry => rows.Any(row => ReferenceEquals(row.Entity, entry.Entity)));

    /// <summary>
    /// Whether the database chose this transaction as the one to give up, as in a deadlock.
    /// </summary>
    /// <remarks>
    /// Ordinary here: adding a new card makes MySQL share-lock the player's row, and the same save
    /// then updates that row, so two at once wait for each other. The version may not have moved
    /// yet, so it cannot tell. SQLSTATE class 40 is the standard's "transaction rollback": nothing
    /// was saved. All but 40003, which means the database does not know.
    /// </remarks>
    internal static bool WasCancelledByTheDatabase(Exception? error) =>
        error is DbException { SqlState: { } state }
        && state.StartsWith("40", StringComparison.Ordinal)
        && state != "40003";

    /// <summary>
    /// Two saves that both insert a row fail on the key before the version is ever compared, so a
    /// conflict can arrive as an ordinary update error. The version tells them apart.
    /// </summary>
    internal async Task<bool> WasSavedSinceAsync(PlayerSnapshot snapshot, CancellationToken cancellationToken)
    {
        try
        {
            if (await ReadVersionAsync(snapshot.PlayerId, cancellationToken).ConfigureAwait(false) != snapshot.Version)
            {
                return true;
            }

            // Inside a caller's transaction, MySQL answers that query with what the transaction first
            // saw. An update always looks at the row as it is now, so ask with one that changes
            // nothing.
            return _context.Database.CurrentTransaction is not null
                && await _context.Set<StoredPlayer>()
                    .Where(row => row.PlayerId == snapshot.PlayerId && row.Version != snapshot.Version)
                    .ExecuteUpdateAsync(set => set.SetProperty(row => row.Version, row => row.Version), cancellationToken)
                    .ConfigureAwait(false) > 0;
        }
        catch (Exception error) when (WasCancelledByTheDatabase(error))
        {
            // Asking was itself caught up in another save, and the transaction is gone.
            return true;
        }
        catch (Exception)
        {
            // Some databases refuse every query once a transaction has failed. The caller's own
            // error is then the one to report.
            return false;
        }
    }

    /// <summary>
    /// Whether this opening id is taken. Asked with an update that changes nothing, for the reason
    /// in <see cref="WasSavedSinceAsync"/>.
    /// </summary>
    private async Task<bool> WasSavedBeforeAsync(StoredOpening opening, CancellationToken cancellationToken)
    {
        try
        {
            return await _context.Set<StoredOpening>()
                .Where(row => row.OpeningId == opening.OpeningId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.AwaitsNumbers, row => row.AwaitsNumbers), cancellationToken)
                .ConfigureAwait(false) > 0;
        }
        catch (Exception error) when (WasCancelledByTheDatabase(error))
        {
            // Asking was itself caught up in another save, and the transaction is gone. Trying again
            // will find out.
            throw new PlayerConflictException(opening.PlayerId, error);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private async Task<Purse> ReadPurseAsync(string playerId, CancellationToken cancellationToken)
    {
        var balances = await _context.Set<StoredBalance>().AsNoTracking()
            .Where(row => row.PlayerId == playerId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var freePacks = await _context.Set<StoredFreePacks>().AsNoTracking()
            .Where(row => row.PlayerId == playerId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return Purse.From(
            balances.Select(row => KeyValuePair.Create(new CurrencyId(row.CurrencyId), row.Amount)),
            freePacks.Select(row => new FreePackSupply(
                new FreePackId(row.FreePackId),
                checked((uint)row.Count),
                new DateTimeOffset(row.AsOfTicks, TimeSpan.Zero))));
    }

    private async Task<long> ReadVersionAsync(string playerId, CancellationToken cancellationToken)
    {
        var player = await _context.Set<StoredPlayer>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.PlayerId == playerId, cancellationToken).ConfigureAwait(false);

        if (player is not null)
        {
            // Carrying on would hand one player another's cards.
            RequireExact("player", playerId, player.PlayerId);
        }

        return player?.Version ?? 0;
    }

    internal static void RequireExact(string what, string asked, string answered)
    {
        if (!string.Equals(asked, answered, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Asked for {what} '{asked}', the database answered with '{answered}'. It does not compare ids " +
                "exactly. Pass an exact collation to " +
                $"{nameof(FortuitousStorageModelBuilderExtensions.AddFortuitousStorage)} and the methods like it.");
        }
    }

    internal static void RequireFits(string text, string what, string parameter)
    {
        if (text.Length > FortuitousStorageModelBuilderExtensions.MaximumKeyLength)
        {
            throw new ArgumentException(
                $"{what} '{text}' is {text.Length} characters long. " +
                $"The most that can be stored is {FortuitousStorageModelBuilderExtensions.MaximumKeyLength}.",
                parameter);
        }
    }
}
