using Fortuitous.Cards;
using Fortuitous.Minting;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Minting;

/// <summary>
/// Numbering copies without a database. The rules are the same as <c>CopyStoreTests</c> checks
/// against one, so a game can move from this to that.
/// </summary>
public sealed class CopyLedgerTests
{
    private static readonly PrintRun Three = PrintRun.Limited(3);

    [Fact]
    public void Numbers_start_at_one_and_go_up_in_slot_order()
    {
        var ledger = CopyLedger.Empty
            .Mint("one", "ada", Open(Three, cards: 2))
            .Mint("two", "grace", Open(Three));

        Assert.Equal(new[] { "gold #1 of 3", "gold #2 of 3", "gold #3 of 3" }, ledger.Copies.Select(copy => copy.ToString()));
        Assert.Equal(new[] { 0, 1 }, ledger.FindOpening("one").Select(copy => copy.Position));
        Assert.Equal(3u, Assert.Single(ledger.FindPlayerCopies("grace")).Number);
        Assert.Equal("3 numbered copies", ledger.ToString());
    }

    [Fact]
    public void A_shuffle_picks_from_the_numbers_that_are_left()
    {
        var ten = PrintRun.Limited(10);

        // Of 1 to 10, skip 6. Of what is left, skip 6 again, then 0.
        var ledger = CopyLedger.Empty.Mint("one", "ada", Open(ten, cards: 3), new ScriptedRandomSource(6, 6, 0));
        Assert.Equal(new[] { 7u, 8u, 1u }, ledger.Copies.Select(copy => copy.Number));

        // In order again, which now means the lowest left.
        Assert.Equal(new[] { 2u, 3u }, ledger.Mint("two", "ada", Open(ten, cards: 2)).FindOpening("two").Select(copy => copy.Number));
    }

    [Fact]
    public void A_shuffled_run_still_issues_every_number_once_and_then_stops()
    {
        var run = PrintRun.Limited(50);
        var shuffle = new Xoshiro256StarStar(1);
        var ledger = CopyLedger.Empty;

        for (var i = 0; i < 50; i++)
        {
            ledger = CopyLedger.From(ledger.Copies).Mint($"opening-{i}", "ada", Open(run), shuffle);
        }

        var numbers = ledger.Copies.Select(copy => (int)copy.Number).ToList();
        Assert.NotEqual(Enumerable.Range(1, 50), numbers);
        Assert.Equal(Enumerable.Range(1, 50), numbers.Order());
        Assert.Throws<PrintRunSoldOutException>(() => ledger.Mint("last", "ada", Open(run), shuffle));
    }

    [Fact]
    public void An_unlimited_run_has_no_order_to_shuffle()
    {
        // No scripted values: asking for one would throw.
        var ledger = CopyLedger.Empty.Mint("one", "ada", Open(PrintRun.Unlimited, cards: 2), new ScriptedRandomSource());

        Assert.Equal(new[] { 1u, 2u }, ledger.Copies.Select(copy => copy.Number));
    }

    [Fact]
    public void Only_a_card_with_a_print_run_is_numbered()
    {
        Assert.Equal("gold #1", Assert.Single(CopyLedger.Empty.Mint("one", "ada", Open(PrintRun.Unlimited)).Copies).ToString());
        Assert.Empty(CopyLedger.Empty.Mint("one", "ada", Open(null)).Copies);
    }

    [Fact]
    public void A_refused_opening_changes_nothing()
    {
        var ledger = CopyLedger.Empty.Mint("one", "ada", Open(Three, cards: 2));

        // One is left and this opening needs two.
        var soldOut = Assert.Throws<PrintRunSoldOutException>(() => ledger.Mint("two", "ada", Open(Three, cards: 2)));
        Assert.Equal(("gold", 3u), (soldOut.Card.Value, soldOut.RunSize));

        var repeated = Assert.Throws<OpeningAlreadyMintedException>(() => ledger.Mint("one", "ada", Open(Three)));
        Assert.Equal("one", repeated.OpeningId);

        Assert.Equal(2, ledger.Copies.Count);
        Assert.Equal(3u, Assert.Single(ledger.Mint("two", "ada", Open(Three)).FindOpening("two")).Number);
    }

    [Fact]
    public void A_ledger_rebuilt_from_its_copies_carries_on()
    {
        var ledger = CopyLedger.Empty.Mint("one", "ada", Open(Three, cards: 2));

        // In any order, as a save might return them.
        var restored = CopyLedger.From(ledger.Copies.Reverse());

        Assert.Equal(3u, Assert.Single(restored.Mint("two", "ada", Open(Three)).FindOpening("two")).Number);
    }

