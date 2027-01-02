using System.Data.Common;
using Fortuitous.Cards;
using Fortuitous.Economy;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Scenarios;
using Fortuitous.Storage;
using Fortuitous.Trading;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fortuitous.Tests.Storage;

/// <summary>
/// Trades against a real database. What matters is that no card is ever copied or lost, whatever
/// else happens at the same moment. SQLite unless <see cref="TestDatabase"/> is told otherwise.
/// </summary>
public sealed class TradeStoreTests : IDisposable
{
    private static readonly CardId Common = new("common");
    private static readonly CardId Gold = new("gold");
    private static readonly CurrencyId Coins = new("coins");
    private static readonly Catalogue Content = Cards();

    private readonly TestDatabase _database = new();

    public TradeStoreTests()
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
    public async Task Both_sides_move_and_a_numbered_copy_keeps_its_number()
    {
        await Pull("ada", Common, 3);
        await Pull("ben", Gold, 2);

        await Complete("one", Trade.Between("ada", "ben").Gives("ada", Common, 2).GivesCopy("ben", Gold, 2).Build());

        Assert.Equal("1 common, 1 gold: #2", await Holds("ada"));
        Assert.Equal("2 common, 1 gold: #1", await Holds("ben"));

        // Where it was pulled stays on record. Who has it is what changed.
        await using var context = NewContext();
        var copy = Assert.Single(await new CopyStore(context, Content).FindPlayerCopiesAsync("ada"));
        Assert.Equal(("ben gold 2", "ada", 1), (copy.OpeningId, copy.PlayerId, copy.Position));
        Assert.True(await new TradeStore(context, Content).WasCompletedAsync("one"));
        Assert.False(await new TradeStore(context, Content).WasCompletedAsync("two"));
    }

    [Fact]
    public async Task Two_copies_of_one_card_can_be_swapped_for_their_numbers()
    {
        await Pull("ada", Gold, 1);
        await Pull("ben", Gold, 1);

        await Complete("one", Trade.Between("ada", "ben").GivesCopy("ada", Gold, 1).GivesCopy("ben", Gold, 2).Build());

        Assert.Equal("1 gold: #2", await Holds("ada"));
        Assert.Equal("1 gold: #1", await Holds("ben"));
    }

    [Fact]
    public async Task A_gift_reaches_a_player_who_has_never_been_saved()
    {
        await Pull("ada", Common, 1);

        await Complete("one", Trade.Between("ada", "new").Gives("ada", Common).Build());

        Assert.Equal("", await Holds("ada"));
        Assert.Equal("1 common", await Holds("new"));

        // The row went with the last copy, and comes back with the next.
        await using (var context = NewContext())
        {
            Assert.Equal(1, await context.Database.SqlQueryRaw<int>(TestDatabase.CountSql("FortuitousCards")).SingleAsync());
        }

        await Complete("two", Trade.Between("ada", "new").Gives("new", Common).Build());
        Assert.Equal("1 common", await Holds("ada"));
    }

    [Fact]
    public async Task Nothing_else_about_a_player_moves()
    {
        await Pull("ada", Common, 1);

        await using (var context = NewContext())
        {
            var store = new PlayerStore(context, Content);
            var ada = await store.LoadAsync("ada");
            await store.SaveAsync(ada.WithPurse(ada.Purse.Add(Coins, 50)));
        }

        await Complete("one", Trade.Between("ada", "ben").Gives("ada", Common).Build());

        await using var after = NewContext();
        Assert.Equal("50 coins", (await new PlayerStore(after, Content).LoadAsync("ada")).Purse.ToString());
    }

