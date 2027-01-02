// 16 - Trading cards
//
// Ada has two Ash Newts and Ben has Ignis #1 of 3. They swap, and both sides move together or not at
// all. Then the three things that go wrong with trades: an offer that has gone stale, a request sent
// twice, and a numbered card offered without saying which copy.
//
// Covers all of Fortuitous.Trading (Trade, TradeBuilder, TradeItem, TradeProblem, TradeProblemKind and
// TradeRefusedException) and the half of Fortuitous.Storage that carries trades out (TradeStore,
// CompletedTrade, TradeAlreadyCompletedException and AddFortuitousTrading).
//
//     dotnet run --project examples/16-trading-cards

using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Storage;
using Fortuitous.Trading;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Mythic)
    .AddSet(new SetId("emberfall"), "Emberfall", set => set
        .AddCard(Cards.AshNewt, "Ash Newt", Tiers.Common)
        .AddCard(Cards.Ignis, "Ignis", Tiers.Mythic, PrintRun.Limited(3)))
    .Build();

// A database that lasts as long as this connection. A real one is a connection string away.
using var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

using (var db = new GameDb(connection))
{
    db.Database.EnsureCreated();
}

await Pull("ada", Tiers.Common, 2);
await Pull("ben", Tiers.Mythic, 1);
await Pull("cat", Tiers.Mythic, 1);

Section("Before");
await Show("ada", "ben", "cat");

// Keeping offers, and asking both players, is up to your game. A trade is what they agreed on.
var offer = Trade.Between("ada", "ben")
    .Gives("ada", Cards.AshNewt, 2)
    .GivesCopy("ben", Cards.Ignis, 1)
    .Build();

Section("The offer, as Ben would see it");

foreach (var item in offer.Items)
{
    Console.WriteLine($"  {item.PlayerId} gives {Describe(item)}");
}

// FindProblems is for drawing the screen: grey the button out if the card has gone. Completing the trade
// checks again.
using (var db = new GameDb(connection))
{
    var ben = await new PlayerStore(db, catalogue).LoadAsync("ben");
    var copies = await new CopyStore(db, catalogue).FindPlayerCopiesAsync("ben");
    Console.WriteLine($"  Can Ben accept? {(offer.FindProblems("ben", ben.Collection, copies).Count == 0 ? "yes" : "no")}");
}

Section("Ben accepts");
await Complete("offer-1", offer);
await Show("ada", "ben", "cat");

Section("The same request again: its answer was lost, so the app sent it twice");
await Complete("offer-1", offer);

Section("An old offer, for a copy Ben no longer has");
await Complete("offer-2", Trade.Between("ben", "cat").GivesCopy("ben", Cards.Ignis, 1).GivesCopy("cat", Cards.Ignis, 2).Build());

Section("A numbered card, without saying which copy");
await Complete("offer-3", Trade.Between("ada", "cat").Gives("ada", Cards.Ignis).Build());

Section("A gift: one side gives nothing");
await Complete("offer-4", Trade.Between("ben", "cat").Gives("ben", Cards.AshNewt).Build());
await Show("ada", "ben", "cat");

async Task Complete(string tradeId, Trade trade)
{
    while (true)
    {
        // A new context each time, as a web request would have.
        using var db = new GameDb(connection);

        try
        {
            // Both players as they are now, so there is no need to load them again.
            var done = await new TradeStore(db, catalogue).CompleteAsync(tradeId, trade);
            Console.WriteLine($"  {tradeId}: done. {Count(done.FirstPlayer)}, {Count(done.SecondPlayer)}");
            return;
        }
        catch (TradeAlreadyCompletedException)
        {
            Console.WriteLine($"  {tradeId}: already done, nothing moved this time");
            return;
        }
        catch (TradeRefusedException refused)
        {
            foreach (var problem in refused.Problems)
            {
                Console.WriteLine($"  {tradeId}: refused. {Explain(problem)}");
            }

            return;
        }
        catch (PlayerConflictException)
        {
            // One of them opened a pack at the same moment. Nothing moved, so try again.
        }
    }
}

static string Count(PlayerSnapshot player) => $"{player.PlayerId} has {player.Cards.Sum(card => card.Value)} card(s)";

string Explain(TradeProblem problem)
{
    var name = catalogue.GetCard(problem.Card).Name;

    return problem.Kind switch
    {
        TradeProblemKind.NotEnoughCopies => $"{problem.PlayerId} does not have enough of {name}.",
        TradeProblemKind.NumberNeeded => $"Which {name}? {problem.PlayerId}'s are numbered.",
        _ => $"{problem.PlayerId} does not have {name} #{problem.Number}.",
    };
}

string Describe(TradeItem item)
{
    var name = catalogue.GetCard(item.Card).Name;
    return item.Number is { } number ? $"{name} #{number}" : $"{item.Count} x {name}";
}

async Task Pull(string playerId, Rarity rarity, int cards)
{
    var builder = new PackDefinitionBuilder(catalogue, "Starter");
    var pack = builder.AddSlots(cards, "card", builder.Pool("cards", CardFilter.Any.Rarity(rarity))).Build();

    using var db = new GameDb(connection);
    var store = new PlayerStore(db, catalogue);
    using var transaction = await db.Database.BeginTransactionAsync();

    var player = await store.LoadAsync(playerId);
    var result = PackOpener.Open(pack, player.CreateContext(), new Xoshiro256StarStar(1));
    await store.SaveAsync(player.Apply(result));
    await new CopyStore(db, catalogue).MintAsync($"starter-{playerId}", playerId, result);
    await transaction.CommitAsync();
}

async Task Show(params string[] players)
{
    using var db = new GameDb(connection);

    foreach (var playerId in players)
    {
        var player = await new PlayerStore(db, catalogue).LoadAsync(playerId);
        var copies = await new CopyStore(db, catalogue).FindPlayerCopiesAsync(playerId);
        var cards = player.Cards.Select(card =>
            $"{card.Value} x {catalogue.GetCard(card.Key).Name}" +
            string.Concat(copies.Where(copy => copy.Card == card.Key).Select(copy => $" #{copy.Number} of {copy.RunSize}")));

        Console.WriteLine($"  {playerId}: {(player.Cards.Count == 0 ? "nothing" : string.Join(", ", cards))}");
    }
}

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(96, '='));
    Console.WriteLine();
}

internal static class Cards
{
    public static readonly CardId AshNewt = new("ember-001");
    public static readonly CardId Ignis = new("ember-003");
}

internal static class Tiers
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Mythic = new("mythic");
}

/// <summary>Your own context, with your own tables. One call each adds the library's.</summary>
internal sealed class GameDb(SqliteConnection connection) : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(connection);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.AddFortuitousStorage();
        modelBuilder.AddFortuitousMinting();
        modelBuilder.AddFortuitousTrading();
    }
}
