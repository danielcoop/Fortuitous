// 13 - Saving a player
//
// Everything before this kept the player in memory. Here they live in a database, through
// Fortuitous.Storage: load a snapshot, open packs against it, save.
//
// Covers all of Fortuitous.Storage: AddFortuitousStorage, PlayerStore, PlayerSnapshot, and
// PlayerConflictException.
//
//     dotnet run --project examples/13-saving-a-player

using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

const int PackPrice = 100;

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

// A database that lasts as long as this connection. A real one is a connection string away.
using var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

using (var db = new GameDb(connection))
{
    db.Database.EnsureCreated();
    db.Wallets.Add(new Wallet { PlayerId = "ada", Coins = 500 });
    await db.SaveChangesAsync();
}

Section("Buy a pack: the charge and the cards are one transaction");

for (ulong seed = 1; seed <= 3; seed++)
{
    // A new context each time, as a web request would have.
    using var db = new GameDb(connection);
    var store = new PlayerStore(db, catalogue);

    var player = await store.LoadAsync("ada");
    var result = PackOpener.Open(pack, player.CreateContext(), new Xoshiro256StarStar(seed));

    (await db.Wallets.SingleAsync(wallet => wallet.PlayerId == "ada")).Coins -= PackPrice;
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
    var one = await firstStore.LoadAsync("ada");
    var two = await secondStore.LoadAsync("ada");

    (await first.Wallets.SingleAsync()).Coins -= PackPrice;
    await firstStore.SaveAsync(one.Apply(PackOpener.Open(pack, one.CreateContext(), new Xoshiro256StarStar(10))));

    (await second.Wallets.SingleAsync()).Coins -= PackPrice;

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
    var coins = (await db.Wallets.SingleAsync(wallet => wallet.PlayerId == "ada")).Coins;

    Console.WriteLine();
    Console.WriteLine($"  {title}: {coins} coins");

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

/// <summary>Your own context, with your own tables. One call adds the library's.</summary>
internal sealed class GameDb(SqliteConnection connection) : DbContext
{
    public DbSet<Wallet> Wallets => Set<Wallet>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Wallet>().HasKey(wallet => wallet.PlayerId);
        modelBuilder.AddFortuitousStorage();
    }
}

internal sealed class Wallet
{
    public required string PlayerId { get; init; }

    public int Coins { get; set; }
}