    [Fact]
    public async Task The_players_it_returns_are_as_saved_and_can_be_saved_again()
    {
        await Pull("ada", Common, 2);
        await using var context = NewContext();
        var store = new PlayerStore(context, Content);

        var done = await new TradeStore(context, Content).CompleteAsync("one", Trade.Between("ada", "ben").Gives("ada", Common, 2).Build());

        Assert.Equal(("ada", 0), (done.FirstPlayer.PlayerId, done.FirstPlayer.Cards.Count));
        Assert.Equal(("ben", 2), (done.SecondPlayer.PlayerId, Assert.Single(done.SecondPlayer.Cards).Value));

        await store.SaveAsync(done.FirstPlayer.Apply(Open(Content, Common, 1)));
        await store.SaveAsync(done.SecondPlayer.Apply(Open(Content, Common, 1)));
        Assert.Equal("1 common", await Holds("ada"));
        Assert.Equal("3 common", await Holds("ben"));
    }

    [Fact]
    public async Task A_trade_sent_twice_happens_once()
    {
        await Pull("ada", Common, 2);
        var trade = Trade.Between("ada", "ben").Gives("ada", Common).Build();

        await Complete("one", trade);
        var error = await Assert.ThrowsAsync<TradeAlreadyCompletedException>(() => Complete("one", trade));

        Assert.Equal("one", error.TradeId);
        Assert.Equal("1 common", await Holds("ada"));
        Assert.Equal("1 common", await Holds("ben"));
    }

    [Fact]
    public async Task A_player_who_no_longer_has_the_card_cannot_trade_it()
    {
        await Pull("ada", Common, 1);
        await Pull("ben", Gold, 1);
        await Pull("cat", Gold, 1);
        var offer = Trade.Between("ada", "ben").Gives("ada", Common).GivesCopy("ben", Gold, 1).Build();

        await Complete("faster", Trade.Between("ben", "cat").GivesCopy("ben", Gold, 1).GivesCopy("cat", Gold, 2).Build());
        await using var context = NewContext();
        var refused = await Assert.ThrowsAsync<TradeRefusedException>(() => new TradeStore(context, Content).CompleteAsync("one", offer));

        // Ben does have a gold: just not that one.
        Assert.Equal((TradeProblemKind.CopyNotHeld, "ben"), (Assert.Single(refused.Problems).Kind, refused.Problems[0].PlayerId));
        Assert.Equal("1 common", await Holds("ada"));
        Assert.Equal("1 gold: #2", await Holds("ben"));
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.False(await new TradeStore(context, Content).WasCompletedAsync("one"));
    }

    /// <remarks>
    /// The moment that matters: both players have been read and nothing is written. Each of these
    /// lands exactly there.
    /// </remarks>
    [Theory]
    [InlineData("ada")]
    [InlineData("ben")]
    public async Task A_player_saved_in_the_middle_of_a_trade_refuses_it(string who)
    {
        await Pull("ada", Common, 1);
        await Pull("ben", Common, 1);

        await using var context = NewContext(new Meanwhile(() => Pull(who, Gold, 1)));
        context.Notes.Add(new Note { Text = "traded" });
        var trades = new TradeStore(context, Content);
        var trade = Trade.Between("ada", "ben").Gives("ada", Common).Build();

        var error = await Assert.ThrowsAsync<PlayerConflictException>(() => trades.CompleteAsync("one", trade));
        Assert.Equal(who, error.PlayerId);
        Assert.Equal("1 common", await Holds(who == "ada" ? "ben" : "ada"));

        // Only the caller's own row is still waiting, and trying again saves it with the trade.
        Assert.IsType<Note>(Assert.Single(context.ChangeTracker.Entries()).Entity);
        await trades.CompleteAsync("one", trade);

        Assert.Equal(1, await context.Notes.CountAsync());
        Assert.Equal(who == "ada" ? "1 gold: #1" : "", await Holds("ada"));
        Assert.Equal(who == "ben" ? "2 common, 1 gold: #1" : "2 common", await Holds("ben"));
    }

