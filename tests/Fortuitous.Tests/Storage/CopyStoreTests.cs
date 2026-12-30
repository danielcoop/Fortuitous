using System.Data.Common;
using Fortuitous.Cards;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Scenarios;
using Fortuitous.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fortuitous.Tests.Storage;

/// <summary>
/// Numbering copies, against a real database. What matters is that no number is issued twice, a run
/// never exceeds its size, and a refused opening leaves nothing behind. SQLite unless
/// <see cref="TestDatabase"/> is told otherwise; CI runs all of this on PostgreSQL and MySQL too.
/// </summary>
public sealed class CopyStoreTests : IDisposable
{
    private static readonly PrintRun Three = PrintRun.Limited(3);

    private readonly TestDatabase _database = new();

    public CopyStoreTests()
    {
        using var context = NewContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        using (var context = NewContext())
        {
            context.Database.EnsureDeleted();
        }

        _database.Dispose();
    }

    /// <remarks>
    /// The reason this class exists. Every request saves its player and takes a number, all at once,
    /// for far fewer copies than there are players. SQLite has a single connection here, so it takes
    /// them one at a time.
    /// </remarks>
    [Theory]
    [InlineData(NumberOrder.Ascending)]
    [InlineData(NumberOrder.Shuffled)]
    public async Task Many_players_at_once_never_share_a_number_or_exceed_the_run(NumberOrder order)
    {
        const int size = 20;
        var content = new Content(PrintRun.Limited(size));

        async Task<bool> Request(int player)
        {
            while (true)
            {
                try
                {
                    await Open(content, $"opening-{player}", $"player-{player}", order: order);
                    return true;
                }
                catch (PlayerConflictException)
                {
                    // Start again.
                }
                catch (PrintRunSoldOutException)
                {
                    return false;
                }
            }
        }

        var requests = Enumerable.Range(0, 50).ToList();
        var granted = new List<bool>();

        if (TestDatabase.IsServer)
        {
            granted.AddRange(await Task.WhenAll(requests.Select(player => Task.Run(() => Request(player)))));
        }
        else
        {
            foreach (var player in requests)
            {
                granted.Add(await Request(player));
            }
        }

        Assert.Equal(size, granted.Count(won => won));

        await using var context = NewContext();
        var numbers = new CopyStore(context, content.Catalogue);
        var store = new PlayerStore(context, content.Catalogue);
        var issued = new List<uint>();

        foreach (var player in requests)
        {
            var copies = await numbers.FindPlayerCopiesAsync($"player-{player}");
            var owned = (await store.LoadAsync($"player-{player}")).Cards.Sum(card => card.Value);

            // The card and its number came together, or neither did.
            Assert.Equal(granted[player] ? 1 : 0, copies.Count);
            Assert.Equal(copies.Count, owned);
            issued.AddRange(copies.Select(copy => copy.Number));
        }

        Assert.Equal(Enumerable.Range(1, size).Select(number => (uint)number), issued.Order());
    }

    /// <remarks>Half of them hold the two cards in the opposite order, which would deadlock if it were followed.</remarks>
    [Fact]
    public async Task Openings_holding_the_same_two_cards_do_not_block_each_other()
    {
        var content = new Content(PrintRun.Unlimited, silver: PrintRun.Unlimited);
        await Mint(content, "first", "ada", content.OpenBoth(goldFirst: true));

        // No retries: a conflict fails the test.
        var requests = Enumerable.Range(0, TestDatabase.IsServer ? 20 : 0).Select(index => Task.Run(() =>
            Mint(content, $"opening-{index}", "ada", content.OpenBoth(goldFirst: index % 2 == 0))));
        await Task.WhenAll(requests);

        var last = await Mint(content, "last", "ada", content.OpenBoth(goldFirst: false));
        Assert.Equal(new[] { "silver", "gold" }, last.Select(copy => copy.Card.Value));
        Assert.All(last, copy => Assert.Equal(TestDatabase.IsServer ? 22u : 2u, copy.Number));
    }

    [Fact]
    public async Task Numbers_start_at_one_and_go_up_in_slot_order()
    {
        var content = new Content(Three);

        var first = await Open(content, "one", "ada", cards: 2);
        var second = await Open(content, "two", "grace");

        Assert.Equal(new[] { "gold #1 of 3", "gold #2 of 3" }, first.Select(copy => copy.ToString()));
        Assert.Equal(new[] { 0, 1 }, first.Select(copy => copy.Position));

        var copy = Assert.Single(second);
        Assert.Equal(("gold", 3u, 3u, "grace", "two", 0), (copy.Card.Value, copy.Number, copy.RunSize, copy.PlayerId, copy.OpeningId, copy.Position));
    }

