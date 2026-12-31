using Fortuitous.Cards;

namespace Fortuitous.Tests.Cards;

/// <summary>
/// Load-time validation and alias resolution (ARCHITECTURE §3.4, §7.1).
/// </summary>
public class CatalogueTests
{
    [Fact]
    public void Cards_are_exposed_in_authoring_order()
    {
        var catalogue = TestContent.Catalogue();

        // Authoring order feeds pool order, which the determinism contract depends on (§5.3).
        Assert.Equal(
            new[] { "bulbasaur", "charmander", "squirtle", "pikachu", "machop", "charizard", "blastoise", "mewtwo" },
            catalogue.Cards.Select(c => c.Id.Value));
    }

    [Fact]
    public void Duplicate_card_ids_are_rejected()
    {
        var builder = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("dup", "First", "common")
                .AddCard("dup", "Second", "common"));

        var error = Assert.Throws<CatalogueValidationException>(() => builder.Build());
        Assert.Contains("Duplicate card id", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_retired_id_resolves_to_the_current_card()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard-base", "Charizard", "rare", previousIds: new[] { "charizard" }))
            .Build();

        // A stored collection holding the old id keeps working after a rename.
        Assert.True(catalogue.TryGetCard(new CardId("charizard"), out var card));
        Assert.Equal("charizard-base", card.Id.Value);
    }

    [Fact]
    public void Explicit_resolution_reports_redirection()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard-base", "Charizard", "rare", previousIds: new[] { "charizard" }))
            .Build();

        var redirected = catalogue.Resolve(new CardId("charizard"));
        Assert.True(redirected.Found);
        Assert.True(redirected.WasRedirected);
        Assert.Equal("charizard-base", redirected.CanonicalId.Value);

