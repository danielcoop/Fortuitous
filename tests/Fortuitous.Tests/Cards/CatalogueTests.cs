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

        // A persisted collection holding the old id keeps working after a rename.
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
        // This is the silent failure: 'charizard' retired, then reused for a different card.
        // Without this check, persisted collections would quietly hold the wrong card (§3.4).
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
        // Ordinal comparison makes these different cards, which a human reader would not expect.
        var catalogue = new CatalogueBuilder()
            .AddSet("s", "Set", set => set
                .AddCard("charizard", "Charizard", "rare")
                .AddCard("Charizard", "Charizard Alt", "rare"))
            .Build();

        var diagnostic = Assert.Single(catalogue.Diagnostics);
        Assert.Equal("CaseOnlyIdCollision", diagnostic.Code);
    }

    /// <summary>
    /// ARCHITECTURE §12 Q1, resolved: abstract card ids get a diagnostic, not alias machinery.
    /// </summary>
    /// <remarks>
    /// The hazard is identical in kind to the card-id version — ordinal comparison over a
    /// human-written string — but the blast radius is not, which is why the answer differs. A
    /// reused card id silently changes what a player owns; a reused abstract card id merges two
    /// groupings in a consumer's UI, because core never consults the value at all.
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

    /// <summary>One family legitimately spans many printings, which must stay silent.</summary>
    /// <remarks>
    /// Generated variants inherit their base card's abstract id, so the ordinary case is many
    /// printings sharing one spelling. A diagnostic that fired on that would fire on almost all
    /// real content, and a diagnostic people learn to ignore protects nobody.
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

    /// <summary>Naming a family after its base printing is convention, not a mistake.</summary>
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

    /// <summary>The typo that is otherwise invisible in the content and at runtime.</summary>
    /// <remarks>
    /// A card authored "comon" is accepted as an unranked tier, never satisfies a comparison
    /// filter, and is simply never drawn — no exception and no empty pool, because the real
    /// commons are still in the catalogue. That is precisely what a load-time suspicion is for.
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
    /// One line per tier, not one per card — and the count is what tells a side tier from a typo.
    /// </summary>
    /// <remarks>
    /// Fifty basic lands reported fifty times would teach the reader to skip the list, which is
    /// how a diagnostic stops protecting anyone. Reporting each distinct tier once, with how many
    /// printings use it, keeps a legitimate side tier to a single line and makes the typo stand
    /// out by carrying one printing where the side tier carries dozens.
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

    /// <summary>An empty ladder means every tier is unranked by design, so nothing is suspicious.</summary>
    /// <remarks>
    /// Reporting every rarity in a catalogue that declared no ladder would be reporting the
    /// configuration back to the person who chose it.
    /// </remarks>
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

    /// <summary>The diagnostic reports; it never rejects. Unranked tiers stay legitimate.</summary>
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
        // Culture-sensitive comparison would order pools differently by locale, breaking
        // reproducibility (§3.1, §5.3).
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
        // Variants are separate definitions, not an orthogonal axis (§2.2), grouped by a flat
        // abstract-card link shared with reprints (§2.3).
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
