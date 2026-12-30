// 13 - Saving a player
//
// Everything before this kept the player in memory. Here they live in a database, through
// Fortuitous.Storage: load a snapshot, open packs against it, save.
//
// Covers AddFortuitousStorage, PlayerStore, PlayerSnapshot and PlayerConflictException. Numbered
// copies are example 14, and prices and free packs are example 15.
//
//     dotnet run --project examples/13-saving-a-player

using Fortuitous.Cards;
using Fortuitous.Economy;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new CardId("ember-001"), "Ash Newt", Tiers.Common)
        .AddCard(new CardId("ember-002"), "Cinder Vole", Tiers.Common)
        .AddCard(new CardId("ember-003"), "Ignis", Tiers.Mythic))
    .Build();

var builder = new PackDefinitionBuilder(catalogue, "Booster");
var commons = builder.Pool("commons", CardFilter.Any.Rarity(Tiers.Common));
var mythics = builder.Pool("mythics", CardFilter.Any.Rarity(Tiers.Mythic));
var pack = builder
    .AddSlot("common", commons)
    .AddSlot("chase", commons, new SlotUpgrade(1, 20, mythics, new PityRule(Pity.Mythic, threshold: 4)))
    .Build();

var prices = new PriceListBuilder().Pack(pack, cost => cost.Price(Money.Coins, 100)).Build();

// A database that lasts as long as this connection. A real one is a connection string away.
using var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

using (var db = new GameDb(connection))
{
    db.Database.EnsureCreated();

    var store = new PlayerStore(db, catalogue);
    var player = await store.LoadAsync("ada");
    await store.SaveAsync(player.WithPurse(player.Purse.Add(Money.Coins, 500)));
}

Section("Buy a pack: the charge and the cards are one transaction");

for (ulong seed = 1; seed <= 3; seed++)
{
    // A new context each time, as a web request would have.
    using var db = new GameDb(connection);
    var store = new PlayerStore(db, catalogue);

    var player = (await store.LoadAsync("ada")).Pay(prices, pack, DateTimeOffset.UtcNow, Money.Coins);
    var result = PackOpener.Open(pack, player.CreateContext(), new Xoshiro256StarStar(seed));

    // Anything of your own waiting in the same context is saved in the same transaction.
    player = await store.SaveAsync(player.Apply(result));

    Console.WriteLine(
        $"  pack {seed}: {string.Join(", ", result.Cards.Select(card => card.Card.Name)),-26}" +
        $" misses towards a mythic: {player.PityCounters.MissesFor(Pity.Mythic)}");
}

await Show("Afterwards");

Section("Two requests at once: one of them is refused");

using (var first = new GameDb(connection))
using (var second = new GameDb(connection))
{
    var firstStore = new PlayerStore(first, catalogue);
    var secondStore = new PlayerStore(second, catalogue);

    // Both load a player one miss short of the guarantee. Without a check, both would grant it.
    var one = (await firstStore.LoadAsync("ada")).Pay(prices, pack, DateTimeOffset.UtcNow, Money.Coins);
    var two = (await secondStore.LoadAsync("ada")).Pay(prices, pack, DateTimeOffset.UtcNow, Money.Coins);

    await firstStore.SaveAsync(one.Apply(PackOpener.Open(pack, one.CreateContext(), new Xoshiro256StarStar(10))));

    try
    {
        await secondStore.SaveAsync(two.Apply(PackOpener.Open(pack, two.CreateContext(), new Xoshiro256StarStar(11))));
    }
    catch (PlayerConflictException conflict)
    {
        Console.WriteLine($"  {conflict.Message}");
    }
}

await Show("One pack granted, one pack paid for");

async Task Show(string title)
{
    using var db = new GameDb(connection);
    var player = await new PlayerStore(db, catalogue).LoadAsync("ada");

    Console.WriteLine();
    Console.WriteLine($"  {title}: {player.Purse}");

    foreach (var (id, count) in player.Cards)
    {
        Console.WriteLine($"    {count} x {catalogue.GetCard(id).Name}");
    }
}

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(96, '='));
    Console.WriteLine();
}

internal static class Sets
{
    public static readonly SetId Emberfall = new("emberfall");
}

internal static class Tiers
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Mythic = new("mythic");
}

internal static class Pity
{
    public static readonly PityCounterKey Mythic = new("emberfall:mythic");
}

internal static class Money
{
    public static readonly CurrencyId Coins = new("coins");
}

/// <summary>Your own context, with your own tables. One call each adds the library's.</summary>
internal sealed class GameDb(SqliteConnection connection) : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.AddFortuitousStorage();
        modelBuilder.AddFortuitousEconomy();
    }
}
