using System.Data.Common;
using Fortuitous.Cards;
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

    /// <summary>Wraps a context and the content the players' cards come from.</summary>
    /// <param name="context">Your context.</param>
    /// <param name="catalogue">Used to count copies saved under a retired card id with the current one.</param>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="InvalidOperationException">The context's model has no Fortuitous tables.</exception>
    public PlayerStore(DbContext context, Catalogue catalogue)
    {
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

        return PlayerSnapshot.Load(
            playerId,
            version,
            cards.ToDictionary(row => row.CardId, row => row.Count, StringComparer.Ordinal),
            counters.ToDictionary(row => row.CounterKey, row => checked((uint)row.Misses), StringComparer.Ordinal),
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
    public async Task<PlayerSnapshot> SaveAsync(PlayerSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var cards = snapshot.ChangedCards().ToList();
        var counters = snapshot.ChangedCounters().ToList();

        foreach (var card in cards)
        {
            RequireFits(card.CardId, "Card id", nameof(snapshot));
        }

        foreach (var counter in counters)
        {
            RequireFits(counter.CounterKey, "Pity counter key", nameof(snapshot));
        }

        var rows = new List<EntityEntry>();

        try
        {
            var player = _context.Entry(new StoredPlayer { PlayerId = snapshot.PlayerId, Version = snapshot.Version + 1 });
            Track(player, snapshot.Version == 0 ? EntityState.Added : EntityState.Modified);

            // What the update looks for. Without a match nothing is written.
            player.Property(row => row.Version).OriginalValue = snapshot.Version;

            foreach (var (cardId, count, exists) in cards)
            {
                Track(
                    _context.Entry(new StoredCard { PlayerId = snapshot.PlayerId, CardId = cardId, Count = count }),
                    exists ? EntityState.Modified : EntityState.Added);
            }

            foreach (var (key, misses, exists) in counters)
            {
                Track(
                    _context.Entry(new StoredPityCounter { PlayerId = snapshot.PlayerId, CounterKey = key, Misses = misses }),
                    misses == 0 ? EntityState.Deleted : exists ? EntityState.Modified : EntityState.Added);
            }

            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error)
        {
            var isOurs = error is DbUpdateConcurrencyException
                && error.Entries.Any(entry => rows.Any(row => ReferenceEquals(row.Entity, entry.Entity)));

            if (isOurs || WasCancelledByTheDatabase(error.InnerException) || await WasSavedSinceAsync(snapshot, cancellationToken).ConfigureAwait(false))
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

    /// <summary>
    /// Whether the database chose this transaction as the one to give up, as in a deadlock.
    /// </summary>
    /// <remarks>
    /// Ordinary here: adding a new card makes MySQL share-lock the player's row, and the same save
    /// then updates that row, so two at once wait for each other. The version may not have moved
    /// yet, so it cannot tell. SQLSTATE class 40 is the standard's "transaction rollback": nothing
    /// was saved. All but 40003, which means the database does not know.
    /// </remarks>
    private static bool WasCancelledByTheDatabase(Exception? error) =>
        error is DbException { SqlState: { } state }
        && state.StartsWith("40", StringComparison.Ordinal)
        && state != "40003";

    /// <summary>
    /// Two saves that both insert a row fail on the key before the version is ever compared, so a
    /// conflict can arrive as an ordinary update error. The version tells them apart.
    /// </summary>
    private async Task<bool> WasSavedSinceAsync(PlayerSnapshot snapshot, CancellationToken cancellationToken)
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
            // error is then the honest one to report.
            return false;
        }
    }

    private async Task<long> ReadVersionAsync(string playerId, CancellationToken cancellationToken)
    {
        var player = await _context.Set<StoredPlayer>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.PlayerId == playerId, cancellationToken).ConfigureAwait(false);

        if (player is not null && !string.Equals(player.PlayerId, playerId, StringComparison.Ordinal))
        {
            // Carrying on would hand one player another's cards.
            throw new InvalidOperationException(
                $"Asked for player '{playerId}', the database answered with '{player.PlayerId}'. It does not compare ids " +
                "exactly. Pass an exact collation to " +
                $"{nameof(FortuitousStorageModelBuilderExtensions.AddFortuitousStorage)}.");
        }

        return player?.Version ?? 0;
    }

    private static void RequireFits(string text, string what, string parameter)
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
