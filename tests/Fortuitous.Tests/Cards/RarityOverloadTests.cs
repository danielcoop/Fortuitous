using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Cards;

/// <summary>
/// The <see cref="Rarity"/>-typed overloads on the authoring surface: identical to the string
/// forms, and refusing a default-constructed tier rather than treating it as "no tier".
/// </summary>
/// <remarks>
/// They exist so a consumer can keep tier names as constants in one place and get compile-time
/// safety — without a C# enum, whose renames would silently stop matching JSON content.
/// </remarks>
public class RarityOverloadTests
{
    private static class Tiers
    {
        public static readonly Rarity Common = new("common");
        public static readonly Rarity Rare = new("rare");
        public static readonly Rarity Mythic = new("mythic");
        public static readonly Rarity Promo = new("promo");
    }

    private static Catalogue Typed() => new CatalogueBuilder()
        .WithRarityLadder(Tiers.Common, Tiers.Rare, Tiers.Mythic)
        .AddSet("alpha", "Alpha", set => set
            .AddCard("a-common", "Common", Tiers.Common)
            .AddCard("a-rare", "Rare", Tiers.Rare)
            .AddCard("a-mythic", "Mythic", Tiers.Mythic)
            .AddCard("a-promo", "Promo", Tiers.Promo))
        .Build();

    private static Catalogue Untyped() => new CatalogueBuilder()
        .WithRarityLadder("common", "rare", "mythic")
        .AddSet("alpha", "Alpha", set => set
            .AddCard("a-common", "Common", "common")
            .AddCard("a-rare", "Rare", "rare")
            .AddCard("a-mythic", "Mythic", "mythic")
            .AddCard("a-promo", "Promo", "promo"))
        .Build();

    [Fact]
    public void A_typed_catalogue_is_the_same_catalogue()
    {
        var typed = Typed();
        var untyped = Untyped();

        Assert.Equal(untyped.RarityLadder.Ranked, typed.RarityLadder.Ranked);
        Assert.Equal(
            untyped.Cards.Select(card => (card.Id, card.Rarity)),
            typed.Cards.Select(card => (card.Id, card.Rarity)));
    }

    [Fact]
    public void Typed_filters_select_what_the_string_filters_select()
    {
        var catalogue = Typed();

        Assert.Equal(
            Ids(CardFilter.Any.Rarity("rare", "promo").SelectFrom(catalogue)),
            Ids(CardFilter.Any.Rarity(Tiers.Rare, Tiers.Promo).SelectFrom(catalogue)));
        Assert.Equal(
            Ids(CardFilter.Any.RarityAtLeast("rare").SelectFrom(catalogue)),
            Ids(CardFilter.Any.RarityAtLeast(Tiers.Rare).SelectFrom(catalogue)));
        Assert.Equal(
            Ids(CardFilter.Any.RarityBetween("common", "rare").SelectFrom(catalogue)),
            Ids(CardFilter.Any.RarityBetween(Tiers.Common, Tiers.Rare).SelectFrom(catalogue)));

        Assert.Equal(new[] { "a-rare", "a-mythic" }, Ids(CardFilter.Any.RarityAtLeast(Tiers.Rare).SelectFrom(catalogue)));
    }

    [Fact]
    public void A_default_tier_is_refused_everywhere()
    {
        // default(Rarity) is no tier at all. Accepting it as RarityBetween's maximum in
        // particular would quietly widen "common to rare" into "common or better".
        Assert.Throws<ArgumentException>(() => new CatalogueBuilder().WithRarityLadder(Tiers.Common, default));
        Assert.Throws<ArgumentException>(() => new CatalogueBuilder()
            .AddSet("alpha", "Alpha", set => set.AddCard("a-one", "One", default(Rarity))));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Rarity(Tiers.Common, default));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Rarity(Array.Empty<Rarity>()));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.RarityAtLeast(default(Rarity)));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.RarityBetween(default, Tiers.Rare));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.RarityBetween(Tiers.Common, default));
    }

    [Fact]
    public void The_ladder_does_not_alias_the_callers_array()
    {
        var ascending = new[] { Tiers.Common, Tiers.Rare };
        var builder = new CatalogueBuilder().WithRarityLadder(ascending);

        ascending[1] = Tiers.Mythic;

        Assert.Equal(new[] { Tiers.Common, Tiers.Rare }, builder.Build().RarityLadder.Ranked);
    }

    private static string[] Ids(IReadOnlyList<CardDefinition> cards) => cards.Select(c => c.Id.Value).ToArray();
}