    [Fact]
    public async Task A_shuffled_run_issues_every_number_once_in_another_order()
    {
        var content = new Content(PrintRun.Limited(30));
        var numbers = new List<int>();

        for (var i = 0; i < 6; i++)
        {
            numbers.AddRange((await Open(content, $"opening-{i}", "ada", cards: 5, order: NumberOrder.Shuffled)).Select(copy => (int)copy.Number));
        }

        // The key is random. In order by chance is one in 30!, so never.
        Assert.NotEqual(Enumerable.Range(1, 30), numbers);
        Assert.Equal(Enumerable.Range(1, 30), numbers.Order());
        await Assert.ThrowsAsync<PrintRunSoldOutException>(() => Open(content, "last", "ada", order: NumberOrder.Shuffled));
    }

    /// <remarks>Switching part-way would hand out numbers that are already taken.</remarks>
    [Theory]
    [InlineData(NumberOrder.Ascending, NumberOrder.Shuffled)]
    [InlineData(NumberOrder.Shuffled, NumberOrder.Ascending)]
    public async Task A_run_keeps_the_order_it_started_with(NumberOrder first, NumberOrder then)
    {
        var content = new Content(PrintRun.Limited(30));
        var numbers = (await Open(content, "one", "ada", cards: 10, order: first))
            .Concat(await Open(content, "two", "ada", cards: 20, order: then))
            .Select(copy => (int)copy.Number)
            .ToList();

        Assert.Equal(first == NumberOrder.Ascending, numbers.SequenceEqual(Enumerable.Range(1, 30)));
        Assert.Equal(Enumerable.Range(1, 30), numbers.Order());
    }

    [Fact]
    public async Task An_unlimited_run_has_no_order_to_shuffle()
    {
        var copies = await Open(new Content(PrintRun.Unlimited), "one", "ada", cards: 3, order: NumberOrder.Shuffled);

        Assert.Equal(new[] { 1u, 2u, 3u }, copies.Select(copy => copy.Number));
    }

    [Fact]
    public void An_unknown_order_is_refused()
    {
        using var context = NewContext();

        Assert.Throws<ArgumentOutOfRangeException>(() => new CopyStore(context, new Content(Three).Catalogue, (NumberOrder)7));
    }

    [Fact]
    public async Task An_unlimited_run_is_numbered_without_a_size()
    {
        var copy = Assert.Single(await Open(new Content(PrintRun.Unlimited), "one", "ada"));

        Assert.Null(copy.RunSize);
        Assert.Equal("gold #1", copy.ToString());
    }

    [Fact]
    public async Task A_card_without_a_print_run_gets_no_number()
    {
        var content = new Content(null);

        Assert.Empty(await Open(content, "one", "ada"));

        await using var context = NewContext();
        var numbers = new CopyStore(context, content.Catalogue);
        Assert.Empty(await numbers.FindPlayerCopiesAsync("ada"));

        // Seen, and held nothing: different from never seen.
        Assert.Empty((await numbers.FindOpeningAsync("one"))!);
        Assert.Null(await numbers.FindOpeningAsync("two"));
    }

    [Fact]
    public async Task A_sold_out_card_refuses_the_whole_opening()
    {
        var content = new Content(Three);
        await Open(content, "one", "ada", cards: 2);

        // One is left and this opening needs two.
        var error = await Assert.ThrowsAsync<PrintRunSoldOutException>(() => Open(content, "two", "grace", cards: 2));
        Assert.Equal(("gold", 3u), (error.Card.Value, error.RunSize));
        Assert.Empty(await Owned(content, "grace"));

        // Nothing was used up, neither the last number nor the opening id.
        Assert.Equal(3u, Assert.Single(await Open(content, "two", "grace")).Number);
    }

    [Fact]
    public async Task A_rolled_back_opening_leaves_no_gap()
    {
        var content = new Content(Three);

        await using (var context = NewContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await new CopyStore(context, content.Catalogue).MintAsync("one", "ada", content.Open());
        }

        Assert.Equal(1u, Assert.Single(await Open(content, "one", "ada")).Number);
    }

