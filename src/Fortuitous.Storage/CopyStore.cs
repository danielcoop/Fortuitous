using System.Data.Common;
using Fortuitous.Cards;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Microsoft.EntityFrameworkCore;

namespace Fortuitous.Storage;

/// <summary>
/// Gives each copy of a card with a <see cref="PrintRun"/> its own number, through your
/// <see cref="DbContext"/>.
/// </summary>
/// <remarks>
/// Create one per <see cref="DbContext"/>, and like a <see cref="DbContext"/> do not share it
/// between threads. The model needs
/// <see cref="FortuitousMintingModelBuilderExtensions.AddFortuitousMinting"/>. For one player on
/// one device, <see cref="CopyLedger"/> does the same without a database.
/// </remarks>
public sealed class CopyStore
{
    private readonly DbContext _context;
    private readonly Catalogue _catalogue;
    private readonly NumberOrder _order;

    /// <summary>Wraps a context and the content the cards come from.</summary>
    /// <param name="context">Your context.</param>
    /// <param name="catalogue">Used to carry a renamed card's numbers on from where they were.</param>
    /// <param name="order">
    /// The order to give numbers out in. It is settled for each card when its first copy is issued:
    /// changing this later affects only cards nobody has pulled yet.
    /// </param>
    /// <exception cref="ArgumentNullException">The context or the catalogue is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="order"/> is not a known order.</exception>
    /// <exception cref="InvalidOperationException">The context's model has no minting tables.</exception>
    public CopyStore(DbContext context, Catalogue catalogue, NumberOrder order = NumberOrder.Ascending)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(catalogue);

