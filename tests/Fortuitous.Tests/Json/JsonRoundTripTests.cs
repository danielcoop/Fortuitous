using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Content written to JSON and read back.
/// </summary>
/// <remarks>
/// The result opens the same packs for every seed, but may not look like the original. A built
/// <c>CardPool</c> does not remember the filter or odds it came from, so every pool is written as
/// explicit entries.
/// </remarks>
public class JsonRoundTripTests
{
    [Fact]
    public void Code_first_content_survives_a_trip_through_json()
    {
        var catalogue = Golden.GoldenContent.Catalogue();
        var pack = Golden.GoldenContent.Booster(catalogue);

        var json = JsonContent.Write(catalogue, new[] { pack });
        var loaded = JsonContent.Read(json);

        Assert.True(loaded.TryGetPack("Alpha Booster", out var reloaded));

        for (ulong seed = 0; seed < 32; seed++)
        {
            var context = new OpeningContext(
                CardCollections.Owning(Id("alpha-c2"), Id("alpha-r2")),
                PityCounters.From((Key(Golden.GoldenContent.MythicCounter), 4u)),
                DuplicateProtection.ExcludeOwned);

            OpeningResultAssert.Matches(
                PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)),
                PackOpener.Open(reloaded, context, new Xoshiro256StarStar(seed)));
        }
    }

    [Fact]
    public void Json_authored_content_survives_a_trip_through_the_model()
    {
        var original = JsonContent.Read(JsonContentSamples.GoldenEquivalent);
        var reloaded = JsonContent.Read(JsonContent.Write(original));

        Assert.True(original.TryGetPack("Alpha Booster", out var first));
        Assert.True(reloaded.TryGetPack("Alpha Booster", out var second));

        for (ulong seed = 0; seed < 32; seed++)
        {
            OpeningResultAssert.Matches(
                PackOpener.Open(first, OpeningContext.Empty, new Xoshiro256StarStar(seed)),
                PackOpener.Open(second, OpeningContext.Empty, new Xoshiro256StarStar(seed)));
        }
    }

    [Fact]
    public void Normalisation_is_idempotent()
    {
        // The first write turns pools into explicit entries. Every write after that must be
        // byte-identical, so that two versions of the content can be compared.
        var once = JsonContent.Write(JsonContent.Read(JsonContentSamples.GoldenEquivalent));
        var twice = JsonContent.Write(JsonContent.Read(once));

        Assert.Equal(once, twice);
    }

    [Fact]
    public void The_written_document_declares_the_current_schema_version()
    {
        var json = JsonContent.Write(Golden.GoldenContent.Catalogue());

        Assert.Contains($"\"schemaVersion\": {JsonContent.SchemaVersion}", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Authoring_shape_is_normalised_but_weights_are_preserved_exactly()
    {
        var original = JsonContent.Read(JsonContentSamples.GoldenEquivalent);
        var json = JsonContent.Write(original);

        // The chase pool, authored with odds, comes back as explicit entries.
        Assert.DoesNotContain("\"oneIn\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"rest\"", json, StringComparison.Ordinal);

        // Its integer weights are the same, so the authored odds can still be read back.
        original.TryGetPack("Alpha Booster", out var pack);
        var chase = pack.Slots[4].Upgrade!.Pool;

        var reloaded = JsonContent.Read(json);
        reloaded.TryGetPack("Alpha Booster", out var reloadedPack);
        var reloadedChase = reloadedPack.Slots[4].Upgrade!.Pool;

        Assert.Equal(chase.TotalWeight, reloadedChase.TotalWeight);
        Assert.True(reloadedChase.TryGetOdds(0, out var odds));
        Assert.Equal(Odds.OneIn(4), odds);
    }

    [Fact]
    public void Repeated_slots_round_trip_as_separate_entries()
    {
        var original = JsonContent.Read(JsonContentSamples.GoldenEquivalent);
        original.TryGetPack("Alpha Booster", out var pack);

        var reloaded = JsonContent.Read(JsonContent.Write(original));
        reloaded.TryGetPack("Alpha Booster", out var reloadedPack);

        // The writer does not reconstruct 'count', so there are five separate slots.
        Assert.Equal(5, pack.Slots.Count);
        Assert.Equal(5, reloadedPack.Slots.Count);
        Assert.Equal(pack.Slots.Select(s => s.Name), reloadedPack.Slots.Select(s => s.Name));
    }

    [Fact]
    public void Aliases_and_variants_survive_the_round_trip()
    {
        var original = JsonContent.Read(JsonContentSamples.WithVariants);
        var reloaded = JsonContent.Read(JsonContent.Write(original));

        // Generated variants are written as the separate printings they became, because nothing
        // records which ones came from a 'variants' block.
        Assert.Equal(
            original.Catalogue.Cards.Select(c => c.Id.Value),
            reloaded.Catalogue.Cards.Select(c => c.Id.Value));

        Assert.True(reloaded.Catalogue.TryGetCard(new CardId("ignis-foil"), out var foil));
        Assert.Equal("foil", foil.Variant!.Value.Value);
        Assert.Equal("ignis", foil.AbstractCard!.Value.Value);

        // The alias still redirects, so a collection saved before a rename keeps working.
        var resolution = reloaded.Catalogue.Resolve(new CardId("ignis-old"));
        Assert.True(resolution.WasRedirected);
        Assert.Equal("ignis", resolution.CanonicalId.Value);
    }

    [Fact]
    public void The_rarity_ladder_survives_the_round_trip()
    {
        var reloaded = JsonContent.Read(JsonContent.Write(Golden.GoldenContent.Catalogue()));

        Assert.Equal(
            new[] { "common", "uncommon", "rare", "mythic" },
            reloaded.Catalogue.RarityLadder.Ranked.Select(r => r.Value));

        // The off-ladder tier is still unranked, so a comparison filter still cannot match it.
        Assert.False(reloaded.Catalogue.RarityLadder.IsRanked(new Rarity("promo")));
    }

    [Fact]
    public void Writing_a_pack_whose_pools_share_a_name_is_refused()
    {
        // A document refers to pools by name, so two pools with one name would be merged when it
        // was read back.
        var catalogue = Golden.GoldenContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Ambiguous");
        var scope = CardFilter.Any.FromSet("alpha");

        var pack = builder
            .AddSlot("a", builder.Pool("same-name", scope.Rarity("common")))
            .AddSlot("b", builder.Pool("same-name", scope.Rarity("rare")))
            .Build();

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Write(catalogue, new[] { pack }));

        Assert.Contains("two different pools", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_catalogue_with_no_packs_writes_and_reads_back()
    {
        var json = JsonContent.Write(Golden.GoldenContent.Catalogue());
        var reloaded = JsonContent.Read(json);

        Assert.Empty(reloaded.Packs);
        Assert.Equal(14, reloaded.Catalogue.Cards.Count);
    }

    [Fact]
    public void Default_weights_are_omitted_from_the_written_document()
    {
        var catalogue = Golden.GoldenContent.Catalogue();
        var pack = Golden.GoldenContent.Booster(catalogue);

        var json = JsonContent.Write(catalogue, new[] { pack });

        // Most pools have equal weights, so leaving out "weight": 1 keeps the document small and
        // the other weights easy to see.
        Assert.DoesNotContain("\"weight\": 1,", json, StringComparison.Ordinal);
        Assert.Contains("\"weight\": 2", json, StringComparison.Ordinal);
    }
}
