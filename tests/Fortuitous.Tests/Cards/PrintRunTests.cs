using Fortuitous.Cards;

namespace Fortuitous.Tests.Cards;

/// <summary>
/// A printing's print run: whether copies are told apart, and how many exist (ARCHITECTURE §2.4).
/// </summary>
public class PrintRunTests
{
    private static readonly SetId Alpha = new("alpha");
    private static readonly Rarity Mythic = new("mythic");
    private static readonly VariantDescriptor Foil = new("foil");

    [Fact]
    public void A_card_is_ordinary_unless_it_says_otherwise()
    {
        var card = new CardDefinition(new CardId("a"), "A", Alpha, Mythic, Foil);

        Assert.Null(card.PrintRun);
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(500u)]
    [InlineData(uint.MaxValue)]
    public void A_limited_run_carries_its_size(uint size)
    {
        var run = PrintRun.Limited(size);

        Assert.True(run.HasValue);
        Assert.True(run.IsLimited);
        Assert.Equal(size, run.Size);
        Assert.Equal($"limited to {size}", run.ToString());
    }

    [Fact]
    public void An_unlimited_run_has_no_size()
    {
        Assert.True(PrintRun.Unlimited.HasValue);
        Assert.False(PrintRun.Unlimited.IsLimited);
        Assert.Null(PrintRun.Unlimited.Size);
        Assert.Equal("unlimited", PrintRun.Unlimited.ToString());
    }

    [Fact]
    public void A_run_of_zero_is_refused()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => PrintRun.Limited(0));

        Assert.Contains("can never exist", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_default_run_is_refused_rather_than_read_as_unlimited()
    {
        Assert.False(default(PrintRun).HasValue);
        Assert.NotEqual(PrintRun.Unlimited, default);

        var error = Assert.Throws<ArgumentException>(
            () => new CardDefinition(new CardId("a"), "A", Alpha, Mythic, default(PrintRun)));

        Assert.Equal("printRun", error.ParamName);
    }

    [Fact]
    public void Runs_compare_by_kind_and_size()
    {
        Assert.True(PrintRun.Limited(5) == PrintRun.Limited(5));
        Assert.True(PrintRun.Limited(5) != PrintRun.Limited(6));
        Assert.True(PrintRun.Limited(5) != PrintRun.Unlimited);
        Assert.Equal(PrintRun.Limited(5).GetHashCode(), PrintRun.Limited(5).GetHashCode());
        Assert.False(PrintRun.Limited(5).Equals("limited to 5"));
    }

    [Fact]
    public void Each_printing_in_a_set_states_its_own()
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder(Mythic)
            .AddSet(Alpha, "Alpha", set => set
                .AddCard(new CardId("base"), "Pyre", Mythic, PrintRun.Limited(500), tags: new[] { new Tag("chase") })
                .AddCard(new CardId("foil"), "Pyre", Mythic, PrintRun.Limited(50), Foil)
                .AddCard(new CardId("plain"), "Moth", Mythic))
            .Build();

        Assert.Equal(PrintRun.Limited(500), catalogue.GetCard(new CardId("base")).PrintRun);
        Assert.Equal(new[] { new Tag("chase") }, catalogue.GetCard(new CardId("base")).Tags);
        Assert.Equal(PrintRun.Limited(50), catalogue.GetCard(new CardId("foil")).PrintRun);
        Assert.Equal(Foil, catalogue.GetCard(new CardId("foil")).Variant);
        Assert.Null(catalogue.GetCard(new CardId("plain")).PrintRun);
    }
}