        if (!Enum.IsDefined(order))
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, "Not a known number order.");
        }

        if (context.Model.FindEntityType(typeof(StoredPrintRun)) is null)
        {
            throw new InvalidOperationException(
                $"{context.GetType().Name} has no minting tables. Call " +
                $"modelBuilder.{nameof(FortuitousMintingModelBuilderExtensions.AddFortuitousMinting)}() in OnModelCreating.");
        }

        _context = context;
        _catalogue = catalogue;
        _order = order;
    }

    /// <summary>
    /// Numbers every card in an opening that has a <see cref="PrintRun"/>. Cards without one are
    /// left alone.
    /// </summary>
    /// <remarks>
    /// Run it in a transaction of your own, together with saving the cards, and commit only if it
    /// succeeds. <b>After any exception, roll back:</b> committing would keep the cards without
    /// their numbers. Do not show the player anything before the commit.
    /// <para>
    /// This also saves whatever is waiting in the context. Call it last: from here to the commit,
    /// anyone else who pulls the same numbered card has to wait.
    /// </para>
    /// </remarks>
    /// <param name="openingId">
    /// Your own id for this opening, up to 128 characters. Choose it before opening, and send the
    /// same one when a request is retried. If you also give one to
    /// <see cref="PlayerStore.SaveAsync(PlayerSnapshot, string, CancellationToken)"/>, give both the same.
    /// </param>
    /// <param name="playerId">Your own id for the player, up to 128 characters.</param>
    /// <param name="result">The opening.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The numbered copies in slot order. Empty when no card in the opening is numbered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
    /// <exception cref="ArgumentException">An id is blank or too long.</exception>
    /// <exception cref="PrintRunSoldOutException">A limited card has too few numbers left.</exception>
    /// <exception cref="OpeningAlreadyMintedException">This opening id has been used before.</exception>
    /// <exception cref="PlayerConflictException">The database cancelled the transaction to let another through.</exception>
    /// <exception cref="InvalidOperationException">
    /// No transaction is open, a print run's size has changed since its first copy was issued, or the
    /// database does not compare ids exactly.
    /// </exception>
    public async Task<IReadOnlyList<MintedCopy>> MintAsync(
        string openingId,
        string playerId,
        OpeningResult result,
        CancellationToken cancellationToken = default)
    {
        RequireId(openingId, "Opening id", nameof(openingId));
        RequireId(playerId, "Player id", nameof(playerId));
        ArgumentNullException.ThrowIfNull(result);

        if (_context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                $"{nameof(MintAsync)} needs a transaction, so that a card and its number are saved together. " +
                "Call Database.BeginTransactionAsync() first, and save the player inside it too.");
        }

        // One lock order for everyone, so two openings holding the same two cards cannot block
        // each other.
        var numbered = result.Cards
            .Select((opened, position) => (opened.Card, Position: position))
            .Where(entry => entry.Card.PrintRun is not null)
            .GroupBy(entry => entry.Card.Id)
            .OrderBy(group => group.Key)
            .ToList();

        foreach (var group in numbered)
        {
            RequireId(group.Key.Value, "Card id", nameof(result));
        }

        // The caller's own changes first and alone, so that a failure of theirs is never mistaken
        // for one of these.
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await RecordOpeningAsync(openingId, playerId, cancellationToken).ConfigureAwait(false);

            var rows = new List<StoredCopy>();
            var copies = new List<MintedCopy>();

            foreach (var group in numbered)
            {
                var positions = group.Select(entry => entry.Position).ToList();
                var card = group.First().Card;
                var run = await TakeAsync(card, positions.Count, cancellationToken).ConfigureAwait(false);
                var nth = run.Issued - positions.Count;

                foreach (var position in positions)
                {
                    nth++;

                    var row = new StoredCopy
                    {
                        CardId = run.CardId,
                        Number = run is { ShuffleKey: { } key, Size: { } size } ? NumberShuffle.NumberOf(nth, size, key) : nth,
                        PlayerId = playerId,
                        OpeningId = openingId,
                        Position = position,
                    };

                    rows.Add(row);
                    copies.Add(ToCopy(row, run.Size));
                }
            }

            await InsertAsync(rows, cancellationToken).ConfigureAwait(false);
            return copies.OrderBy(copy => copy.Position).ToArray();
        }
        catch (Exception error) when (WasCancelledByTheDatabase(error))
        {
            throw new PlayerConflictException(playerId, error);
        }
    }

    /// <summary>Finds the numbers an earlier opening was given.</summary>
    /// <remarks>A copy traded since then names the player who has it now.</remarks>
    /// <param name="openingId">The id it was minted with.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>
    /// Its copies in slot order, which is empty when it held no numbered card; or null when there has
    /// been no such opening.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="openingId"/> is blank or too long.</exception>
    /// <exception cref="InvalidOperationException">The database does not compare ids exactly.</exception>
    public async Task<IReadOnlyList<MintedCopy>?> FindOpeningAsync(string openingId, CancellationToken cancellationToken = default)
    {
        RequireId(openingId, "Opening id", nameof(openingId));

        var opening = await _context.Set<StoredOpening>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.OpeningId == openingId, cancellationToken).ConfigureAwait(false);

        if (opening is null)
        {
            return null;
        }

        RequireExact(openingId, opening.OpeningId);

        var copies = await ReadAsync(
            _context.Set<StoredCopy>().Where(row => row.OpeningId == openingId), cancellationToken).ConfigureAwait(false);

        return copies.OrderBy(copy => copy.Position).ToArray();
    }

    /// <summary>Lists every numbered copy a player has, pulled or traded for.</summary>
    /// <param name="playerId">The player.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>Their copies, by card id and then number.</returns>
    /// <exception cref="ArgumentException"><paramref name="playerId"/> is blank or too long.</exception>
    /// <exception cref="InvalidOperationException">The database does not compare ids exactly.</exception>
    public async Task<IReadOnlyList<MintedCopy>> FindPlayerCopiesAsync(string playerId, CancellationToken cancellationToken = default)
    {
        RequireId(playerId, "Player id", nameof(playerId));

        var copies = await ReadAsync(
            _context.Set<StoredCopy>().Where(row => row.PlayerId == playerId), cancellationToken).ConfigureAwait(false);

        foreach (var copy in copies)
        {
            RequireExact(playerId, copy.PlayerId);
        }

        return copies.OrderBy(copy => copy.Card).ThenBy(copy => copy.Number).ToArray();
    }

    private async Task RecordOpeningAsync(string openingId, string playerId, CancellationToken cancellationToken)
    {
        var openings = _context.Set<StoredOpening>();

        // Saved a moment ago by PlayerStore, under this same id. A transaction always sees its own
        // rows. Looking first rather than updating first matters on MySQL, where an update that finds
        // nothing locks the gap, and two of those deadlock.
        if (await openings.AnyAsync(row => row.OpeningId == openingId && row.PlayerId == playerId && row.AwaitsNumbers, cancellationToken).ConfigureAwait(false)
            && await openings.Where(row => row.OpeningId == openingId && row.AwaitsNumbers)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.AwaitsNumbers, false), cancellationToken).ConfigureAwait(false) > 0)
        {
            return;
        }

        try
        {
            var opening = new StoredOpening { OpeningId = openingId, PlayerId = playerId, AwaitsNumbers = false };
            await InsertAsync([opening], cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error) when (!WasCancelledByTheDatabase(error))
        {
            // The key is all that can be broken here. If this id is being used by someone else right
            // now, the database made us wait for them to finish before saying so.
            if (BrokeAConstraint(error)
                || await _context.Set<StoredOpening>().AnyAsync(row => row.OpeningId == openingId, cancellationToken).ConfigureAwait(false))
            {
                throw new OpeningAlreadyMintedException(openingId, error);
            }

            throw;
        }
    }

    /// <summary>Takes the next numbers of a card, and returns its run as it then stands.</summary>
    private async Task<StoredPrintRun> TakeAsync(CardDefinition card, int count, CancellationToken cancellationToken)
    {
        var size = (long?)card.PrintRun!.Value.Size;
        var runs = _context.Set<StoredPrintRun>().AsNoTracking();

        // A renamed card carries on under the id it started with. Starting again would issue every
        // number a second time.
        var ids = card.PreviousIds.Select(id => id.Value).Prepend(card.Id.Value).ToList();
        var known = await runs.Where(row => ids.Contains(row.CardId)).ToListAsync(cancellationToken).ConfigureAwait(false);

        if (known.Count > 1)
        {
            throw new InvalidOperationException(
                $"Card '{card.Id}' has numbers issued under more than one id: " +
                $"{string.Join(", ", known.Select(row => $"'{row.CardId}'"))}. Two copies would share a number.");
        }

        var key = card.Id.Value;

        if (known.Count == 1)
        {
            key = known[0].CardId;
            Check(known[0]);
        }
        else
        {
            var fresh = new StoredPrintRun
            {
                CardId = key,
                Size = size,
                Issued = 0,
                ShuffleKey = _order == NumberOrder.Shuffled && size is not null ? NumberShuffle.NewKey() : null,
            };

            await CreateAsync(fresh, cancellationToken).ConfigureAwait(false);
        }

        // One statement that both checks and takes. The database holds the row until the commit, so
        // a second player waits here and then sees what the first one left. The row is known to
        // exist and is never deleted, so matching nothing can only mean sold out.
        var taken = await _context.Set<StoredPrintRun>()
            .Where(row => row.CardId == key && (row.Size == null || row.Issued + count <= row.Size))
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.Issued, row => row.Issued + count), cancellationToken)
            .ConfigureAwait(false);

        if (taken == 0)
        {
            throw new PrintRunSoldOutException(card.Id, card.PrintRun!.Value.Size ?? 0);
        }

        var run = await runs.SingleAsync(row => row.CardId == key, cancellationToken).ConfigureAwait(false);
        Check(run);
        return run;

        void Check(StoredPrintRun stored)
        {
            if (!ids.Contains(stored.CardId, StringComparer.Ordinal))
            {
                RequireExact(card.Id.Value, stored.CardId);
            }

            if (stored.Size != size)
            {
                throw new InvalidOperationException(
                    $"Card '{card.Id}' is {card.PrintRun} in this content, but its first copy was issued when it was " +
                    $"{(stored.Size is { } was ? $"limited to {was}" : "unlimited")}. A print run cannot change once copies exist.");
            }
        }
    }

    private async Task CreateAsync(StoredPrintRun run, CancellationToken cancellationToken)
    {
        try
        {
            await InsertAsync([run], cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException error) when (!WasCancelledByTheDatabase(error) && BrokeAConstraint(error))
        {
            // Someone else issued the first copy in the meantime. Their row is as good as this one.
        }
    }

    private async Task InsertAsync(IReadOnlyList<object> rows, CancellationToken cancellationToken)
    {
        try
        {
            _context.AddRange(rows);
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Never left tracked, so the context can be used again whatever happened.
            for (var i = rows.Count - 1; i >= 0; i--)
            {
                _context.Entry(rows[i]).State = EntityState.Detached;
            }
        }
    }

    private async Task<List<MintedCopy>> ReadAsync(IQueryable<StoredCopy> copies, CancellationToken cancellationToken)
    {
        var rows = await copies.AsNoTracking()
            .Join(_context.Set<StoredPrintRun>(), copy => copy.CardId, run => run.CardId, (copy, run) => new { Copy = copy, run.Size })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return rows.Select(row => ToCopy(row.Copy, row.Size)).ToList();
    }

    private MintedCopy ToCopy(StoredCopy row, long? size)
    {
        var id = new CardId(row.CardId);

        return new MintedCopy(
            _catalogue.TryGetCard(id, out var card) ? card.Id : id,
            checked((uint)row.Number),
            checked((uint?)size),
            row.PlayerId,
            row.OpeningId,
            row.Position);
    }

    /// <summary>
    /// SQLSTATE class 40 is "transaction rollback", as in a deadlock. All but 40003, which means the
    /// database does not know what happened.
    /// </summary>
    private static bool WasCancelledByTheDatabase(Exception error) =>
        SqlState(error) is { } state && state.StartsWith("40", StringComparison.Ordinal) && state != "40003";

    /// <summary>SQLSTATE class 23 is "integrity constraint violation". SQLite reports no state.</summary>
    private static bool BrokeAConstraint(Exception error) =>
        SqlState(error)?.StartsWith("23", StringComparison.Ordinal) ?? false;

    // A failed save arrives wrapped, and a failed update or query does not.
    private static string? SqlState(Exception error) => ((error as DbException) ?? (error.InnerException as DbException))?.SqlState;

    private static void RequireExact(string asked, string answered)
    {
        if (!string.Equals(asked, answered, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Asked for '{asked}', the database answered with '{answered}'. It does not compare ids exactly. Pass an " +
                $"exact collation to {nameof(FortuitousMintingModelBuilderExtensions.AddFortuitousMinting)}.");
        }
    }

    private static void RequireId(string text, string what, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text, parameter);

        if (text.Length > FortuitousStorageModelBuilderExtensions.MaximumKeyLength)
        {
            throw new ArgumentException(
                $"{what} '{text}' is {text.Length} characters long. " +
                $"The most that can be stored is {FortuitousStorageModelBuilderExtensions.MaximumKeyLength}.",
                parameter);
        }
    }
}
