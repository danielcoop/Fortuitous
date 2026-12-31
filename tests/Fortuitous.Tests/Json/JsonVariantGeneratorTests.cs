using Fortuitous.Cards;
using Fortuitous.Json;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Variants generated when a document is loaded (ARCHITECTURE §2.2).
/// </summary>
/// <remarks>
/// Each variant is a separate card definition, and a document can declare them on the base card so
/// that nobody has to write each one out.
/// </remarks>
public class JsonVariantGeneratorTests
{
    [Fact]
    public void A_declared_variant_becomes_its_own_printing()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        Assert.True(catalogue.TryGetCard(new CardId("ignis-foil"), out var foil));
        Assert.Equal("foil", foil.Variant!.Value.Value);
        Assert.Equal("ignis", foil.Id.Value.Substring(0, 5));

        // A separate definition with its own id.
        Assert.True(catalogue.TryGetCard(new CardId("ignis"), out var basePrinting));
        Assert.Null(basePrinting.Variant);
    }

    [Fact]
    public void Generated_printings_follow_their_base_card_in_authoring_order()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        // This order becomes pool order, which feeds selection (§5.3). Variants come straight after
        // their base card.
        Assert.Equal(
            new[] { "a-one", "ignis", "ignis-foil", "ignis-aa" },
            catalogue.Cards.Select(c => c.Id.Value));
    }

    [Fact]
    public void The_id_suffix_defaults_to_the_variant_name()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        // The id comes from the base card's id, so nobody has to write it for each variant.
        Assert.True(catalogue.TryGetCard(new CardId("ignis-foil"), out _));
    }

    [Fact]
    public void An_explicit_id_suffix_overrides_the_default()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        Assert.True(catalogue.TryGetCard(new CardId("ignis-aa"), out var altArt));
        Assert.Equal("alt-art", altArt.Variant!.Value.Value);
    }

    [Fact]
    public void Variants_inherit_the_abstract_card_link()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        catalogue.TryGetCard(new CardId("ignis"), out var basePrinting);
        catalogue.TryGetCard(new CardId("ignis-foil"), out var foil);
        catalogue.TryGetCard(new CardId("ignis-aa"), out var altArt);

        // Every printing points at the same abstract card (§2.3).
        Assert.Equal("ignis", basePrinting.AbstractCard!.Value.Value);
        Assert.Equal("ignis", foil.AbstractCard!.Value.Value);
        Assert.Equal("ignis", altArt.AbstractCard!.Value.Value);
    }

    [Fact]
    public void Variants_inherit_name_rarity_and_tags_unless_overridden()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        catalogue.TryGetCard(new CardId("ignis-foil"), out var foil);
        catalogue.TryGetCard(new CardId("ignis-aa"), out var altArt);

        Assert.Equal("Ignis, the First Flame", foil.Name);
        Assert.Equal("mythic", foil.Rarity.Value);
        Assert.Equal(new[] { new Tag("chase") }, foil.Tags);

        // The alt art overrode only its name.
        Assert.Equal("Ignis (Alternate Art)", altArt.Name);
        Assert.Equal("mythic", altArt.Rarity.Value);
    }

    [Fact]
    public void Variants_never_inherit_previous_ids()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        catalogue.TryGetCard(new CardId("ignis"), out var basePrinting);
        catalogue.TryGetCard(new CardId("ignis-foil"), out var foil);

        // If every variant copied the old ids, several printings would claim the same one (§3.4),
        // and the catalogue would refuse to build.
        Assert.Equal(new[] { "ignis-old" }, basePrinting.PreviousIds.Select(i => i.Value));
        Assert.Empty(foil.PreviousIds);
    }

    [Fact]
    public void A_variant_can_declare_its_own_previous_ids()
    {
        var json = """
        { "schemaVersion": 1, "rarityLadder": ["mythic"],
          "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
            { "id": "ignis", "name": "Ignis", "rarity": "mythic",
              "variants": [ { "variant": "foil", "previousIds": ["ignis-premium"] } ] } ] } ] }
        """;

        var catalogue = JsonContent.Read(json).Catalogue;

        // A renamed variant still resolves through its own alias, so a collection saved before
        // the rename keeps working.
        Assert.True(catalogue.TryGetCard(new CardId("ignis-premium"), out var resolved));
        Assert.Equal("ignis-foil", resolved.Id.Value);
    }

    [Fact]
    public void A_variant_of_a_variant_is_refused()
    {
        var json = """
        { "schemaVersion": 1, "rarityLadder": ["mythic"],
          "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
            { "id": "ignis-foil", "name": "Ignis", "rarity": "mythic", "variant": "foil",
              "variants": [ { "variant": "alt-art" } ] } ] } ] }
        """;

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        // Variants are generated from a base printing only, never from another variant.
        Assert.Contains("chain", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_variant_with_no_descriptor_is_refused()
    {
        var json = """
        { "schemaVersion": 1, "rarityLadder": ["mythic"],
          "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
            { "id": "ignis", "name": "Ignis", "rarity": "mythic",
              "variants": [ { "idSuffix": "-foil" } ] } ] } ] }
        """;

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        Assert.Contains("variants[0].variant", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_variants_colliding_on_a_generated_id_are_caught()
    {
        var json = """
        { "schemaVersion": 1, "rarityLadder": ["mythic"],
          "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
            { "id": "ignis", "name": "Ignis", "rarity": "mythic",
              "variants": [ { "variant": "foil" }, { "variant": "etched", "idSuffix": "-foil" } ] } ] } ] }
        """;

        // The duplicate check covers generated ids too.
        Assert.Throws<CatalogueValidationException>(() => JsonContent.Read(json));
    }

    [Fact]
    public void Generated_printings_are_ordinary_pool_members()
    {
        var json = """
        { "schemaVersion": 1, "rarityLadder": ["mythic"],
          "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
            { "id": "ignis", "name": "Ignis", "rarity": "mythic",
              "variants": [ { "variant": "foil" } ] } ] } ],
          "packs": [ { "name": "Tiny",
            "pools": [ { "name": "mythics", "filter": { "sets": ["alpha"], "rarities": ["mythic"] } } ],
            "slots": [ { "name": "chase", "pool": "mythics" } ] } ] }
        """;

        var loaded = JsonContent.Read(json);
        Assert.True(loaded.TryGetPack("Tiny", out var pack));

        // Nothing afterwards knows that a variant was generated.
        Assert.Equal(
            new[] { "ignis", "ignis-foil" },
            pack.Slots[0].Pool.Entries.Select(e => e.Card.Id.Value));
    }
}
