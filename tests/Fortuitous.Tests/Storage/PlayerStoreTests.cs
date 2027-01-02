using System.Data.Common;
using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;
using Fortuitous.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Fortuitous.Tests.Storage;

/// <summary>
/// Saving a player, against a real database. What matters is that no save is lost, none is counted
/// twice, and a refused one leaves nothing behind. SQLite unless <see cref="TestDatabase"/> is told
/// otherwise; CI runs all of this on PostgreSQL and MySQL too.
/// </summary>
public sealed class PlayerStoreTests : IDisposable
{
    private static readonly PityCounterKey Mythic = new("mythic");
    private static readonly PityCounterKey Other = new("other-product");

    private static readonly Catalogue Content = Catalogue();
    private static readonly PackDefinition Pack = Booster(Content, Mythic);

    private readonly TestDatabase _database = new();

    public PlayerStoreTests()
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
    public async Task A_player_never_saved_owns_nothing()
    {
        var player = await Load();

        Assert.Empty(player.Cards);
        Assert.Empty(player.PityCounters.Keys);
    }

    [Fact]
    public async Task Openings_survive_a_round_trip()
    {
        // Every upgrade missed, so each pack gives one rare and one more miss.
        var saved = await OpenAndSave(await Load(), packs: 3);
        var loaded = await Load();

        Assert.Equal(new[] { ("rare", 3) }, Cards(loaded));
        Assert.Equal(3u, loaded.PityCounters.MissesFor(Mythic));
        Assert.Equal(Cards(saved), Cards(loaded));

        // And the next save adds to the stored row rather than replacing it.
        await OpenAndSave(loaded, packs: 1);
        Assert.Equal(new[] { ("rare", 4) }, Cards(await Load()));
    }

    [Fact]
    public async Task The_snapshot_a_save_returns_can_be_saved_again()
    {
        await using var context = NewContext();
        var store = new PlayerStore(context, Content);

        var player = await store.SaveAsync(Miss(await store.LoadAsync("ada")));
        player = await store.SaveAsync(Miss(player));
        await store.SaveAsync(Hit(player));

        var loaded = await Load();
        Assert.Equal(new[] { ("mythic", 1), ("rare", 2) }, Cards(loaded));
        Assert.Empty(loaded.PityCounters.Keys);
    }

    [Fact]
    public async Task A_counter_that_resets_loses_its_row()
    {
        await OpenAndSave(await Load(), packs: 2);
        Assert.Equal(1, await CountRows("FortuitousPityCounters"));

        await using var context = NewContext();
        var store = new PlayerStore(context, Content);
        await store.SaveAsync(Hit(await store.LoadAsync("ada")));

        Assert.Equal(0, await CountRows("FortuitousPityCounters"));
        Assert.Equal(0u, (await Load()).PityCounters.MissesFor(Mythic));
    }

    [Fact]
    public async Task Pity_reaches_its_guarantee_across_saves()
    {
        for (var i = 0; i < 4; i++)
        {
            await OpenAndSave(await Load(), packs: 1);
        }

        // The fifth attempt is guaranteed, though its own roll misses.
        await OpenAndSave(await Load(), packs: 1);

        Assert.Equal(new[] { ("mythic", 1), ("rare", 4) }, Cards(await Load()));
    }

    [Fact]
    public async Task Two_saves_from_one_load_cannot_both_succeed()
    {
        await OpenAndSave(await Load(), packs: 1);

        var first = await Load();
        var second = await Load();

        await OpenAndSave(first, packs: 1);
        var conflict = await Assert.ThrowsAsync<PlayerConflictException>(() => OpenAndSave(second, packs: 1));

        Assert.Equal("ada", conflict.PlayerId);
        Assert.Equal(new[] { ("rare", 2) }, Cards(await Load()));
        Assert.Equal(2u, (await Load()).PityCounters.MissesFor(Mythic));
    }