    [Fact]
    public void A_renamed_card_carries_on_from_the_last_number()
    {
        var ledger = CopyLedger.Empty
            .Mint("one", "ada", Open(Three))
            .Mint("two", "ada", Open(Three, "gold-v2", "gold"))
            .Mint("three", "ada", Open(Three, "gold-v2", "gold"));

        Assert.Equal(new[] { "gold #1 of 3", "gold-v2 #2 of 3", "gold-v2 #3 of 3" }, ledger.Copies.Select(copy => copy.ToString()));
        Assert.Throws<PrintRunSoldOutException>(() => ledger.Mint("four", "ada", Open(Three, "gold-v2", "gold")));
    }

    [Fact]
    public void One_number_under_two_ids_of_a_card_is_refused()
    {
        var ledger = CopyLedger.Empty.Mint("one", "ada", Open(Three)).Mint("two", "ada", Open(Three, "gold-v2"));

        var error = Assert.Throws<InvalidOperationException>(() => ledger.Mint("three", "ada", Open(Three, "gold-v2", "gold")));

        Assert.Contains("more than one", error.Message);
    }

    [Fact]
    public void A_print_run_cannot_change_once_copies_exist()
    {
        var limited = CopyLedger.Empty.Mint("one", "ada", Open(Three));
        var unlimited = CopyLedger.Empty.Mint("one", "ada", Open(PrintRun.Unlimited));

        Assert.Contains("limited to 3", Assert.Throws<InvalidOperationException>(() => limited.Mint("two", "ada", Open(PrintRun.Limited(5000)))).Message);
        Assert.Contains("unlimited", Assert.Throws<InvalidOperationException>(() => unlimited.Mint("two", "ada", Open(Three))).Message);

        // Taking it away only stops new numbers.
        Assert.Single(limited.Mint("two", "ada", Open(null)).Copies);
    }

    [Fact]
    public void A_save_that_contradicts_itself_is_refused()
    {
        var gold = new CardId("gold");
        var one = new MintedCopy(gold, 1, 3, "ada", "one", 0);

        Assert.Throws<ArgumentException>(() => CopyLedger.From(new[] { one, new MintedCopy(gold, 1, 3, "grace", "two", 0) }));
        Assert.Throws<ArgumentException>(() => CopyLedger.From(new[] { one, new MintedCopy(gold, 2, 5, "grace", "two", 0) }));
        Assert.Throws<ArgumentNullException>(() => CopyLedger.From(new[] { one, null! }));
        Assert.Throws<ArgumentNullException>(() => CopyLedger.From(null!));
    }

    [Fact]
    public void A_copy_that_could_not_exist_is_refused()
    {
        var gold = new CardId("gold");

        Assert.Throws<ArgumentOutOfRangeException>(() => new MintedCopy(gold, 0, 3, "ada", "one", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MintedCopy(gold, 4, 3, "ada", "one", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MintedCopy(gold, 1, 3, "ada", "one", -1));
        Assert.Throws<ArgumentException>(() => new MintedCopy(default, 1, 3, "ada", "one", 0));
        Assert.Throws<ArgumentException>(() => new MintedCopy(gold, 1, 3, " ", "one", 0));
        Assert.Throws<ArgumentException>(() => CopyLedger.Empty.Mint("", "ada", Open(Three)));
        Assert.Throws<ArgumentNullException>(() => CopyLedger.Empty.Mint("one", "ada", null!));
    }

    private static OpeningResult Open(PrintRun? run, string id = "gold", string? previousId = null, int cards = 1)
    {
        var previous = previousId is null ? null : new[] { new CardId(previousId) };
        var rare = new Rarity("rare");
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("rare")
            .AddSet("base", "Base", set => _ = run is { } limit
                ? set.AddCard(new CardId(id), "Gold", rare, limit, previousIds: previous)
                : set.AddCard(new CardId(id), "Gold", rare, previousIds: previous))
            .Build();

        var builder = new PackDefinitionBuilder(catalogue, "Pack");
        var pool = builder.Pool("all", CardFilter.Any.Rarity(rare));

        for (var slot = 0; slot < cards; slot++)
        {
            builder.AddSlot($"slot {slot}", pool);
        }

        return PackOpener.Open(builder.Build(), OpeningContext.Empty, RandomSources.AlwaysLowest);
    }
}