        var direct = catalogue.Resolve(new CardId("charizard-base"));
        Assert.True(direct.Found);
        Assert.False(direct.WasRedirected);
    }

    [Fact]
    public void An_unknown_id_resolves_to_not_found()
    {
        var catalogue = TestContent.Catalogue();

        Assert.False(catalogue.TryGetCard(new CardId("nope"), out _));
        Assert.False(catalogue.Resolve(new CardId("nope")).Found);
    }

    [Fact]
    public void An_alias_colliding_with_a_live_id_is_rejected()
    {
        // 'charizard' was retired and then reused for a different card. Without this check, stored
        // collections would silently hold the wrong card (§3.4).
        var builder = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard", "Some Other Card", "common")
                .AddCard("charizard-base", "Charizard", "rare", previousIds: new[] { "charizard" }));

        var error = Assert.Throws<CatalogueValidationException>(() => builder.Build());
        Assert.Contains("never be reused", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_alias_claimed_by_two_cards_is_rejected()
    {
        var builder = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("a", "A", "common", previousIds: new[] { "old" })
                .AddCard("b", "B", "common", previousIds: new[] { "old" }));

        var error = Assert.Throws<CatalogueValidationException>(() => builder.Build());
        Assert.Contains("claimed by both", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Case_only_id_collisions_are_reported_as_a_diagnostic_not_an_error()
    {
        // Comparison is ordinal, so these are different cards, which a person would not expect.
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard", "Charizard", "rare")
                .AddCard("Charizard", "Charizard Alt", "rare"))
            .Build();

        var diagnostic = Assert.Single(catalogue.Diagnostics);
        Assert.Equal("CaseOnlyIdCollision", diagnostic.Code);
    }

    /// <summary>
    /// Abstract card ids that differ only by case get a diagnostic, and have no aliases
    /// (ARCHITECTURE §2.3).
    /// </summary>
    /// <remarks>
    /// A reused card id silently changes what a player owns. A reused abstract card id only merges
    /// two groups in a consumer's UI, because core never reads it.
    /// </remarks>
    [Fact]
    public void Case_only_abstract_card_collisions_are_reported_as_a_diagnostic()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("a", "Charizard", "rare", abstractCard: "charizard")
                .AddCard("b", "Charizard", "rare", variant: "foil", abstractCard: "Charizard"))
            .Build();

        var diagnostic = Assert.Single(catalogue.Diagnostics);
        Assert.Equal("CaseOnlyAbstractCardCollision", diagnostic.Code);
        Assert.Contains("differ only by case", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>Many printings can share one abstract id, which must not be reported.</summary>
    /// <remarks>
    /// Generated variants inherit their base card's abstract id, so almost all real content does
    /// this.
    /// </remarks>
    [Fact]
    public void An_abstract_card_shared_by_many_printings_is_not_a_diagnostic()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("a", "Charizard", "rare", abstractCard: "charizard")
                .AddCard("b", "Charizard", "rare", variant: "foil", abstractCard: "charizard")
                .AddCard("c", "Charizard", "rare", variant: "etched", abstractCard: "charizard"))
            .Build();

        Assert.Empty(catalogue.Diagnostics);
    }

    /// <summary>Naming a group after its base printing is normal.</summary>
    [Fact]
    public void An_abstract_card_matching_a_card_id_is_not_a_diagnostic()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard", "Charizard", "rare", abstractCard: "charizard"))
            .Build();

        Assert.Empty(catalogue.Diagnostics);
    }

    /// <summary>The pair is reported once, however many printings carry the misspelling.</summary>
    [Fact]
    public void A_case_only_abstract_card_collision_is_reported_once()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("a", "Charizard", "rare", abstractCard: "charizard")
                .AddCard("b", "Charizard", "rare", variant: "foil", abstractCard: "Charizard")
                .AddCard("c", "Charizard", "rare", variant: "etched", abstractCard: "Charizard"))
            .Build();

        Assert.Single(catalogue.Diagnostics);
    }

    /// <summary>A misspelt rarity is reported, because nothing else would show it.</summary>
    /// <remarks>
    /// A card authored "comon" is accepted as an unranked tier, never matches a comparison filter,
    /// and is never drawn. Nothing throws and no pool is empty, because the real commons are still
    /// in the catalogue.
    /// </remarks>
    [Fact]
    public void A_rarity_absent_from_the_ladder_is_reported()
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare")
            .AddSet("s", "Set", set => set
                .AddCard("a", "A", "common")
                .AddCard("b", "B", "comon"))
            .Build();

        var diagnostic = Assert.Single(catalogue.Diagnostics);
        Assert.Equal("RarityNotOnLadder", diagnostic.Code);
        Assert.Contains("'comon'", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("1 printing", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("'b'", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Each unranked tier is reported once, with a count of its cards.
    /// </summary>
    /// <remarks>
    /// Fifty basic lands reported fifty times would teach people to skip the list. The count also
    /// helps to tell a side tier, with dozens of printings, from a typo, which usually has one.
    /// </remarks>
    [Fact]
    public void Off_ladder_rarities_are_reported_once_per_tier_with_a_count()
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common", "rare")
            .AddSet("s", "Set", set => set
                .AddCard("l1", "Plains", "land")
                .AddCard("l2", "Island", "land")
                .AddCard("l3", "Forest", "land")
                .AddCard("typo", "Oops", "comon"))
            .Build();

        Assert.Equal(2, catalogue.Diagnostics.Count);

        var land = Assert.Single(catalogue.Diagnostics, d => d.Message.Contains("'land'", StringComparison.Ordinal));
        Assert.Contains("3 printings", land.Message, StringComparison.Ordinal);

        var typo = Assert.Single(catalogue.Diagnostics, d => d.Message.Contains("'comon'", StringComparison.Ordinal));
        Assert.Contains("1 printing", typo.Message, StringComparison.Ordinal);
    }

    /// <summary>A tier differing from a ladder entry only by case is never deliberate.</summary>
    [Fact]
    public void A_rarity_differing_from_a_ladder_tier_only_by_case_says_so()
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common", "rare")
            .AddSet("s", "Set", set => set.AddCard("a", "A", "Common"))
            .Build();

        var diagnostic = Assert.Single(catalogue.Diagnostics);
        Assert.Equal("RarityNotOnLadder", diagnostic.Code);
        Assert.Contains("only by case", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("'common'", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// With an empty ladder every tier is unranked by design, so nothing is reported.
    /// </summary>
    [Fact]
    public void A_catalogue_with_no_ladder_reports_no_rarity_diagnostics()
    {
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("a", "A", "common")
                .AddCard("b", "B", "whatever"))
            .Build();

        Assert.Empty(catalogue.Diagnostics);
    }

    /// <summary>
    /// The diagnostic never rejects content, because an unranked tier is allowed.
    /// </summary>
    [Fact]
    public void An_off_ladder_rarity_is_still_usable_content()
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common", "rare")
            .AddSet("s", "Set", set => set.AddCard("p", "Promo", "promo"))
            .Build();

        Assert.NotEmpty(catalogue.Diagnostics);
        Assert.Single(catalogue.Cards);
        Assert.False(catalogue.RarityLadder.IsRanked(new Rarity("promo")));
    }

    [Fact]
    public void Clean_content_produces_no_diagnostics()
    {
        Assert.Empty(TestContent.Catalogue().Diagnostics);
    }

    [Fact]
    public void Malformed_ids_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new CardId(""));
        Assert.Throws<ArgumentException>(() => new CardId(" leading"));
        Assert.Throws<ArgumentException>(() => new CardId("trailing "));
        Assert.Throws<ArgumentNullException>(() => new CardId(null!));
    }

    [Fact]
    public void Ids_compare_ordinally()
    {
        // Culture-sensitive comparison would order pools differently in different locales (§3.1,
        // §5.3).
        Assert.NotEqual(new CardId("charizard"), new CardId("Charizard"));
        Assert.Equal(new CardId("charizard"), new CardId("charizard"));
        Assert.True(string.CompareOrdinal("Z", "a") < 0);
        Assert.True(new CardId("Z").CompareTo(new CardId("a")) < 0);
    }

    [Fact]
    public void Optional_card_fields_default_to_empty_rather_than_null()
    {
        var card = TestContent.Catalogue().Cards[0];

        Assert.Null(card.Variant);
        Assert.Null(card.AbstractCard);
        Assert.Empty(card.Tags);
        Assert.Empty(card.PreviousIds);
    }

    [Fact]
    public void Variants_are_separate_printings_linked_by_abstract_card_id()
    {
        // Variants are separate definitions (§2.2), grouped by an abstract card id that reprints
        // share too (§2.3).
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard", "Charizard", "rare", abstractCard: "charizard")
                .AddCard("charizard-foil", "Charizard", "mythic", variant: "foil", abstractCard: "charizard"))
            .Build();

        var group = catalogue.Cards
            .Where(c => c.AbstractCard == new AbstractCardId("charizard"))
            .ToList();

        Assert.Equal(2, group.Count);
        Assert.Null(group[0].Variant);
        Assert.Equal("foil", group[1].Variant!.Value.Value);
        Assert.NotEqual(group[0].Rarity, group[1].Rarity);
    }
}
