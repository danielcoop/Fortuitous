using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.Cards;

/// <summary>
/// Set scoping and rarity-ladder filtering (ARCHITECTURE §2.5, §4.1). Both are invisible
/// against single-set content, which is why this file uses a two-set catalogue.
/// </summary>
public class CardFilterTests
{
    [Fact]
    public void An_unscoped_filter_spans_every_set()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any.Rarity("rare").SelectFrom(catalogue);

        // The failure mode set scoping exists to prevent: a pack drawing from a set it has
        // nothing to do with.
        Assert.Equal(new[] { "charizard", "blastoise", "feraligatr" }, Ids(matched));
    }

    [Fact]
    public void Scoping_to_a_set_keeps_other_sets_out()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare").SelectFrom(catalogue);

        Assert.Equal(new[] { "charizard", "blastoise" }, Ids(matched));
    }

    [Fact]
    public void Sets_accumulate_as_alternatives()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .FromSet(TestContent.OtherSetId)
            .Rarity("mythic")
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "mewtwo", "lugia" }, Ids(matched));
    }

    [Fact]
    public void Naming_a_set_twice_changes_nothing()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var once = CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare");

        Assert.Equal(Ids(once.SelectFrom(catalogue)), Ids(once.FromSet(TestContent.SetId).SelectFrom(catalogue)));
    }

    [Fact]
    public void Rare_or_better_walks_the_ladder()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any.FromSet(TestContent.SetId).RarityAtLeast("rare").SelectFrom(catalogue);

        Assert.Equal(new[] { "charizard", "blastoise", "mewtwo" }, Ids(matched));
    }

    [Fact]
    public void A_comparison_never_reaches_an_unranked_tier()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        // "promo" is off the ladder, so "common or better" — the widest comparison there is —
        // still excludes it. A promo can only enter a pool that names it.
        var matched = CardFilter.Any.FromSet(TestContent.SetId).RarityAtLeast("common").SelectFrom(catalogue);

        Assert.DoesNotContain("base-promo", Ids(matched));
    }

    [Fact]
    public void An_unranked_tier_is_reachable_by_naming_it()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any.FromSet(TestContent.SetId).Rarity("promo").SelectFrom(catalogue);

        Assert.Equal(new[] { "base-promo" }, Ids(matched));
    }

    [Fact]
    public void A_comparison_and_a_named_tier_combine_as_alternatives()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        // The documented shape of "anything good, and promos too".
        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .RarityAtLeast("rare")
            .Rarity("promo")
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "charizard", "blastoise", "mewtwo", "base-promo" }, Ids(matched));
    }

    [Fact]
    public void A_range_is_inclusive_at_both_ends()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .RarityBetween("uncommon", "rare")
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "pikachu", "charizard", "blastoise" }, Ids(matched));
    }

    [Fact]
    public void Naming_several_tiers_at_once_matches_any_of_them()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .Rarity("common", "mythic")
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "bulbasaur", "charmander", "mewtwo" }, Ids(matched));
    }

    [Fact]
    public void Matching_preserves_catalogue_authoring_order()
    {
        var catalogue = TestContent.TwoSetCatalogue();

        var matched = CardFilter.Any.SelectFrom(catalogue);

        // Pool order is load-bearing for determinism, so a filter must never reorder content.
        Assert.Equal(Ids(catalogue.Cards), Ids(matched));
    }

    [Fact]
    public void A_filter_is_immutable()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var rares = CardFilter.Any.FromSet(TestContent.SetId).Rarity("rare");

        var widened = rares.Rarity("mythic");

        Assert.Equal(new[] { "charizard", "blastoise" }, Ids(rares.SelectFrom(catalogue)));
        Assert.Equal(new[] { "charizard", "blastoise", "mewtwo" }, Ids(widened.SelectFrom(catalogue)));
    }

    [Fact]
    public void A_pool_from_a_filter_that_matches_nothing_fails_loudly()
    {
        // Every name here is one the catalogue knows; it is the combination that is empty. A name
        // it does not know is reported differently, and is UnknownNameTests' subject.
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common", "mythic")
            .AddSet("small", "Small", set => set.AddCard("one", "One", "common"))
            .Build();
        var builder = new PackDefinitionBuilder(catalogue, "Impossible");

        var error = Assert.Throws<ArgumentException>(
            () => builder.Pool("empty", CardFilter.Any.FromSet("small").Rarity("mythic")));

        Assert.Contains("no cards", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_filter_describes_itself_for_diagnostics()
    {
        var filter = CardFilter.Any.FromSet("base").RarityAtLeast("rare").Rarity("promo");

        Assert.Equal("set 'base', rarity 'rare' or better or 'promo'", filter.ToString());
    }

    [Fact]
    public void Packs_scoped_to_a_set_never_draw_from_another()
    {
        var catalogue = TestContent.TwoSetCatalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Base Booster");

        var pack = builder
            .AddSlots(2, "common", builder.Pool("common", CardFilter.Any.FromSet(TestContent.SetId).Rarity("common")))
            .AddSlot("rare", builder.Pool("rare", CardFilter.Any.FromSet(TestContent.SetId).RarityAtLeast("rare")))
            .Build();

        for (ulong seed = 0; seed < 50; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));

            Assert.All(result.Cards, c => Assert.Equal(TestContent.SetId, c.Card.Set.Value));
        }
    }

    // --- Variant and tag axes (M6 API review; M5-FINDINGS 2 and 3) -----------------------

    /// <summary>
    /// The measurement that put these axes in M6: rarity alone reaches every foil too.
    /// </summary>
    [Fact]
    public void Rarity_alone_matches_the_foils_as_well()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any.FromSet(TestContent.SetId).Rarity("common").SelectFrom(catalogue);

        // Four printings for two cards. In a real set this was 162 for 81 (M5-FINDINGS 2).
        Assert.Equal(
            new[] { "bulbasaur", "bulbasaur-foil", "charmander", "charmander-foil" },
            Ids(matched));
    }

    [Fact]
    public void Base_printings_are_the_ones_without_a_descriptor()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .Rarity("common")
            .WithoutVariant()
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "bulbasaur", "charmander" }, Ids(matched));
    }

    [Fact]
    public void A_named_variant_excludes_the_base_printing()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any.FromSet(TestContent.SetId).Variant("foil").SelectFrom(catalogue);

        // A foil slot of any rarity — the shape of the real product's foil slot.
        Assert.Equal(new[] { "bulbasaur-foil", "charmander-foil", "pikachu-foil" }, Ids(matched));
    }

    [Fact]
    public void Variants_accumulate_as_alternatives()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .Variant("foil")
            .Variant("etched-foil")
            .SelectFrom(catalogue);

        Assert.Equal(
            new[] { "bulbasaur-foil", "charmander-foil", "pikachu-foil", "charizard-etched" },
            Ids(matched));
    }

    [Fact]
    public void A_named_variant_and_the_base_printing_combine_on_one_axis()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .Rarity("rare")
            .WithoutVariant()
            .Variant("etched-foil")
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "charizard", "charizard-etched" }, Ids(matched));
    }

    [Fact]
    public void Tags_select_a_cycle_the_rarity_ladder_cannot_see()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any.FromSet(TestContent.SetId).Tagged("spring").SelectFrom(catalogue);

        Assert.Equal(new[] { "plains-spring", "forest-spring" }, Ids(matched));
    }

    [Fact]
    public void Tags_accumulate_as_alternatives_never_as_a_conjunction()
    {
        var catalogue = TestContent.VariantCatalogue();

        var either = CardFilter.Any.Tagged("spring", "winter").SelectFrom(catalogue);

        // "land" and "spring" both appear on plains-spring, but naming both still means
        // *either* — every method on CardFilter adds an alternative within its axis, and tags
        // are no exception. An AND-ing form would be a new design decision.
        var bothNamed = CardFilter.Any.Tagged("land").Tagged("winter").SelectFrom(catalogue);

        Assert.Equal(new[] { "plains-spring", "plains-winter", "forest-spring" }, Ids(either));
        Assert.Equal(new[] { "plains-spring", "plains-winter", "forest-spring" }, Ids(bothNamed));
    }

    [Fact]
    public void The_axes_are_anded_together()
    {
        var catalogue = TestContent.VariantCatalogue();

        var matched = CardFilter.Any
            .FromSet(TestContent.SetId)
            .Rarity("land")
            .Tagged("spring")
            .WithoutVariant()
            .SelectFrom(catalogue);

        Assert.Equal(new[] { "plains-spring", "forest-spring" }, Ids(matched));
    }

    [Fact]
    public void Naming_no_variant_or_no_tag_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Variant());
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Tagged());
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Tagged("spring", "  "));
    }

    [Fact]
    public void A_filter_over_every_axis_describes_itself()
    {
        var filter = CardFilter.Any
            .FromSet("base")
            .Rarity("common")
            .WithoutVariant()
            .Tagged("starter");

        Assert.Equal("set 'base', rarity 'common', base printing, tagged 'starter'", filter.ToString());
    }

    private static string[] Ids(IReadOnlyList<CardDefinition> cards) =>
        cards.Select(c => c.Id.Value).ToArray();
}
