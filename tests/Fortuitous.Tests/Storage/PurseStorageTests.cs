using Fortuitous.Cards;
using Fortuitous.Economy;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Scenarios;
using Fortuitous.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Fortuitous.Tests.Storage;

/// <summary>
/// Paying for packs against a real database, and one opening id used for both saving and numbering.
/// What matters is that nothing is spent twice, and a refused opening costs nothing. SQLite unless
/// <see cref="TestDatabase"/> is told otherwise.
/// </summary>
public sealed class PurseStorageTests : IDisposable
{
    private static readonly CurrencyId Coins = new("coins");
    private static readonly CurrencyId Gems = new("gems");
    private static readonly FreePackId Daily = new("daily");
    private static readonly DateTimeOffset Noon = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero).AddTicks(1234567);

    // One card, limited to two copies, so that the third opening is refused.
    private static readonly Catalogue Limited = Catalogue(PrintRun.Limited(2));
    private static readonly Catalogue Ordinary = Catalogue(null);
    private static readonly PackDefinition Pack = Booster(Ordinary);
    private static readonly PackDefinition LimitedPack = Booster(Limited);

    private static readonly PriceList Prices = new PriceListBuilder()
        .FreePacks(Daily, FreePackRule.Every(TimeSpan.FromHours(12), holdUpTo: 2))
        .Pack(Pack, pack => pack.Free(Daily).Price(Coins, 100).Bundle(10, Coins, 900))
        .Build();

    private readonly TestDatabase _database = new();

    public PurseStorageTests()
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

    [Fact]
    public async Task A_purse_survives_a_round_trip()
    {
        await Change(purse => purse.Add(Coins, 250).Add(Gems, 7).Pay(Prices, Pack, Noon));

        var purse = (await Load()).Purse;
        Assert.Equal("250 coins, 7 gems", purse.ToString());

        // To the tick: a database that rounded it would move the timer.
        Assert.Equal((1u, Noon), (Assert.Single(purse.FreePacks).Count, purse.FreePacks[0].AsOf));
    }

    [Fact]
    public async Task Balances_change_and_go_when_they_reach_zero()
    {
        await Change(purse => purse.Add(Coins, 250).Add(Gems, 7));
        await Change(purse => purse.Spend(Coins, 50).Spend(Gems, 7).Pay(Prices, Pack, Noon));
        await Change(purse => purse.Pay(Prices, Pack, Noon));

        var player = await Load();
        Assert.Equal("200 coins", player.Purse.ToString());
        Assert.Equal(0u, Assert.Single(player.Purse.FreePacks).Count);

        await using var context = NewContext();
        Assert.Equal(1, await context.Database.SqlQueryRaw<int>(TestDatabase.CountSql("FortuitousBalances")).SingleAsync());
    }

    [Fact]
    public async Task The_snapshot_a_save_returns_can_be_saved_again()
    {
        await using var context = NewContext();
        var store = new PlayerStore(context, Ordinary);

        var player = await store.SaveAsync((await store.LoadAsync("ada")).WithPurse(Purse.Empty.Add(Coins, 300)));
        player = await store.SaveAsync(player.Pay(Prices, Pack, Noon).Pay(Prices, Pack, Noon).Pay(Prices, Pack, Noon, Coins));
        await store.SaveAsync(player.Pay(Prices, Pack, Noon, Coins));

        Assert.Equal("100 coins", (await Load()).Purse.ToString());
    }

    /// <remarks>
    /// The purse shares the player's version, so two requests cannot spend the same money. SQLite
    /// has one connection here, so it takes them one at a time.
    /// </remarks>
    [Fact]
    public async Task Many_requests_at_once_open_only_what_the_player_can_afford()
    {
        // Three to buy, after two free. The change is written once for each, so the history adds up too.
        await Change(purse => purse.Add(Coins, 399));

        var opened = await Together(30, async index =>
        {
            await using var context = NewContext();
            var store = new PlayerStore(context, Ordinary);

            try
            {
                var player = (await store.LoadAsync("ada")).Pay(Prices, Pack, Noon, Coins);
                await store.SaveAsync(player.Apply(PackOpener.Open(Pack, player.CreateContext(), RandomSources.AlwaysLowest)), $"opening-{index}");
                return true;
            }
            catch (InsufficientFundsException)
            {
                return false;
            }
        });

        Assert.Equal(5, opened);
        var saved = await Load();
        Assert.Equal("99 coins", saved.Purse.ToString());
        Assert.Equal(new long[] { 99, 199, 299, 0, 1, 399 }, (await History()).Select(entry => entry.Balance));
        Assert.Equal(5, Assert.Single(saved.Cards).Value);
    }

    [Fact]
    public async Task The_same_opening_twice_is_charged_and_granted_once()
    {
        await Change(purse => purse.Add(Coins, 500).WithFreePacks(new FreePackSupply(Daily, 0, Noon)));

        await Buy("one");
        var error = await Assert.ThrowsAsync<OpeningAlreadySavedException>(() => Buy("one"));

        Assert.Equal("one", error.OpeningId);
        var player = await Load();
        Assert.Equal("400 coins", player.Purse.ToString());
        Assert.Equal(1, Assert.Single(player.Cards).Value);

        // Refused, so nothing is written about it either.
        Assert.Equal(2, (await History()).Count);

        await Buy("two");
        Assert.Equal("300 coins", (await Load()).Purse.ToString());
    }

    /// <remarks>
    /// The money is gone by the time a request is sent again, so paying first would answer "not
    /// enough" to a player whose pack is already open.
    /// </remarks>
    [Fact]
    public async Task A_finished_opening_can_be_recognised_before_paying()
    {
        await Change(purse => purse.Add(Coins, 100).WithFreePacks(new FreePackSupply(Daily, 0, Noon)));

        await using var context = NewContext();
        var store = new PlayerStore(context, Ordinary);
        Assert.False(await store.WasSavedAsync("one"));

        await Buy("one");

        Assert.True(await store.WasSavedAsync("one"));
        Assert.False(await store.WasSavedAsync("ONE"));
        await Assert.ThrowsAsync<InsufficientFundsException>(() => Buy("one"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_same_opening_sent_many_times_at_once_is_charged_once(bool inTransaction)
    {
        await Change(purse => purse.Add(Coins, 500).WithFreePacks(new FreePackSupply(Daily, 0, Noon)));

        var opened = await Together(10, async _ =>
        {
            try
            {
                await Buy("one", inTransaction);
                return true;
            }
            catch (OpeningAlreadySavedException)
            {
                return false;
            }
        });

        Assert.Equal(1, opened);
        Assert.Equal("400 coins", (await Load()).Purse.ToString());
    }

    [Fact]
    public async Task One_opening_can_be_saved_and_then_numbered_under_the_same_id()
    {
        Assert.Equal("gold #1 of 2", Assert.Single(await SaveAndNumber("one", "ada")).ToString());

        // Sent again, saving is what notices.
        await Assert.ThrowsAsync<OpeningAlreadySavedException>(() => SaveAndNumber("one", "ada"));

        // And numbering alone still notices, as it did before saving took ids.
        await Assert.ThrowsAsync<OpeningAlreadyMintedException>(() => Number("one", "ada"));
        await Number("two", "ada");
        await Assert.ThrowsAsync<OpeningAlreadyMintedException>(() => Number("two", "ada"));
    }

    [Fact]
    public async Task Numbering_someone_elses_saved_opening_is_refused()
    {
        await using (var context = NewContext())
        {
            var store = new PlayerStore(context, Limited);
            await store.SaveAsync(await store.LoadAsync("ada"), "one");
        }

        await Assert.ThrowsAsync<OpeningAlreadyMintedException>(() => Number("one", "grace"));

        // Its owner still can, even in a later transaction.
        Assert.Single(await Number("one", "ada"));
    }

    [Fact]
    public async Task Many_players_saving_and_numbering_at_once_do_not_fail()
    {
        var content = Catalogue(PrintRun.Unlimited);

        Assert.Equal(20, await Together(20, async index =>
        {
            await SaveAndNumber($"opening-{index}", $"player-{index}", content);
            return true;
        }));
    }

    [Fact]
    public async Task A_sold_out_pack_costs_nothing()
    {
        await SaveAndNumber("one", "grace");
        await SaveAndNumber("two", "grace");
        await Change(purse => purse.Add(Coins, 150).WithFreePacks(new FreePackSupply(Daily, 1, Noon)));

        await using (var context = NewContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var store = new PlayerStore(context, Limited);
            var player = (await store.LoadAsync("ada")).Pay(Prices, Pack, Noon).Pay(Prices, Pack, Noon, Coins);
            var result = PackOpener.Open(LimitedPack, player.CreateContext(), RandomSources.AlwaysLowest);

            await store.SaveAsync(player.Apply(result), "three");
            await Assert.ThrowsAsync<PrintRunSoldOutException>(() => new CopyStore(context, Limited).MintAsync("three", "ada", result));
        }

        Assert.Equal("+150 coins, 150 left", Assert.Single(await History()).ToString());
        var purse = (await Load()).Purse;
        Assert.Equal("150 coins", purse.ToString());
        Assert.Equal((1u, Noon), (Assert.Single(purse.FreePacks).Count, purse.FreePacks[0].AsOf));
    }

    [Fact]
    public async Task The_history_says_what_changed_and_why()
    {
        var clock = new FixedClock(Noon.AddHours(3));

        await using (var context = NewContext())
        {
            var store = new PlayerStore(context, Ordinary, clock);
            var player = await store.LoadAsync("ada");

            // Two steps in one save are two lines, though the balance is written once.
            player = player.WithPurse(player.Purse.Add(Coins, 1000).Add(Gems, 5), "purchase 81").Pay(Prices, Pack, Noon);
            player = player.PayForBundle(Prices, Pack, 10, Coins);
            player = await store.SaveAsync(player, "one");

            // A gift of free packs is not a use of them, and a spent-out currency still has a line.
            player = player.WithPurse(player.Purse.WithFreePacks(new FreePackSupply(Daily, 0, Noon)));
            await store.SaveAsync(player.Pay(Prices, Pack, Noon, Coins));
        }

        var history = await History();

        Assert.Equal(
            new[]
            {
                "-100 coins, 0 left: Booster",
                "-900 coins, 100 left: 10 x Booster",
                "-1 free pack 'daily', 1 left: Booster",
                "+5 gems, 5 left: purchase 81",
                "+1000 coins, 1000 left: purchase 81",
            },
            history.Select(entry => entry.ToString()));

        Assert.Equal(new[] { null, "one", "one", "one", "one" }, history.Select(entry => entry.OpeningId));
        Assert.All(history, entry => Assert.Equal(Noon.AddHours(3), entry.At));
        Assert.Equal((null, Daily), (history[2].Currency, history[2].FreePack));
        Assert.Equal((Coins, null, -900L, "10 x Booster"), (history[1].Currency, history[1].FreePack, history[1].Change, history[1].Reason));

        await using var reading = NewContext();
        var reader = new PlayerStore(reading, Ordinary);
        Assert.Equal(new[] { history[1].ToString(), history[2].ToString() }, (await reader.FindPurseHistoryAsync("ada", take: 2, skip: 1)).Select(entry => entry.ToString()));
        Assert.Empty(await reader.FindPurseHistoryAsync("grace"));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => reader.FindPurseHistoryAsync("ada", take: -1));
    }

    /// <remarks>
    /// Six hours later a free pack has come back by itself. The line still says one was used, not that
    /// the count did not move.
    /// </remarks>
    [Fact]
    public async Task Using_a_free_pack_is_recorded_as_one_whatever_came_back_since()
    {
        await Change(purse => purse.WithFreePacks(new FreePackSupply(Daily, 0, Noon)));

        await using (var context = NewContext())
        {
            var store = new PlayerStore(context, Ordinary);
            await store.SaveAsync((await store.LoadAsync("ada")).Pay(Prices, Pack, Noon.AddHours(24)));
        }

        Assert.Equal("-1 free pack 'daily', 1 left: Booster", Assert.Single(await History()).ToString());
    }

    [Fact]
    public async Task Without_the_history_table_a_purse_is_saved_as_before()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = new NoHistoryContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();
        var store = new PlayerStore(context, Ordinary);

        var player = await store.LoadAsync("ada");
        await store.SaveAsync(player.WithPurse(player.Purse.Add(Coins, 5), "gift"));

        Assert.Equal("5 coins", (await store.LoadAsync("ada")).Purse.ToString());
        Assert.Contains("keepHistory", (await Assert.ThrowsAsync<InvalidOperationException>(() => store.FindPurseHistoryAsync("ada"))).Message);
    }

    [Fact]
    public async Task Without_the_tables_a_purse_is_empty_and_a_changed_one_is_refused()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = new PlainContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();
        var store = new PlayerStore(context, Ordinary);

        var player = await store.SaveAsync(await store.LoadAsync("ada"));
        Assert.Equal("empty", player.Purse.ToString());

        var paid = await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(player.WithPurse(player.Purse.Add(Coins, 1))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.WasSavedAsync("one"));
        var named = await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(player, "one"));

        Assert.Contains("AddFortuitousEconomy", paid.Message);
        Assert.Contains("AddFortuitousEconomy", named.Message);
    }

    [Fact]
    public async Task Text_that_cannot_be_stored_is_refused_by_name()
    {
        var tooLong = new string('x', 129);
        await using var context = NewContext();
        var store = new PlayerStore(context, Ordinary);
        var player = await store.LoadAsync("ada");

        async Task<string> Refused(Func<Task> save) => (await Assert.ThrowsAsync<ArgumentException>(save)).Message;

        Assert.Contains("Currency id", await Refused(() => store.SaveAsync(player.WithPurse(Purse.Empty.Add(new CurrencyId(tooLong), 1)))));
        Assert.Contains("Free pack id", await Refused(() => store.SaveAsync(player.WithPurse(Purse.Empty.WithFreePacks(new FreePackSupply(new FreePackId(tooLong), 1, Noon))))));
        Assert.Contains("Opening id", await Refused(() => store.SaveAsync(player, tooLong)));
        await Refused(() => store.SaveAsync(player, " "));
    }

    /// <summary>Runs many requests at once, each retrying until it is let in, and counts the ones that say yes.</summary>
    private static async Task<int> Together(int count, Func<int, Task<bool>> request)
    {
        async Task<bool> UntilLetIn(int index)
        {
            while (true)
            {
                try
                {
                    return await request(index);
                }
                catch (PlayerConflictException)
                {
                    // Start again.
                }
            }
        }

        if (TestDatabase.IsServer)
        {
            return (await Task.WhenAll(Enumerable.Range(0, count).Select(index => Task.Run(() => UntilLetIn(index))))).Count(yes => yes);
        }

        var total = 0;

        for (var index = 0; index < count; index++)
        {
            total += await UntilLetIn(index) ? 1 : 0;
        }

        return total;
    }

    private async Task Buy(string openingId, bool inTransaction = false)
    {
        await using var context = NewContext();
        await using var transaction = inTransaction ? await context.Database.BeginTransactionAsync() : null;
        var store = new PlayerStore(context, Ordinary);
        var player = (await store.LoadAsync("ada")).Pay(Prices, Pack, Noon, Coins);
        await store.SaveAsync(player.Apply(PackOpener.Open(Pack, player.CreateContext(), RandomSources.AlwaysLowest)), openingId);

        if (transaction is not null)
        {
            await transaction.CommitAsync();
        }
    }

    private async Task<IReadOnlyList<MintedCopy>> SaveAndNumber(string openingId, string playerId, Catalogue? content = null)
    {
        content ??= Limited;
        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var store = new PlayerStore(context, content);
        var player = await store.LoadAsync(playerId);
        var result = PackOpener.Open(Booster(content), player.CreateContext(), RandomSources.AlwaysLowest);

        await store.SaveAsync(player.Apply(result), openingId);
        var copies = await new CopyStore(context, content).MintAsync(openingId, playerId, result);
        await transaction.CommitAsync();
        return copies;
    }

    private async Task<IReadOnlyList<MintedCopy>> Number(string openingId, string playerId)
    {
        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var result = PackOpener.Open(LimitedPack, OpeningContext.Empty, RandomSources.AlwaysLowest);
        var copies = await new CopyStore(context, Limited).MintAsync(openingId, playerId, result);
        await transaction.CommitAsync();
        return copies;
    }

    private async Task<PlayerSnapshot> Load()
    {
        await using var context = NewContext();
        return await new PlayerStore(context, Ordinary).LoadAsync("ada");
    }

    private async Task<IReadOnlyList<PurseHistoryEntry>> History()
    {
        await using var context = NewContext();
        return await new PlayerStore(context, Ordinary).FindPurseHistoryAsync("ada");
    }

    private async Task Change(Func<Purse, Purse> change)
    {
        await using var context = NewContext();
        var store = new PlayerStore(context, Ordinary);
        var player = await store.LoadAsync("ada");
        await store.SaveAsync(player.WithPurse(change(player.Purse)));
    }

    private static Catalogue Catalogue(PrintRun? run) => new CatalogueBuilder()
        .WithRarityLadder("rare")
        .AddSet("base", "Base", set => _ = run is { } limit
            ? set.AddCard(new CardId("gold"), "Gold", new Rarity("rare"), limit)
            : set.AddCard(new CardId("gold"), "Gold", new Rarity("rare")))
        .Build();

    private static PackDefinition Booster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");
        return builder.AddSlot("only", builder.Pool("all", CardFilter.Any.Rarity(new Rarity("rare")))).Build();
    }

    private GameContext NewContext() => new(_database.Options);

    private sealed class GameContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder
            .AddFortuitousStorage(TestDatabase.ExactCollation)
            .AddFortuitousMinting(TestDatabase.ExactCollation)
            .AddFortuitousEconomy(TestDatabase.ExactCollation, keepHistory: true);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class NoHistoryContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.AddFortuitousStorage().AddFortuitousEconomy();
    }

    private sealed class PlainContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddFortuitousStorage();
    }
}
