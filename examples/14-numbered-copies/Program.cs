// 14 - Numbered copies
//
// A card limited to three copies, and a number for each one: Ignis #1 of 3. The cards, the numbers
// and the price are saved together or not at all, and when the three are gone they are gone.
//
// Covers all of Fortuitous.Minting (CopyLedger, MintedCopy, PrintRunSoldOutException and
// OpeningAlreadyMintedException) and the half of Fortuitous.Storage that numbers copies in a database
// (CopyStore, NumberOrder and AddFortuitousMinting).
//
//     dotnet run --project examples/14-numbered-copies

using Fortuitous.Cards;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

const int PackPrice = 100;
const int MostAttempts = 20;

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        // No print run: an ordinary card, which is counted and never numbered.
        .AddCard(new CardId("ember-001"), "Ash Newt", Tiers.Common)
        // Numbered for as long as people open packs: #1, #2, #3...
        .AddCard(new CardId("ember-002"), "Cinder Vole", Tiers.Mythic, PrintRun.Unlimited)
        // Three, ever.
        .AddCard(new CardId("ember-003"), "Ignis", Tiers.Mythic, PrintRun.Limited(3)))
    .Build();

// Ignis shares its pool with a card that cannot run out. In a pool of its own, every pack that drew
// from it would be refused once the third was gone.
var builder = new PackDefinitionBuilder(catalogue, "Booster");
var commons = builder.Pool("commons", CardFilter.Any.Rarity(Tiers.Common));
var mythics = builder.Pool("mythics", CardFilter.Any.Rarity(Tiers.Mythic));
var pack = builder.AddSlot("common", commons).AddSlot("mythic", mythics).Build();

// A database that lasts as long as this connection. A real one is a connection string away.
using var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

using (var db = new GameDb(connection))
{
    db.Database.EnsureCreated();
    db.Wallets.AddRange(new Wallet { PlayerId = "ada", Coins = 1000 }, new Wallet { PlayerId = "grace", Coins = 1000 });
    await db.SaveChangesAsync();
}

// Fixed seeds, so this prints the same thing every time. A real game takes them from SeedSource.
ulong seed = 0;

Section("Two players take turns until Ignis runs out");

for (var turn = 1; turn <= 8; turn++)
{
    await Buy($"order-{turn}", turn % 2 == 1 ? "ada" : "grace");
}

Section("The same request again: its answer was lost, so the app sent it twice");

await Buy("order-1", "ada");

Section("What each player holds");

using (var db = new GameDb(connection))
{
    var numbers = new CopyStore(db, catalogue);

    foreach (var wallet in await db.Wallets.OrderBy(wallet => wallet.PlayerId).ToListAsync())
    {
        var player = await new PlayerStore(db, catalogue).LoadAsync(wallet.PlayerId);
        var copies = await numbers.FindPlayerCopiesAsync(wallet.PlayerId);

        Console.WriteLine($"  {wallet.PlayerId}, {wallet.Coins} coins left");
        Console.WriteLine($"    counted:  {string.Join(", ", player.Cards.Select(card => $"{card.Value} x {catalogue.GetCard(card.Key).Name}"))}");
        Console.WriteLine($"    numbered: {string.Join(", ", copies.Select(Describe))}");
    }
}

Section("Without a database: one player, one device, one save file");

// The same rules, kept in memory. "Limited to 3" means three in this save, not three in the world.
var ledger = CopyLedger.Empty;

for (ulong pull = 1; pull <= 3; pull++)
{
    ledger = ledger.Mint($"pull-{pull}", "me", PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(pull)));
}

// Or shuffled, so that the first Ignis need not be #1. For a database: new CopyStore(db, catalogue,
// NumberOrder.Shuffled). Fixed here, like the packs, so that this prints the same thing every time.
var shuffled = CopyLedger.Empty;
var shuffle = new Xoshiro256StarStar(4);

for (ulong pull = 1; pull <= 3; pull++)
{
    shuffled = shuffled.Mint($"pull-{pull}", "me", PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(pull)), shuffle);
}

// Save the copies however the game saves anything, and rebuild the ledger from them.
var restored = CopyLedger.From(ledger.Copies);
Console.WriteLine($"  in order: {string.Join(", ", restored.Copies.Select(Describe))}");
Console.WriteLine($"  shuffled: {string.Join(", ", shuffled.Copies.Select(Describe))}");

async Task Buy(string orderId, string playerId)
{
    for (var attempt = 1; attempt <= MostAttempts; attempt++)
    {
        // A new context each time, as a web request would have.
        using var db = new GameDb(connection);
        var store = new PlayerStore(db, catalogue);
        var numbers = new CopyStore(db, catalogue);

        // Leaving this block without committing undoes everything in it.
        using var transaction = await db.Database.BeginTransactionAsync();

        try
        {
            var player = await store.LoadAsync(playerId);
            var result = PackOpener.Open(pack, player.CreateContext(), new Xoshiro256StarStar(++seed));

            (await db.Wallets.SingleAsync(wallet => wallet.PlayerId == playerId)).Coins -= PackPrice;
            await store.SaveAsync(player.Apply(result));
            var copies = await numbers.MintAsync(orderId, playerId, result);
            await transaction.CommitAsync();

            // Only now is any of it true, so only now is it shown.
            Console.WriteLine($"  {orderId}  {playerId,-5}  {string.Join(", ", copies.Select(Describe))}");
            return;
        }
        catch (PrintRunSoldOutException soldOut)
        {
            Console.WriteLine($"  {orderId}  {playerId,-5}  (drew {catalogue.GetCard(soldOut.Card).Name}, all {soldOut.RunSize} are gone: opening another)");
        }
        catch (OpeningAlreadyMintedException)
        {
            await transaction.RollbackAsync();
            var copies = await numbers.FindOpeningAsync(orderId);
            Console.WriteLine($"  {orderId}  {playerId,-5}  already done, nothing charged: {string.Join(", ", copies!.Select(Describe))}");
            return;
        }
        catch (PlayerConflictException)
        {
            // Another request got in the way. This one never happened, so try again.
        }
    }

    Console.WriteLine($"  {orderId}  {playerId,-5}  gave up after {MostAttempts} attempts, nothing charged");
}

string Describe(MintedCopy copy) =>
    $"{catalogue.GetCard(copy.Card).Name} #{copy.Number}" + (copy.RunSize is { } size ? $" of {size}" : "");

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

/// <summary>Your own context, with your own tables. One call each adds the library's.</summary>
internal sealed class GameDb(SqliteConnection connection) : DbContext
{
    public DbSet<Wallet> Wallets => Set<Wallet>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Wallet>().HasKey(wallet => wallet.PlayerId);
        modelBuilder.AddFortuitousStorage();
        modelBuilder.AddFortuitousMinting();
    }
}

internal sealed class Wallet
{
    public required string PlayerId { get; init; }

    public int Coins { get; set; }
}
