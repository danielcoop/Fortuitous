// 15 - Paying for packs
//
// Two free packs, one more every 12 hours, and a price in coins or gems for anyone who will not wait.
// The charge is saved together with the cards, so neither happens without the other.
//
// Covers all of Fortuitous.Economy, and saving it with Fortuitous.Storage: AddFortuitousEconomy,
// PlayerSnapshot.Pay and WithPurse, PlayerStore.WasSavedAsync, and OpeningAlreadySavedException.
//
// None of this is real money. A game takes the payment itself, then adds what was bought.
//
//     dotnet run --project examples/15-paying-for-packs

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

var booster = OneCardPack("Booster", Tiers.Common);
var premium = OneCardPack("Premium", Tiers.Mythic);

// Both packs use the same free supply, so a player gets two free openings in all, not two of each.
// For a daily reset instead: FreePackRule.Daily(2, resetsAtUtc: TimeSpan.FromHours(4)).
var prices = new PriceListBuilder()
    .FreePacks(Free.Shared, FreePackRule.Every(TimeSpan.FromHours(12), holdUpTo: 2))
    .Pack(booster, pack => pack.Free(Free.Shared).Price(Money.Coins, 100).Price(Money.Gems, 5))
    .Pack(premium, pack => pack.Free(Free.Shared).Price(Money.Gems, 20))
    .Build();

// Fortuitous never reads the clock: the time is passed in. A server passes DateTimeOffset.UtcNow, and
// never a time the player's device sent. This starts at a fixed moment, so it prints the same every time.
var now = new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
ulong seed = 0;

// A database that lasts as long as this connection. A real one is a connection string away.
using var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

using (var db = new GameDb(connection))
{
    db.Database.EnsureCreated();

    // The player bought 25 gems. The payment itself is the game's own business.
    var store = new PlayerStore(db, catalogue);
    var player = await store.LoadAsync("ada");
    await store.SaveAsync(player.WithPurse(player.Purse.Add(Money.Gems, 25).Add(Money.Coins, 120)));
}

Section("A new player has a full set of free packs");

await Open("order-1", booster);
await Open("order-2", booster);

Section("The free button again: nothing is taken, because no currency was named");

await Open("order-3", booster);

Section("Paying instead of waiting");

await Open("order-4", booster, Money.Coins);
await Open("order-5", booster, Money.Coins);
await Open("order-6", premium, Money.Gems);

Section("The same request again: its answer was lost, so the app sent it twice");

await Open("order-6", premium, Money.Gems);

Section("Twelve hours later");

now = now.AddHours(12);
await Open("order-7", premium, Money.Gems);

Section("Without a database");

// The same rules on a purse the game keeps in its own save file.
var purse = Purse.Empty.Pay(prices, booster, now);
purse = Purse.From(purse.Balances, purse.FreePacks);
Console.WriteLine($"  after one free pack: {prices.Quote(purse, booster, now)}");

async Task Open(string orderId, PackDefinition pack, CurrencyId? payWith = null)
{
    // A new context each time, as a web request would have.
    using var db = new GameDb(connection);
    var store = new PlayerStore(db, catalogue);
    var player = await store.LoadAsync("ada");
    string outcome;

    try
    {
        // Asked first, because a request sent again finds the money already spent. Saving checks too,
        // and is what stops two that arrive together.
        if (await store.WasSavedAsync(orderId))
        {
            Console.WriteLine($"  {orderId}  {pack.Name,-8} {"already done, nothing charged",-31} {player.Purse}");
            return;
        }

        var paid = player.Pay(prices, pack, now, payWith);
        var result = PackOpener.Open(pack, paid.CreateContext(), new Xoshiro256StarStar(++seed));

        // Anything else waiting in your context is saved in the same transaction.
        player = await store.SaveAsync(paid.Apply(result), orderId);
        outcome = result.Cards[0].Card.Name;
    }
    catch (NoFreePackException wait)
    {
        outcome = $"no free pack until {wait.NextFreePackAt:HH:mm}";
    }
    catch (InsufficientFundsException shortfall)
    {
        outcome = $"needs {shortfall.Needed} {shortfall.Currency}, has {shortfall.Held}";
    }
    catch (OpeningAlreadySavedException)
    {
        // The same request, arriving at the same moment.
        outcome = "already done, nothing charged";
    }

    // What the game's button and countdown would show next.
    var quote = prices.Quote(player.Purse, pack, now);
    var next = quote.NextFreePackAt is { } at ? $", next free at {at:HH:mm}" : "";
    Console.WriteLine($"  {orderId}  {pack.Name,-8} {outcome,-31} {player.Purse}; {quote.FreePacks} free{next}");
}

PackDefinition OneCardPack(string name, Rarity rarity)
{
    var builder = new PackDefinitionBuilder(catalogue, name);
    return builder.AddSlot("only", builder.Pool("cards", CardFilter.Any.Rarity(rarity))).Build();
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

/// <summary>Saved with each player, so never rename the text.</summary>
internal static class Money
{
    public static readonly CurrencyId Coins = new("coins");
    public static readonly CurrencyId Gems = new("gems");
}

/// <summary>Saved with each player, so never rename the text.</summary>
internal static class Free
{
    public static readonly FreePackId Shared = new("shared");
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