    /// <remarks>
    /// Neither has a row to compare versions on, so this fails on a key instead, and has to be
    /// recognised as the same thing.
    /// </remarks>
    [Fact]
    public async Task Two_first_saves_of_a_new_player_cannot_both_succeed()
    {
        var first = await Load();
        var second = await Load();

        await OpenAndSave(first, packs: 1);
        await Assert.ThrowsAsync<PlayerConflictException>(() => OpenAndSave(second, packs: 1));

        Assert.Equal(new[] { ("rare", 1) }, Cards(await Load()));
    }

    [Fact]
    public async Task Two_saves_that_both_add_a_new_card_are_a_conflict()
    {
        await OpenAndSave(await Load(), packs: 1);

        await using var context = NewContext();
        var store = new PlayerStore(context, Content);
        var mine = Hit(await store.LoadAsync("ada"));

        await using (var elsewhere = NewContext())
        {
            var other = new PlayerStore(elsewhere, Content);
            await other.SaveAsync(Hit(await other.LoadAsync("ada")));
        }

        await Assert.ThrowsAsync<PlayerConflictException>(() => store.SaveAsync(mine));
        Assert.Equal(new[] { ("mythic", 1), ("rare", 1) }, Cards(await Load()));
    }

    [Fact]
    public async Task A_save_after_the_player_was_deleted_is_a_conflict()
    {
        await OpenAndSave(await Load(), packs: 1);
        var player = await Load();

        await Execute("DELETE FROM", "FortuitousPlayers");

        // Deleting the player took everything of theirs with it.
        Assert.Equal(0, await CountRows("FortuitousCards"));
        await Assert.ThrowsAsync<PlayerConflictException>(() => OpenAndSave(player, packs: 1));
        Assert.Equal(0, await CountRows("FortuitousPlayers"));
    }

    [Fact]
    public async Task A_conflict_undoes_the_callers_changes_too_and_a_retry_applies_both()
    {
        await using var context = NewContext();
        context.Add(new Wallet { Id = 1, Coins = 10 });
        await context.SaveChangesAsync();

        var store = new PlayerStore(context, Content);
        var player = await store.LoadAsync("ada");
        await OpenAndSave(await Load(), packs: 1);

        context.Wallets.Single().Coins = 7;
        await Assert.ThrowsAsync<PlayerConflictException>(() => store.SaveAsync(Miss(player)));
        Assert.Equal(10, await StoredCoins());

        // The same context: the charge is still waiting, and the player is loaded afresh.
        await store.SaveAsync(Miss(await store.LoadAsync("ada")));

        Assert.Equal(7, await StoredCoins());
        Assert.Equal(new[] { ("rare", 2) }, Cards(await Load()));
    }

    [Fact]
    public async Task A_failure_of_the_callers_own_is_not_reported_as_a_conflict()
    {
        await using (var context = NewContext())
        {
            context.Add(new Wallet { Id = 1, Coins = 10 });
            await context.SaveChangesAsync();
        }

        await using var second = NewContext();
        second.Add(new Wallet { Id = 1, Coins = 99 });
        var store = new PlayerStore(second, Content);
        var player = Miss(await store.LoadAsync("ada"));

        await Assert.ThrowsAsync<DbUpdateException>(() => store.SaveAsync(player));
        Assert.Empty((await Load()).Cards);
    }

    [Fact]
    public async Task Players_are_kept_apart()
    {
        await OpenAndSave(await Load("ada"), packs: 2);
        await OpenAndSave(await Load("grace"), packs: 1);

        Assert.Equal(new[] { ("rare", 2) }, Cards(await Load("ada")));
        Assert.Equal(new[] { ("rare", 1) }, Cards(await Load("grace")));
    }

    [Fact]
    public async Task Ids_that_differ_only_by_case_are_different()
    {
        await OpenAndSave(await Load("ada"), packs: 2);
        await OpenAndSave(await Load("Ada"), packs: 1);

        Assert.Equal(new[] { ("rare", 2) }, Cards(await Load("ada")));
        Assert.Equal(new[] { ("rare", 1) }, Cards(await Load("Ada")));

        var shouting = Catalogue(rareId: "RARE");
        await using var context = NewContext();
        var store = new PlayerStore(context, shouting);
        var player = await store.LoadAsync("ada");
        await store.SaveAsync(player.Apply(
            PackOpener.Open(Booster(shouting, Mythic), player.CreateContext(), RandomSources.AlwaysHighest)));

        Assert.Equal(new[] { ("RARE", 1), ("rare", 2) }, Cards(await Load("ada")));
    }