    [Fact]
    public async Task The_same_opening_twice_grants_once()
    {
        var content = new Content(Three);
        await using (var context = NewContext())
        {
            context.Add(new Wallet { Id = 1, Coins = 10 });
            await context.SaveChangesAsync();
        }

        await Open(content, "one", "ada", charge: true);
        var error = await Assert.ThrowsAsync<OpeningAlreadyMintedException>(() => Open(content, "one", "ada", charge: true));

        Assert.Equal("one", error.OpeningId);
        Assert.Equal(new[] { ("gold", 1) }, await Owned(content, "ada"));

        await using var after = NewContext();
        Assert.Equal(9, (await after.Wallets.SingleAsync()).Coins);
        Assert.Equal("gold #1 of 3", Assert.Single((await new CopyStore(after, content.Catalogue).FindOpeningAsync("one"))!).ToString());
    }

    /// <remarks>Without a numbered card there is no copy to notice, only the opening itself.</remarks>
    [Fact]
    public async Task The_same_opening_twice_is_refused_even_with_nothing_to_number()
    {
        var content = new Content(null);
        await Open(content, "one", "ada");

        await Assert.ThrowsAsync<OpeningAlreadyMintedException>(() => Open(content, "one", "ada"));
        Assert.Equal(new[] { ("gold", 1) }, await Owned(content, "ada"));
    }

    [Fact]
    public async Task The_same_opening_sent_many_times_at_once_is_granted_once()
    {
        var content = new Content(PrintRun.Unlimited);
        var granted = 0;

        await Each(TestDatabase.IsServer ? 10 : 3, async _ =>
        {
            try
            {
                await Open(content, "one", "ada");
                Interlocked.Increment(ref granted);
            }
            catch (OpeningAlreadyMintedException)
            {
                // The others.
            }
        });

        Assert.Equal(1, granted);
        Assert.Equal(new[] { ("gold", 1) }, await Owned(content, "ada"));
    }

    [Fact]
    public async Task A_renamed_card_carries_on_from_the_last_number()
    {
        await Open(new Content(Three), "one", "ada", cards: 2);

        var renamed = new Content(Three, goldId: "gold-v2", previousId: "gold");
        var copy = Assert.Single(await Open(renamed, "two", "grace"));
        Assert.Equal("gold-v2 #3 of 3", copy.ToString());

        // Earlier copies are reported under the new id too.
        await using var context = NewContext();
        var copies = await new CopyStore(context, renamed.Catalogue).FindPlayerCopiesAsync("ada");
        Assert.Equal(new[] { "gold-v2 #1 of 3", "gold-v2 #2 of 3" }, copies.Select(each => each.ToString()));

        await Assert.ThrowsAsync<PrintRunSoldOutException>(() => Open(renamed, "three", "ada"));
    }

    [Fact]
    public async Task Numbers_issued_under_two_ids_of_one_card_are_refused()
    {
        await Open(new Content(Three), "one", "ada");
        await Open(new Content(Three, goldId: "gold-v2"), "two", "ada");

        var merged = new Content(Three, goldId: "gold-v2", previousId: "gold");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Open(merged, "three", "ada"));

