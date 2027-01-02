using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Minting;
using Fortuitous.Trading;

namespace Fortuitous.Tests.Trading;

/// <summary>Describing a trade, and checking it without a database.</summary>
public sealed class TradeTests
{
    private static readonly CardId Common = new("common");
    private static readonly CardId Gold = new("gold");

    [Fact]
    public void A_trade_lists_what_each_player_gives()
    {
        var trade = Trade.Between("ada", "ben")
            .GivesCopy("ben", Gold, 47)
            .Gives("ben", Gold)
            .Gives("ada", Common)
            .Gives("ada", Common, 2)
            .Build();

        Assert.Equal(("ada", "ben"), (trade.FirstPlayerId, trade.SecondPlayerId));
        Assert.Equal("ada gives 3 x common; ben gives 1 x gold, gold #47", trade.ToString());
        Assert.Equal(new uint?[] { null, 47 }, trade.GivenBy("ben").Select(item => item.Number));
        Assert.Equal(new[] { 3, 1, 1 }, trade.Items.Select(item => item.Count));
        Assert.Throws<ArgumentException>(() => trade.GivenBy("cat"));
    }

    [Fact]
    public void One_side_may_give_nothing()
    {
        var gift = Trade.Between("ada", "ben").Gives("ada", Common).Build();

        Assert.Empty(gift.GivenBy("ben"));
        Assert.Equal("ada gives 1 x common; ben gives nothing", gift.ToString());
        Assert.Empty(gift.FindProblems("ben", CardCollections.Empty));
    }

    [Fact]
    public void A_trade_that_makes_no_sense_cannot_be_written_down()
    {
        Assert.Throws<ArgumentException>(() => Trade.Between("ada", " "));
        Assert.Throws<ArgumentException>(() => Trade.Between(null!, "ben"));
        Assert.Throws<ArgumentException>(() => Trade.Between("ada", "ada"));
        Assert.Throws<InvalidOperationException>(() => Trade.Between("ada", "ben").Build());

        var builder = Trade.Between("ada", "ben").GivesCopy("ada", Gold, 1).Gives("ada", Common, int.MaxValue);
        Assert.Throws<ArgumentException>(() => builder.Gives("cat", Common));
        Assert.Throws<ArgumentException>(() => builder.Gives("ada", default));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Gives("ada", Common, 0));
        Assert.Throws<OverflowException>(() => builder.Gives("ada", Common));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.GivesCopy("ada", Gold, 0));
        Assert.Throws<ArgumentException>(() => builder.GivesCopy("ada", Gold, 1));
        Assert.Throws<ArgumentException>(() => builder.GivesCopy("ben", Gold, 1));
    }

    [Theory]
    [InlineData(3, 0, null)]
    [InlineData(4, 0, TradeProblemKind.NotEnoughCopies)]
    [InlineData(2, 1, null)]
    [InlineData(3, 1, TradeProblemKind.NotEnoughCopies)]
    public void A_player_cannot_give_more_than_they_have(int plain, int numbered, TradeProblemKind? expected)
    {
        var builder = Trade.Between("ada", "ben").Gives("ada", Gold, plain);

        if (numbered > 0)
        {
            builder.GivesCopy("ada", Gold, 7);
        }

        var problems = builder.Build().FindProblems("ada", Owning(Gold, 3), numbered > 0 ? [Copy("ada", 7)] : null);

        Assert.Equal(expected, problems.Count == 0 ? null : Assert.Single(problems).Kind);
    }

    /// <remarks>Two copies, one of them numbered: a card from before the game began numbering.</remarks>
    [Fact]
    public void Giving_a_numbered_copy_means_saying_which()
    {
        var copies = new[] { Copy("ada", 7), Copy("ben", 8) };
        var one = Trade.Between("ada", "ben").Gives("ada", Gold).Build();
        var two = Trade.Between("ada", "ben").Gives("ada", Gold, 2).Build();
        var both = Trade.Between("ada", "ben").Gives("ada", Gold).GivesCopy("ada", Gold, 7).Build();

        Assert.Empty(one.FindProblems("ada", Owning(Gold, 2), copies));
        Assert.Empty(both.FindProblems("ada", Owning(Gold, 2), copies));

        var problem = Assert.Single(two.FindProblems("ada", Owning(Gold, 2), copies));
        Assert.Equal((TradeProblemKind.NumberNeeded, "ada", Gold, null), (problem.Kind, problem.PlayerId, problem.Card, problem.Number));
        Assert.Contains("does not say which", problem.ToString());
    }

    [Fact]
    public void A_player_cannot_give_somebody_elses_copy()
    {
        var trade = Trade.Between("ada", "ben").GivesCopy("ada", Gold, 8).Build();

        var problem = Assert.Single(trade.FindProblems("ada", Owning(Gold, 1), [Copy("ada", 7), Copy("ben", 8)]));
        Assert.Equal((TradeProblemKind.CopyNotHeld, 8u), (problem.Kind, problem.Number));

        // Not told about any copies, it cannot say that this one is theirs.
        Assert.Equal(TradeProblemKind.CopyNotHeld, Assert.Single(trade.FindProblems("ada", Owning(Gold, 1))).Kind);
        Assert.Throws<ArgumentNullException>(() => trade.FindProblems("ada", null!));
    }

    [Fact]
    public void A_refusal_says_everything_that_is_wrong()
    {
        var trade = Trade.Between("ada", "ben").Gives("ada", Common).GivesCopy("ada", Gold, 8).Build();
        var refused = new TradeRefusedException(trade.FindProblems("ada", CardCollections.Empty));

        Assert.Equal(2, refused.Problems.Count);
        Assert.Equal("The trade cannot go ahead: 'ada' does not have enough of 'common'; 'ada' does not have 'gold' #8.", refused.Message);
        Assert.Throws<ArgumentNullException>(() => new TradeRefusedException(null!));
    }

    private static ICardCollection Owning(CardId card, int count) =>
        CardCollections.FromCounts([new KeyValuePair<CardId, int>(card, count)]);

    private static MintedCopy Copy(string playerId, uint number) => new(Gold, number, 500, playerId, $"opening-{number}", 0);
}