    [Fact]
    public async Task A_database_that_ignores_case_never_hands_over_another_players_cards()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        await using var context = new CaseBlindContext(new DbContextOptionsBuilder().UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();

        var store = new PlayerStore(context, Content);
        await store.SaveAsync(Miss(await store.LoadAsync("ada")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => store.LoadAsync("Ada"));
        Assert.Contains("collation", error.Message);
    }

    /// <remarks>
    /// PostgreSQL refuses every query in a transaction once one statement has failed, which would
    /// hide the conflict if the failed save were not rolled back on its own first.
    /// </remarks>
    [Fact]
    public async Task A_conflict_is_recognised_inside_the_callers_transaction()
    {
        var late = await Load();
        await OpenAndSave(await Load(), packs: 1);

        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();

        await Assert.ThrowsAsync<PlayerConflictException>(() => new PlayerStore(context, Content).SaveAsync(Miss(late)));
    }

    /// <remarks>
    /// MySQL keeps showing a transaction the data it first read, so the version looks unchanged and
    /// only the broken key gives the other save away. SQLite cannot have two open here.
    /// </remarks>
    [Fact]
    public async Task A_new_player_loaded_inside_the_callers_transaction_can_still_conflict()
    {
        if (!TestDatabase.IsServer)
        {
            return;
        }

        await using var context = NewContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var store = new PlayerStore(context, Content);
        var late = await store.LoadAsync("ada");
        await OpenAndSave(await Load(), packs: 1);

        await Assert.ThrowsAsync<PlayerConflictException>(() => store.SaveAsync(Miss(late)));
    }

    /// <remarks>
    /// MySQL reports a deadlock as 40001 and PostgreSQL as 40P01. 40003 is "completion unknown", so
    /// opening again could grant twice, and 23000 is a broken constraint, not another save.
    /// </remarks>
    [Theory]
    [InlineData("40001", true)]
    [InlineData("40P01", true)]
    [InlineData("40003", false)]
    [InlineData("23000", false)]
    public async Task A_save_the_database_cancelled_is_a_conflict(string sqlState, bool isConflict)
    {
        var options = new DbContextOptionsBuilder(_database.Options).AddInterceptors(new FailingSave(sqlState)).Options;
        await using var context = new GameContext(options);
        var player = Miss(await Load());

        var error = await Record.ExceptionAsync(() => new PlayerStore(context, Content).SaveAsync(player));

        Assert.IsType(isConflict ? typeof(PlayerConflictException) : typeof(DbUpdateException), error);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    /// <remarks>
    /// The real thing: many requests for one player, at once, each retrying until it is let in.
    /// SQLite has a single connection here, so it takes them one at a time.
    /// </remarks>
    [Fact]
    public async Task Simultaneous_openings_are_each_counted_once()
    {
        const int packsEach = 5;
        var requests = TestDatabase.IsServer ? 8 : 1;

        await Task.WhenAll(Enumerable.Range(0, requests).Select(_ => Task.Run(async () =>
        {
            for (var opened = 0; opened < packsEach;)
            {
                try
                {
                    await OpenAndSave(await Load(), packs: 1);
                    opened++;
                }
                catch (PlayerConflictException)
                {
                    // Load again and open again.
                }
            }
        })));

        Assert.Equal(requests * packsEach, (await Load()).Cards.Sum(card => card.Value));
    }

    [Fact]
    public async Task Copies_saved_under_a_retired_id_are_counted_with_the_current_one()
    {
        await OpenAndSave(await Load(), packs: 2);

        // A content patch renames the card and records the old id.
        var renamed = Catalogue(rareId: "rare-v2", previousId: "rare");
        var pack = Booster(renamed, Mythic);

        await using var context = NewContext();
        var store = new PlayerStore(context, renamed);
        var player = await store.LoadAsync("ada");
        Assert.Equal(new[] { ("rare-v2", 2) }, Cards(player));

        await store.SaveAsync(player.Apply(PackOpener.Open(pack, player.CreateContext(), RandomSources.AlwaysHighest)));

        Assert.Equal(new[] { ("rare-v2", 3) }, Cards(await store.LoadAsync("ada")));
    }

    [Fact]
    public async Task A_card_removed_from_content_is_still_owned()
    {
        await OpenAndSave(await Load(), packs: 2);

        await using var context = NewContext();
        var player = await new PlayerStore(context, Catalogue(rareId: "different")).LoadAsync("ada");

        Assert.Equal(new[] { ("rare", 2) }, Cards(player));
    }

    [Fact]
    public async Task Duplicate_protection_reads_the_saved_collection()
    {
        await OpenAndSave(await Load(), packs: 1);
        var player = await Load();

        var result = PackOpener.Open(
            Pack,
            player.CreateContext(DuplicateProtection.ExcludeOwned),
            RandomSources.AlwaysHighest);

        Assert.Equal("rare", Assert.Single(result.ReplayRecord!.Ownership[0].Owned).Card.Value);
    }

    /// <remarks>
    /// Opening with an empty context is an easy mistake, and its counters start from zero. Saving
    /// them would quietly take away the player's progress.
    /// </remarks>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_opening_made_from_other_counters_is_refused(bool upgradeFires)
    {
        await OpenAndSave(await Load(), packs: 3);
        var player = await Load();
        var source = upgradeFires ? RandomSources.AlwaysLowest : RandomSources.AlwaysHighest;

        var error = Assert.Throws<ArgumentException>(() => player.Apply(PackOpener.Open(Pack, OpeningContext.Empty, source)));

        Assert.Contains("read 0 misses", error.Message);
    }

    [Fact]
    public async Task A_pack_leaves_counters_it_does_not_use_alone()
    {
        var other = Booster(Content, Other);
        var player = await Load();
        player = player.Apply(PackOpener.Open(other, player.CreateContext(), RandomSources.AlwaysHighest));

        // This opening was made without the other counter, so its own result does not mention it.
        player = player.Apply(PackOpener.Open(Pack, OpeningContext.Empty, RandomSources.AlwaysHighest));

        Assert.Equal(1u, player.PityCounters.MissesFor(Other));
        Assert.Equal(1u, player.PityCounters.MissesFor(Mythic));
    }

    /// <remarks>
    /// A tier the pack never reached is not in the replay record, and must not look like a counter
    /// that was read as zero.
    /// </remarks>
    [Fact]
    public async Task A_tier_that_was_not_reached_keeps_its_counter()
    {
        var secret = new PityCounterKey("secret");
        var builder = new PackDefinitionBuilder(Content, "Chained");
        var rares = builder.Pool("rares", CardFilter.Any.Rarity(new Rarity("rare")));
        var mythics = builder.Pool("mythics", CardFilter.Any.Rarity(new Rarity("mythic")));
        var pack = builder
            .AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics, new PityRule(Mythic, 5), new SlotUpgrade(1, 8, mythics, new PityRule(secret, 5))))
            .Build();

        var player = await Load();

        // The first upgrade fires and the second misses, so the second counter moves to one.
        player = player.Apply(PackOpener.Open(pack, player.CreateContext(), new ScriptedRandomSource(0, 7, 0)));
        Assert.Equal(1u, player.PityCounters.MissesFor(secret));

        // Then the first misses, and the second is never asked.
        player = player.Apply(PackOpener.Open(pack, player.CreateContext(), new ScriptedRandomSource(7, 0)));
        Assert.Equal(1u, player.PityCounters.MissesFor(secret));
        Assert.Equal(1u, player.PityCounters.MissesFor(Mythic));

        // Then both are asked, with a miss standing against each.
        player = player.Apply(PackOpener.Open(pack, player.CreateContext(), new ScriptedRandomSource(0, 7, 0)));
        Assert.Equal(2u, player.PityCounters.MissesFor(secret));
        Assert.Equal(0u, player.PityCounters.MissesFor(Mythic));
    }