        Assert.Contains("more than one id", error.Message);
    }

    [Theory]
    [InlineData(5000u)]
    [InlineData(2u)]
    [InlineData(0u)] // Unlimited.
    public async Task A_print_run_cannot_change_once_copies_exist(uint newSize)
    {
        await Open(new Content(Three), "one", "ada");
        var changed = new Content(newSize == 0 ? PrintRun.Unlimited : PrintRun.Limited(newSize));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Open(changed, "two", "ada"));

        Assert.Contains("limited to 3", error.Message);
        Assert.Equal(2u, Assert.Single(await Open(new Content(Three), "two", "ada")).Number);
    }

    [Fact]
    public async Task Taking_the_print_run_away_stops_new_numbers_and_keeps_the_old_ones()
    {
        await Open(new Content(Three), "one", "ada");
        var ordinary = new Content(null);

        Assert.Empty(await Open(ordinary, "two", "ada"));

        await using var context = NewContext();
        Assert.Equal("gold #1 of 3", Assert.Single(await new CopyStore(context, ordinary.Catalogue).FindPlayerCopiesAsync("ada")).ToString());
    }

    [Fact]
    public async Task Copies_of_a_card_removed_from_content_are_kept()
    {
        await Open(new Content(Three), "one", "ada");

        await using var context = NewContext();
        var other = new Content(null, goldId: "something-else");
        Assert.Equal("gold #1 of 3", Assert.Single(await new CopyStore(context, other.Catalogue).FindPlayerCopiesAsync("ada")).ToString());
    }

    [Fact]
    public async Task Ids_that_differ_only_by_case_are_different()
    {
        await Open(new Content(Three), "one", "ada");

        Assert.Equal(1u, Assert.Single(await Open(new Content(Three, goldId: "GOLD"), "ONE", "Ada")).Number);

        await using var context = NewContext();
        Assert.Equal("gold", Assert.Single(await new CopyStore(context, new Content(Three).Catalogue).FindPlayerCopiesAsync("ada")).Card.Value);
    }

    [Fact]
    public async Task A_database_that_ignores_case_is_refused_rather_than_trusted()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = new CaseBlindContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();

        var content = new Content(Three);
        var numbers = new CopyStore(context, content.Catalogue);

        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            await numbers.MintAsync("one", "ada", content.Open());
            await transaction.CommitAsync();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => numbers.FindPlayerCopiesAsync("Ada"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => numbers.FindOpeningAsync("ONE"));

        var shouting = new Content(Three, goldId: "GOLD");
        await using var second = await context.Database.BeginTransactionAsync();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new CopyStore(context, shouting.Catalogue).MintAsync("two", "ada", shouting.Open()));
        Assert.Contains("collation", error.Message);
    }

    [Fact]
    public async Task Minting_outside_a_transaction_is_refused()
    {
        var content = new Content(Three);
        await using var context = NewContext();
        var numbers = new CopyStore(context, content.Catalogue);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => numbers.MintAsync("one", "ada", content.Open()));

        Assert.Contains("transaction", error.Message);
        Assert.Null(await numbers.FindOpeningAsync("one"));
    }

    [Fact]
    public async Task A_failure_of_the_callers_own_is_not_reported_as_a_repeat()
    {
        await using (var first = NewContext())
        {
            first.Add(new Wallet { Id = 1, Coins = 10 });
            await first.SaveChangesAsync();
        }

        var content = new Content(Three);
        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        context.Add(new Wallet { Id = 1, Coins = 99 });

        await Assert.ThrowsAsync<DbUpdateException>(() => new CopyStore(context, content.Catalogue).MintAsync("one", "ada", content.Open()));
    }

    /// <remarks>40003 is "completion unknown", so it must not be reported as safe to try again.</remarks>
    [Theory]
    [InlineData("40001", true)]
    [InlineData("40P01", true)]
    [InlineData("40003", false)]
    [InlineData("08006", false)]
    public async Task A_transaction_the_database_cancelled_is_a_conflict(string sqlState, bool isConflict)
    {
        var options = new DbContextOptionsBuilder(_database.Options).AddInterceptors(new FailingSave(sqlState)).Options;
        var content = new Content(Three);
        await using var context = new GameContext(options);
        await using var transaction = await context.Database.BeginTransactionAsync();

        var error = await Record.ExceptionAsync(() => new CopyStore(context, content.Catalogue).MintAsync("one", "ada", content.Open()));

        if (isConflict)
        {
            Assert.Equal("ada", Assert.IsType<PlayerConflictException>(error).PlayerId);
        }
        else
        {
            Assert.IsType<DbUpdateException>(error);
        }

        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Text_that_cannot_be_stored_is_refused_by_name()
    {
        var tooLong = new string('x', 129);
        var content = new Content(Three);

        await Assert.ThrowsAsync<ArgumentException>(() => Mint(content, " ", "ada"));
        Assert.Contains("Opening id", (await Assert.ThrowsAsync<ArgumentException>(() => Mint(content, tooLong, "ada"))).Message);
        Assert.Contains("Player id", (await Assert.ThrowsAsync<ArgumentException>(() => Mint(content, "one", tooLong))).Message);
        Assert.Contains("Card id", (await Assert.ThrowsAsync<ArgumentException>(() => Mint(new Content(Three, goldId: tooLong), "one", "ada"))).Message);
    }

    [Fact]
    public void A_context_without_the_tables_says_what_to_call()
    {
        using var context = new BareContext(_database.Options);

        var error = Assert.Throws<InvalidOperationException>(() => new CopyStore(context, new Content(Three).Catalogue));

        Assert.Contains("AddFortuitousMinting", error.Message);
    }

    private static async Task Each(int count, Func<int, Task> request)
    {
        async Task UntilLetIn(int index)
        {
            while (true)
            {
                try
                {
                    await request(index);
                    return;
                }
                catch (PlayerConflictException)
                {
                    // Start again.
                }
            }
        }

        if (TestDatabase.IsServer)
        {
            await Task.WhenAll(Enumerable.Range(0, count).Select(index => Task.Run(() => UntilLetIn(index))));
            return;
        }

        for (var index = 0; index < count; index++)
        {
            await UntilLetIn(index);
        }
    }

    /// <summary>One request, as a game would write it.</summary>
    private async Task<IReadOnlyList<MintedCopy>> Open(
        Content content, string openingId, string playerId, int cards = 1, bool charge = false, NumberOrder order = NumberOrder.Ascending)
    {
        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var store = new PlayerStore(context, content.Catalogue);

        if (charge)
        {
            (await context.Wallets.SingleAsync()).Coins--;
        }

        var player = await store.LoadAsync(playerId);
        var result = content.Open(cards);
        await store.SaveAsync(player.Apply(result));
        var copies = await new CopyStore(context, content.Catalogue, order).MintAsync(openingId, playerId, result);

        await transaction.CommitAsync();
        return copies;
    }

    private async Task<IReadOnlyList<MintedCopy>> Mint(Content content, string openingId, string playerId, OpeningResult? result = null)
    {
        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var copies = await new CopyStore(context, content.Catalogue).MintAsync(openingId, playerId, result ?? content.Open());
        await transaction.CommitAsync();
        return copies;
    }

    private async Task<(string, int)[]> Owned(Content content, string playerId)
    {
        await using var context = NewContext();
        var player = await new PlayerStore(context, content.Catalogue).LoadAsync(playerId);
        return player.Cards.Select(card => (card.Key.Value, card.Value)).ToArray();
    }

    private GameContext NewContext() => new(_database.Options);

    /// <summary>Two cards, and packs that hold exactly the ones asked for.</summary>
    private sealed class Content
    {
        private readonly CardId _gold;

        internal Content(PrintRun? gold, string goldId = "gold", string? previousId = null, PrintRun? silver = null)
        {
            _gold = new CardId(goldId);
            var previous = previousId is null ? null : new[] { new CardId(previousId) };
            var rare = new Rarity("rare");

            Catalogue = new CatalogueBuilder()
                .WithRarityLadder("common", "rare")
                .AddSet("base", "Base", set =>
                {
                    _ = gold is { } run
                        ? set.AddCard(_gold, "Gold", rare, run, previousIds: previous)
                        : set.AddCard(_gold, "Gold", rare, previousIds: previous);
                    _ = silver is { } other
                        ? set.AddCard(new CardId("silver"), "Silver", new Rarity("common"), other)
                        : set.AddCard(new CardId("silver"), "Silver", new Rarity("common"));
                })
                .Build();
        }

        internal Catalogue Catalogue { get; }

        internal OpeningResult Open(int cards = 1) => Open(Enumerable.Repeat("rare", cards));

        internal OpeningResult OpenBoth(bool goldFirst) =>
            Open(goldFirst ? new[] { "rare", "common" } : new[] { "common", "rare" });

        private OpeningResult Open(IEnumerable<string> rarities)
        {
            var builder = new PackDefinitionBuilder(Catalogue, "Pack");
            var pools = new[] { "rare", "common" }.ToDictionary(name => name, name => builder.Pool(name, CardFilter.Any.Rarity(new Rarity(name))));
            var slot = 0;

            foreach (var rarity in rarities)
            {
                builder.AddSlot($"slot {slot++}", pools[rarity]);
            }

            return PackOpener.Open(builder.Build(), OpeningContext.Empty, RandomSources.AlwaysLowest);
        }
    }

    private sealed class GameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Wallet> Wallets => Set<Wallet>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder
            .AddFortuitousStorage(TestDatabase.ExactCollation)
            .AddFortuitousMinting(TestDatabase.ExactCollation);
    }

    private sealed class CaseBlindContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddFortuitousMinting("NOCASE");
    }

    private sealed class BareContext(DbContextOptions options) : DbContext(options);

    private sealed class FailingSave(string sqlState) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.HasChanges()
                ? throw new DbUpdateException("The save failed.", new DatabaseError(sqlState))
                : ValueTask.FromResult(result);
    }

    private sealed class DatabaseError(string sqlState) : DbException
    {
        public override string SqlState => sqlState;
    }

    private sealed class Wallet
    {
        public int Id { get; set; }

        public int Coins { get; set; }
    }
}