    [Fact]
    public async Task The_same_request_finishing_in_the_middle_is_reported_as_done()
    {
        await Pull("ada", Common, 2);
        var trade = Trade.Between("ada", "ben").Gives("ada", Common).Build();

        await using var context = NewContext(new Meanwhile(() => Complete("one", trade)));
        await Assert.ThrowsAsync<TradeAlreadyCompletedException>(() => new TradeStore(context, Content).CompleteAsync("one", trade));

        Assert.Equal("1 common", await Holds("ada"));
    }

    /// <remarks>
    /// Players pass cards round a ring, all at once, while packs are opened. SQLite has a single
    /// connection here, so it takes them one at a time.
    /// </remarks>
    [Fact]
    public async Task Many_trades_at_once_never_copy_or_lose_a_card()
    {
        var players = new[] { "ada", "ben", "cat", "dot" };

        foreach (var player in players)
        {
            await Pull(player, Common, 3);
            await Pull(player, Gold, 1);
        }

        async Task Request(int index)
        {
            var from = players[index % 4];
            var to = players[(index + 1 + (index % 3)) % 4];
            var trade = Trade.Between(from, to).Gives(from, Common).GivesCopy(from, Gold, (uint)(index % 4) + 1).Build();

            while (true)
            {
                try
                {
                    await Complete($"trade-{index}", trade);
                    return;
                }
                catch (PlayerConflictException)
                {
                    // Start again.
                }
                catch (TradeRefusedException)
                {
                    return;
                }
            }
        }

        if (TestDatabase.IsServer)
        {
            await Task.WhenAll(Enumerable.Range(0, 40).Select(index => Task.Run(() => Request(index))));
        }
        else
        {
            for (var index = 0; index < 40; index++)
            {
                await Request(index);
            }
        }

        await using var context = NewContext();
        var numbers = new List<uint>();
        var commons = 0;

        foreach (var player in players)
        {
            var cards = (await new PlayerStore(context, Content).LoadAsync(player)).Cards.ToDictionary();
            var copies = await new CopyStore(context, Content).FindPlayerCopiesAsync(player);

            Assert.Equal(cards.GetValueOrDefault(Gold), copies.Count);
            numbers.AddRange(copies.Select(copy => copy.Number));
            commons += cards.GetValueOrDefault(Common);
        }

        Assert.Equal(12, commons);
        Assert.Equal(new[] { 1u, 2u, 3u, 4u }, numbers.Order());
        Assert.True(await context.Database.SqlQueryRaw<int>(TestDatabase.CountSql("FortuitousTrades")).SingleAsync() > 0);
    }

    [Fact]
    public async Task Cards_saved_under_a_retired_id_can_be_traded_under_either()
    {
        await Pull("ada", Common, 2);
        await Pull("ada", Gold, 2);
        var renamed = Cards("plain", "golden");
        var (plain, golden) = (new CardId("plain"), new CardId("golden"));

        // One more under the new id, so that the count is spread over two rows.
        await Pull("ada", plain, 1, renamed);

        // All three, so both rows are emptied. The copy is named by the id it had when it was offered.
        await Complete("one", Trade.Between("ada", "ben").Gives("ada", plain, 2).Gives("ada", Common).GivesCopy("ada", Gold, 1).Build(), renamed);

        Assert.Equal("1 golden: #2", await Holds("ada", renamed));
        Assert.Equal("3 plain, 1 golden: #1", await Holds("ben", renamed));

        var twice = Trade.Between("ada", "ben").GivesCopy("ada", golden, 2).GivesCopy("ada", Gold, 2).Build();
        await Assert.ThrowsAsync<ArgumentException>(() => Complete("two", twice, renamed));
    }

    [Fact]
    public async Task A_card_removed_from_content_can_still_be_traded()
    {
        await Pull("ada", Common, 1);
        await Pull("ada", Gold, 1);
        var without = new CatalogueBuilder().WithRarityLadder("new").AddSet("base", "Base", set => set.AddCard(new CardId("other"), "Other", new Rarity("new"))).Build();

        await Complete("one", Trade.Between("ada", "ben").Gives("ada", Common).GivesCopy("ada", Gold, 1).Build(), without);

        Assert.Equal("1 common, 1 gold: #1", await Holds("ben"));
    }