    [Fact]
    public async Task Applying_changes_neither_the_snapshot_nor_the_database()
    {
        var player = await Load();
        Miss(player);

        Assert.Empty(player.Cards);
        Assert.Equal(0, await CountRows("FortuitousPlayers"));
    }

    [Fact]
    public async Task Text_that_cannot_be_stored_is_refused_by_name()
    {
        var tooLong = new string('x', 129);
        await Assert.ThrowsAsync<ArgumentException>(() => Load(" "));
        await Assert.ThrowsAsync<ArgumentException>(() => Load(tooLong));

        var content = Catalogue(rareId: tooLong);
        await using var context = NewContext();
        var store = new PlayerStore(context, content);
        var player = await store.LoadAsync("ada");
        player = player.Apply(PackOpener.Open(Booster(content, Mythic), player.CreateContext(), RandomSources.AlwaysHighest));

        Assert.Contains("Card id", (await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(player))).Message);
    }

    [Fact]
    public void A_context_without_the_tables_says_what_to_call()
    {
        using var context = new BareContext(_database.Options);

        var error = Assert.Throws<InvalidOperationException>(() => new PlayerStore(context, Content));

        Assert.Contains("AddFortuitousStorage", error.Message);
    }

    private static Catalogue Catalogue(string rareId = "rare", string? previousId = null) => new CatalogueBuilder()
        .WithRarityLadder("rare", "mythic")
        .AddSet("base", "Base", set => set
            .AddCard(
                new CardId(rareId),
                "Rare",
                new Rarity("rare"),
                previousIds: previousId is null ? null : new[] { new CardId(previousId) })
            .AddCard("mythic", "Mythic", "mythic"))
        .Build();

    private static PackDefinition Booster(Catalogue catalogue, PityCounterKey counter)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");
        var rares = builder.Pool("rares", CardFilter.Any.Rarity(new Rarity("rare")));
        var mythics = builder.Pool("mythics", CardFilter.Any.Rarity(new Rarity("mythic")));

        return builder.AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics, new PityRule(counter, 5))).Build();
    }

    private static PlayerSnapshot Miss(PlayerSnapshot player) => Open(player, RandomSources.AlwaysHighest);

    private static PlayerSnapshot Hit(PlayerSnapshot player) => Open(player, RandomSources.AlwaysLowest);

    private static PlayerSnapshot Open(PlayerSnapshot player, IRandomSource source) =>
        player.Apply(PackOpener.Open(Pack, player.CreateContext(), source));

    private static (string, int)[] Cards(PlayerSnapshot player) =>
        player.Cards.Select(card => (card.Key.Value, card.Value)).ToArray();

    private async Task<PlayerSnapshot> Load(string playerId = "ada")
    {
        await using var context = NewContext();
        return await new PlayerStore(context, Content).LoadAsync(playerId);
    }

    private async Task<PlayerSnapshot> OpenAndSave(PlayerSnapshot player, int packs)
    {
        for (var i = 0; i < packs; i++)
        {
            player = Miss(player);
        }

        await using var context = NewContext();
        return await new PlayerStore(context, Content).SaveAsync(player);
    }

    private async Task<int> CountRows(string table) => Convert.ToInt32(await Execute("SELECT COUNT(*) FROM", table));

    private async Task<object?> Execute(string statement, string table)
    {
        await using var context = NewContext();
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"{statement} {context.GetService<ISqlGenerationHelper>().DelimitIdentifier(table)}";
        return await command.ExecuteScalarAsync();
    }

    private async Task<int> StoredCoins()
    {
        await using var context = NewContext();
        return (await context.Wallets.AsNoTracking().SingleAsync()).Coins;
    }

    private GameContext NewContext() => new(_database.Options);

    private sealed class GameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Wallet> Wallets => Set<Wallet>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.AddFortuitousStorage(TestDatabase.ExactCollation);
    }

    private sealed class CaseBlindContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddFortuitousStorage("NOCASE");
    }

    private sealed class FailingSave(string sqlState) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("The save failed.", new DatabaseError(sqlState));
    }

    private sealed class DatabaseError(string sqlState) : DbException
    {
        public override string SqlState => sqlState;
    }

    private sealed class BareContext(DbContextOptions options) : DbContext(options);

    private sealed class Wallet
    {
        public int Id { get; set; }

        public int Coins { get; set; }
    }
}
