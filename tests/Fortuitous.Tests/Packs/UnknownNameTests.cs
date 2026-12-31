using Fortuitous.Cards;
using Fortuitous.Json;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Packs;

/// <summary>
/// A pool whose filter names something the catalogue does not hold is refused, and the error gives
/// the name (ARCHITECTURE §7.1).
/// </summary>
/// <remarks>
/// This matters most when <i>one</i> of several names is misspelt. The filter would still match the
/// others, and the pack would be missing a tier.
/// </remarks>
public class UnknownNameTests
{
    private static readonly CardFilter Base = CardFilter.Any.FromSet(TestContent.SetId);

    [Fact]
    public void One_misspelt_alternative_is_caught_even_though_the_others_match()
    {
        Refuses(Base.Rarity("common", "uncommmon"), "rarity 'uncommmon'");
        Refuses(Base.FromSet("bsae").Rarity("common"), "set 'bsae'");
        Refuses(Base.WithoutVariant().Variant("foli"), "variant 'foli'");
        Refuses(Base.Tagged("spring", "sprung"), "tag 'sprung'");
    }

    [Fact]
    public void A_comparison_against_an_unranked_tier_is_caught()
    {
        // "land" is a real rarity here, but off the ladder, so "land or better" matches nothing.
        Refuses(Base.Rarity("common").RarityAtLeast("land"), "rarity 'land' in a comparison");
        Refuses(Base.Rarity("common").RarityBetween("common", "land"), "rarity 'land' in a comparison");
    }

    [Fact]
    public void A_ranked_tier_no_card_has_yet_is_a_known_name()
    {
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder("common", "mythic")
            .AddSet("small", "Small", set => set.AddCard("one", "One", "common"))
            .Build();

        var pool = new CardPoolBuilder(catalogue, "p").AddAll(CardFilter.Any.Rarity("common", "mythic")).Build();

        Assert.Single(pool.Entries);
    }

    [Fact]
    public void An_off_ladder_tier_that_a_card_carries_is_a_known_name()
    {
        var pool = new CardPoolBuilder(TestContent.VariantCatalogue(), "p").AddAll(Base.Rarity("land")).Build();

        Assert.Equal(3, pool.Entries.Count);
    }

    [Fact]
    public void Asking_the_catalogue_a_question_is_not_an_error()
    {
        Assert.Empty(CardFilter.Any.Variant("foil").SelectFrom(TestContent.Catalogue()));
    }

    [Fact]
    public void A_document_reports_the_name_and_the_path()
    {
        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read("""
            {
              "schemaVersion": 1,
              "rarityLadder": ["common", "rare"],
              "sets": [{ "id": "s", "name": "S", "cards": [{ "id": "a", "name": "A", "rarity": "common" }] }],
              "packs": [{
                "name": "P",
                "pools": [{ "name": "all", "filter": { "rarities": ["common", "raer"] } }],
                "slots": [{ "name": "only", "pool": "all" }]
              }]
            }
            """));

        Assert.Contains("packs[0].pools[0]", error.Message);
        Assert.Contains("rarity 'raer'", error.Message);
    }

    [Fact]
    public void A_document_reports_malformed_text_with_its_path()
    {
        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read("""
            {
              "schemaVersion": 1,
              "sets": [{ "id": "s", "name": "S", "cards": [
                { "id": "a", "name": "A", "rarity": "common", "tags": ["fine", " padded"] }
              ] }]
            }
            """));

        Assert.Contains("sets[0].cards[0].tags[1]", error.Message);
    }

    private static void Refuses(CardFilter filter, string named)
    {
        var error = Assert.Throws<ArgumentException>(
            () => { new CardPoolBuilder(TestContent.VariantCatalogue(), "p").AddAll(filter); });

        Assert.Contains($"the filter names {named}", error.Message);
        Assert.NotEmpty(filter.SelectFrom(TestContent.VariantCatalogue()));
    }
}