    [Fact]
    public async Task A_trade_inside_a_callers_transaction_goes_with_it()
    {
        await Pull("ada", Common, 1);

        await using (var context = NewContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await new TradeStore(context, Content).CompleteAsync("one", Trade.Between("ada", "ben").Gives("ada", Common).Build());
            await transaction.RollbackAsync();
        }

        Assert.Equal("1 common", await Holds("ada"));
        Assert.Equal("", await Holds("ben"));
    }

    [Theory]
    [InlineData("40001", true)]
    [InlineData("40003", false)]
    [InlineData("08006", false)]
    public async Task Only_a_save_the_database_undid_is_a_conflict(string sqlState, bool isConflict)
    {
        await Pull("ada", Common, 1);
        await using var context = NewContext(new Meanwhile(() => throw new DbUpdateException("The save failed.", new DatabaseError(sqlState))));

        var error = await Record.ExceptionAsync(() =>
            new TradeStore(context, Content).CompleteAsync("one", Trade.Between("ada", "ben").Gives("ada", Common).Build()));

        Assert.IsType(isConflict ? typeof(PlayerConflictException) : typeof(DbUpdateException), error);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Ids_that_cannot_be_stored_are_refused()
    {
        var trade = Trade.Between("ada", "ben").Gives("ada", Common).Build();
        var tooLong = new string('x', 129);

        await Assert.ThrowsAsync<ArgumentException>(() => Complete(" ", trade));
        Assert.Contains("Trade id", (await Assert.ThrowsAsync<ArgumentException>(() => Complete(tooLong, trade))).Message);
        Assert.Contains("Player id", (await Assert.ThrowsAsync<ArgumentException>(() =>
            Complete("one", Trade.Between("ada", tooLong).Gives("ada", Common).Build()))).Message);
        await Assert.ThrowsAsync<ArgumentNullException>(() => Complete("one", null!));
    }

    [Fact]
    public async Task A_context_without_the_tables_says_what_to_call()
    {
        await using var players = new PlayersOnlyContext(_database.Options);
        Assert.Contains("AddFortuitousTrading", Assert.Throws<InvalidOperationException>(() => new TradeStore(players, Content)).Message);

        // Trading without numbering is fine, until somebody names a number.
        await Pull("ada", Common, 1);
        await using var unnumbered = new UnnumberedContext(_database.Options);
        var trades = new TradeStore(unnumbered, Content);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            trades.CompleteAsync("one", Trade.Between("ada", "ben").GivesCopy("ada", Gold, 1).Build()));
        Assert.Contains("AddFortuitousMinting", error.Message);

        await trades.CompleteAsync("one", Trade.Between("ada", "ben").Gives("ada", Common).Build());
        Assert.Equal("1 common", await Holds("ben"));
    }

    [Fact]
    public async Task A_database_that_ignores_case_cannot_mix_up_two_trades()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = new CaseBlindContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();
        var store = new PlayerStore(context, Content);
        await store.SaveAsync((await store.LoadAsync("ada")).Apply(Open(Content, Common, 2)));
        var trades = new TradeStore(context, Content);
        var trade = Trade.Between("ada", "ben").Gives("ada", Common).Build();

        await trades.CompleteAsync("One", trade);

