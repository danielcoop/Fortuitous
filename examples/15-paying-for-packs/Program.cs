// 15 - Paying for packs
//
// Two free packs, one more every 12 hours, and a price in coins or gems for anyone who will not wait.
// Ten at once are cheaper. The prices are in prices.json, and everything spent is in a history.
// The charge is saved together with the cards, so neither happens without the other.
//
// Covers all of Fortuitous.Economy, and saving it with Fortuitous.Storage: AddFortuitousEconomy,
// PlayerSnapshot.Pay, PayForBundle and WithPurse, PlayerStore.WasSavedAsync and FindPurseHistoryAsync,
// and OpeningAlreadySavedException. JsonPrices, in Fortuitous.Json, reads the prices.
//
// None of this is real money. A game takes the payment itself, then adds what was bought.
//
//     dotnet run --project examples/15-paying-for-packs

using Fortuitous.Cards;
using Fortuitous.Economy;
using Fortuitous.Json;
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
var written = new PriceListBuilder()
    .FreePacks(Free.Shared, FreePackRule.Every(TimeSpan.FromHours(12), holdUpTo: 2))
    .Pack(booster, pack => pack.Free(Free.Shared).Price(Money.Coins, 100).Price(Money.Gems, 5).Bundle(10, Money.Gems, 45))
    .Pack(premium, pack => pack.Free(Free.Shared).Price(Money.Gems, 20))
    .Build();

// The same list from a file, which can change without a new build. The rest of this uses it.
var prices = JsonPrices.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "prices.json")), [booster, premium]);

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

    // The player bought 75 gems. The payment itself is the game's own business.
    var store = new PlayerStore(db, catalogue);
    var player = await store.LoadAsync("ada");
    player = player.WithPurse(player.Purse.Add(Money.Gems, 75), "purchase 81");
    await store.SaveAsync(player.WithPurse(player.Purse.Add(Money.Coins, 120), "welcome gift"));

    Console.WriteLine($"  in code: {written.Quote(player.Purse, booster, now)}");
    Console.WriteLine($"  in JSON: {prices.Quote(player.Purse, booster, now)}");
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

Section("Ten at once, for the price of nine");

using (var db = new GameDb(connection))
{
    var store = new PlayerStore(db, catalogue);
    var player = (await store.LoadAsync("ada")).PayForBundle(prices, booster, 10, Money.Gems);

    for (var i = 0; i < 10; i++)
    {
        player = player.Apply(PackOpener.Open(booster, player.CreateContext(), new Xoshiro256StarStar(++seed)));
    }

    player = await store.SaveAsync(player, "order-8");
    Console.WriteLine($"  order-8  {player.Cards.Sum(card => card.Value)} cards owned, {player.Purse}");
}

Section("Ending the wait: the library moves the timer, and the game decides what that costs");

using (var db = new GameDb(connection))
{
    var store = new PlayerStore(db, catalogue);
    var player = await store.LoadAsync("ada");

    // Two gems here. An advert, or nothing at all, would be just as good.
    var purse = player.Purse.Spend(Money.Gems, 2).SkipWait(prices, booster, now);
    player = await store.SaveAsync(player.WithPurse(purse, "skipped a wait"));
    Console.WriteLine($"  {player.Purse}; {prices.Quote(player.Purse, booster, now).FreePacks} free");
}

Section("Where did it all go?");

using (var db = new GameDb(connection))
{
    foreach (var entry in await new PlayerStore(db, catalogue).FindPurseHistoryAsync("ada"))
    {
        Console.WriteLine($"  {entry.OpeningId,-8} {entry}");
    }
}

Section("Without a database");

// The same rules on a purse the game keeps in its own save file.
var kept = Purse.Empty.Pay(prices, booster, now);
kept = Purse.From(kept.Balances, kept.FreePacks);
Console.WriteLine($"  after one free pack: {prices.Quote(kept, booster, now)}");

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
        modelBuilder.AddFortuitousEconomy(keepHistory: true);
    }
}
