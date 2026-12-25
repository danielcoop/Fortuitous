using Fortuitous.Cards;
using Fortuitous.Json;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Authoring-time variant expansion (ARCHITECTURE §2.2, ROADMAP M4).
/// </summary>
/// <remarks>
/// The runtime model has no Card × Variant axis, because the matrix is sparse: alternate arts
/// often exist only in foil, many cards have no reverse holo, a 1-of-1 parallel has no base
/// counterpart. What it has is separate definitions — and this is how a document avoids writing
/// each one out by hand without the model growing a second dimension it would have to subtract
/// from constantly.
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

        // A separate definition with its own id, not a flag on the base card.
        Assert.True(catalogue.TryGetCard(new CardId("ignis"), out var basePrinting));
        Assert.Null(basePrinting.Variant);
    }

    [Fact]
    public void Generated_printings_follow_their_base_card_in_authoring_order()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        // Order is content: it becomes pool order, which feeds selection (§5.3). Variants sit
        // next to the card they came from so a pool never interleaves them unexpectedly.
        Assert.Equal(
            new[] { "a-one", "ignis", "ignis-foil", "ignis-aa" },
            catalogue.Cards.Select(c => c.Id.Value));
    }

    [Fact]
    public void The_id_suffix_defaults_to_the_variant_name()
    {
        var catalogue = JsonContent.Read(JsonContentSamples.WithVariants).Catalogue;

        // Deterministic and visible in the document. Making every variant restate its id would
        // invite exactly the transcription errors the generator exists to remove.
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

        // The one flat link of §2.3: every printing points directly at one abstract identity,
        // which is what lets "any finish?" be answered without a second dimension.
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

        // An alias identifies one printing. Copying them onto every generated variant would have
        // several printings claim the same retired id — the alias collision §3.4 calls the one
        // failure that silently corrupts persisted collections. Here it would not even be
        // silent: the catalogue would refuse to build, which is a worse kind of surprising.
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

        // Chained generation would derive ids nobody wrote down, from a base that is itself
        // derived. Variants are generated from a base printing, once.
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

        // Generated ids are ids: the duplicate check does not care that a generator produced
        // them, which is exactly the property that makes generation safe.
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

        // Nothing downstream knows a variant was generated rather than declared, which is the
        // whole point of expanding at authoring time.
        Assert.Equal(
            new[] { "ignis", "ignis-foil" },
            pack.Slots[0].Pool.Entries.Select(e => e.Card.Id.Value));
    }
}