        Assert.Contains("exactly", (await Assert.ThrowsAsync<InvalidOperationException>(() => trades.CompleteAsync("one", trade))).Message);
    }

    /// <summary>Gives a player cards the ordinary way: a pack, saved and numbered.</summary>
    private async Task Pull(string playerId, CardId card, int count, Catalogue? content = null)
    {
        content ??= Content;
        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var store = new PlayerStore(context, content);
        var result = Open(content, card, count);

        await store.SaveAsync((await store.LoadAsync(playerId)).Apply(result));
        await new CopyStore(context, content).MintAsync($"{playerId} {card} {count}", playerId, result);
        await transaction.CommitAsync();
    }

    private async Task Complete(string tradeId, Trade trade, Catalogue? content = null)
    {
        await using var context = NewContext();
        await new TradeStore(context, content ?? Content).CompleteAsync(tradeId, trade);
    }

    /// <summary>What a player has, as text such as <c>2 common, 1 gold: #47</c>.</summary>
    private async Task<string> Holds(string playerId, Catalogue? content = null)
    {
        await using var context = NewContext();
        var player = await new PlayerStore(context, content ?? Content).LoadAsync(playerId);
        var copies = await new CopyStore(context, content ?? Content).FindPlayerCopiesAsync(playerId);

        // Commons first, whatever they are called.
        var cards = player.Cards
            .Select(card => (Text: $"{card.Value} {card.Key}", Numbers: copies.Where(copy => copy.Card == card.Key).Select(copy => $"#{copy.Number}").ToList()))
            .OrderBy(card => card.Numbers.Count > 0)
            .Select(card => card.Numbers.Count == 0 ? card.Text : $"{card.Text}: {string.Join(" ", card.Numbers)}");

        return string.Join(", ", cards);
    }

    private GameContext NewContext(IInterceptor? interceptor = null) => new(
        interceptor is null ? _database.Options : new DbContextOptionsBuilder(_database.Options).AddInterceptors(interceptor).Options);

    /// <summary>An ordinary card and a numbered one, which may have been renamed.</summary>
    private static Catalogue Cards(string common = "common", string gold = "gold") => new CatalogueBuilder()
        .WithRarityLadder("common", "rare")
        .AddSet("base", "Base", set => set
            .AddCard(new CardId(common), "Common", new Rarity("common"), previousIds: common == "common" ? null : [new CardId("common")])
            .AddCard(new CardId(gold), "Gold", new Rarity("rare"), PrintRun.Limited(500), previousIds: gold == "gold" ? null : [new CardId("gold")]))
        .Build();

    private static OpeningResult Open(Catalogue content, CardId card, int count)
    {
        var builder = new PackDefinitionBuilder(content, "Pack");
        var pool = builder.Pool("pool", CardFilter.Any.Rarity(content.GetCard(card).Rarity));

        for (var slot = 0; slot < count; slot++)
        {
            builder.AddSlot($"slot {slot}", pool);
        }

        return PackOpener.Open(builder.Build(), OpeningContext.Empty, RandomSources.AlwaysLowest);
    }

    private sealed class GameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Note> Notes => Set<Note>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder
            .AddFortuitousStorage(TestDatabase.ExactCollation)
            .AddFortuitousMinting(TestDatabase.ExactCollation)
            .AddFortuitousEconomy(TestDatabase.ExactCollation)
            .AddFortuitousTrading(TestDatabase.ExactCollation);
    }

    private sealed class PlayersOnlyContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddFortuitousStorage();
    }

    private sealed class UnnumberedContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder
            .AddFortuitousStorage(TestDatabase.ExactCollation)
            .AddFortuitousTrading(TestDatabase.ExactCollation);
    }

    private sealed class CaseBlindContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddFortuitousStorage().AddFortuitousTrading("NOCASE");
    }

    private sealed class Note
    {
        public int Id { get; set; }

        public required string Text { get; set; }
    }

    /// <summary>Does something once, just before a save is written.</summary>
    private sealed class Meanwhile(Func<Task> action) : SaveChangesInterceptor
    {
        private Func<Task>? _action = action;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var once = _action;
            _action = null;

            if (once is not null)
            {
                await once();
            }

            return result;
        }
    }

    private sealed class DatabaseError(string sqlState) : DbException
    {
        public override string SqlState => sqlState;
    }
}
