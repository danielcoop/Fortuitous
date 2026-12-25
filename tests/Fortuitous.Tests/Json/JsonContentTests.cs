using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;
using Fortuitous.Tests.Golden;

namespace Fortuitous.Tests.Json;

/// <summary>
/// The M4 exit criterion: content authored in JSON produces identical openings to the
/// equivalent code-first content.
/// </summary>
/// <remarks>
/// "Identical" is asserted against the golden content of M3, which is the strongest available
/// statement: the JSON loader has to reproduce not just the same cards but the same provenance,
/// the same counter arithmetic, and the same replay record, for the same seeds.
/// </remarks>
public class JsonContentTests
{
    [Fact]
    public void Json_authored_content_opens_identically_to_code_first_content()
    {
        var codeFirst = Golden.GoldenContent.Catalogue();
        var codeFirstPack = Golden.GoldenContent.Booster(codeFirst);

        var loaded = JsonContent.Read(JsonContentSamples.GoldenEquivalent);
        Assert.True(loaded.TryGetPack("Alpha Booster", out var jsonPack));

        // Every seed, under a non-empty context, compared on cards *and* provenance. A loader
        // that produced the right cards from the wrong pool would pass a weaker test.
        for (ulong seed = 0; seed < 32; seed++)
        {
            var context = Context();

            OpeningResultAssert.Matches(
                PackOpener.Open(codeFirstPack, context, new Xoshiro256StarStar(seed)),
                PackOpener.Open(jsonPack, context, new Xoshiro256StarStar(seed)));
        }
    }

    [Fact]
    public void Json_authored_content_reproduces_the_golden_file_byte_for_byte()
    {
        var loaded = JsonContent.Read(JsonContentSamples.GoldenEquivalent);
        Assert.True(loaded.TryGetPack("Alpha Booster", out var jsonPack));

        // The exit criterion at full strength. 'booster-fresh.golden.txt' was written from
        // code-first content; this renders the same scenario from a pack loaded out of JSON and
        // holds it to that same file. Not "the cards agree" — every byte of card, slot, pool,
        // upgrade source, duplicate-protection outcome, counters and replay record.
        GoldenFile.Verify("booster-fresh", GoldenFileTests.FreshBoosterText(jsonPack));
    }

    [Fact]
    public void Json_authored_content_produces_the_same_pity_arithmetic()
    {
        var codeFirstPack = Golden.GoldenContent.Booster(Golden.GoldenContent.Catalogue());
        JsonContent.Read(JsonContentSamples.GoldenEquivalent).TryGetPack("Alpha Booster", out var jsonPack);

        var fromCode = PityCounters.None;
        var fromJson = PityCounters.None;

        for (var i = 0; i < 12; i++)
        {
            fromCode = PackOpener.Open(
                codeFirstPack,
                new OpeningContext(pityCounters: fromCode),
                RandomSources.AlwaysHighest).UpdatedPityCounters;

            fromJson = PackOpener.Open(
                jsonPack,
                new OpeningContext(pityCounters: fromJson),
                RandomSources.AlwaysHighest).UpdatedPityCounters;

            Assert.Equal(
                fromCode.MissesFor(Key(Golden.GoldenContent.MythicCounter)),
                fromJson.MissesFor(Key(Golden.GoldenContent.MythicCounter)));
        }
    }

    [Fact]
    public void The_loaded_pack_declares_the_same_pity_counter_keys()
    {
        var codeFirstPack = Golden.GoldenContent.Booster(Golden.GoldenContent.Catalogue());
        JsonContent.Read(JsonContentSamples.GoldenEquivalent).TryGetPack("Alpha Booster", out var jsonPack);

        Assert.Equal(codeFirstPack.PityCounterKeys, jsonPack.PityCounterKeys);
    }

    [Fact]
    public void Odds_authored_in_json_convert_to_the_same_integer_weights()
    {
        var codeFirstChase = Golden.GoldenContent.Chase(Golden.GoldenContent.Catalogue());
        JsonContent.Read(JsonContentSamples.GoldenEquivalent).TryGetPack("Alpha Booster", out var jsonPack);
        var jsonChase = jsonPack.Slots[4].Upgrade!.Pool;

        Assert.Equal(codeFirstChase.TotalWeight, jsonChase.TotalWeight);
        Assert.Equal(
            codeFirstChase.Entries.Select(e => (e.Card.Id.Value, e.Weight)),
            jsonChase.Entries.Select(e => (e.Card.Id.Value, e.Weight)));

        // And the authored form survives the trip: still 1 in 4, read back off the weights.
        Assert.True(jsonChase.TryGetOdds(0, out var odds));
        Assert.Equal(Odds.OneIn(4), odds);
    }

    [Fact]
    public void Card_order_in_the_document_is_pool_order()
    {
        // Document array order is content, not presentation: it determines pool order, and pool
        // order feeds selection. A loader that sorted for tidiness would change every opening.
        var forward = JsonContent.Read(JsonContentSamples.TwoCommons("a-one", "a-two"));
        var reversed = JsonContent.Read(JsonContentSamples.TwoCommons("a-two", "a-one"));

        Assert.True(forward.TryGetPack("Tiny", out var forwardPack));
        Assert.True(reversed.TryGetPack("Tiny", out var reversedPack));

        Assert.Equal("a-one", Draw(forwardPack));
        Assert.Equal("a-two", Draw(reversedPack));
    }

    [Fact]
    public void The_schema_version_is_required()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read("{ \"sets\": [] }"));

        Assert.Contains("schemaVersion", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_newer_schema_version_is_refused_rather_than_guessed_at()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read("{ \"schemaVersion\": 99, \"sets\": [] }"));

        Assert.Contains("newer version", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_property_is_rejected_rather_than_ignored()
    {
        // The failure this prevents: 'rarties' ignored, every rarity defaulted, content quietly
        // wrong and no error anywhere.
        var json = JsonContentSamples.GoldenEquivalent.Replace("\"rarity\"", "\"rarties\"", StringComparison.Ordinal);

        Assert.Throws<JsonContentException>(() => JsonContent.Read(json));
    }

    [Fact]
    public void Malformed_json_fails_with_the_parser_message_attached()
    {
        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read("{ not json"));

        Assert.Contains("could not be parsed", error.Message, StringComparison.Ordinal);
        Assert.IsType<System.Text.Json.JsonException>(error.InnerException);
    }

    [Fact]
    public void A_missing_required_field_names_its_path()
    {
        var json = """
        { "schemaVersion": 1,
          "sets": [ { "id": "alpha", "name": "Alpha",
                      "cards": [ { "id": "a1", "rarity": "common" } ] } ] }
        """;

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        // A document with several hundred cards is undebuggable without the path.
        Assert.Contains("sets[0].cards[0].name", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pool_referring_to_an_unknown_pool_name_lists_what_exists()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(JsonContentSamples.SlotReferringToPool("nope")));

        Assert.Contains("'nope'", error.Message, StringComparison.Ordinal);
        Assert.Contains("alpha:common", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Domain_invariants_are_still_the_catalogues_job()
    {
        // A duplicate id is not a schema problem — the document is well-formed. It is a content
        // problem, and it is caught by exactly the code that catches it for code-first content.
        Assert.Throws<CatalogueValidationException>(
            () => JsonContent.Read(JsonContentSamples.TwoCommons("dupe", "dupe")));
    }

    [Fact]
    public void An_alias_colliding_with_a_live_id_is_still_caught()
    {
        // The §3.4 failure that silently corrupts persisted collections, reached through JSON.
        var json = """
        { "schemaVersion": 1,
          "rarityLadder": ["common"],
          "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
              { "id": "a-one", "name": "One", "rarity": "common" },
              { "id": "a-two", "name": "Two", "rarity": "common", "previousIds": ["a-one"] } ] } ] }
        """;

        var error = Assert.Throws<CatalogueValidationException>(() => JsonContent.Read(json));

        Assert.Contains("never be reused", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Suspicions_surface_as_diagnostics_rather_than_throwing()
    {
        // §7.1: errors throw, suspicions warn. Ids differing only by case are the documented
        // suspicion, and content that carries one still loads.
        var loaded = JsonContent.Read(JsonContentSamples.TwoCommons("Casing", "casing"));

        Assert.Equal(2, loaded.Catalogue.Cards.Count);
        Assert.Contains(loaded.Diagnostics, d => d.Code == "CaseOnlyIdCollision");
    }

    [Fact]
    public void A_pool_authored_two_ways_at_once_is_refused()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(JsonContentSamples.PoolWithEntriesAndFilter));

        Assert.Contains("more than one", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unconstrained_filter_is_refused_as_probably_unfinished()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(JsonContentSamples.PoolWithEmptyFilter));

        Assert.Contains("every printing in every set", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_domain_rule_broken_in_json_reports_where_in_the_file()
    {
        // The pity threshold of 1 that PityRule rejects, reached through a document. The domain
        // supplies the complaint; the loader supplies the location.
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(JsonContentSamples.PityThreshold(1)));

        Assert.Contains("packs[0].slots[0].upgrade.pity", error.Message, StringComparison.Ordinal);
        Assert.Contains("at least 2", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A product with foils, authored with filters rather than 823 enumerated entries.
    /// </summary>
    [Fact]
    public void Filters_reach_the_variant_and_tag_axes()
    {
        var content = JsonContent.Read(JsonContentSamples.VariantsAndTags);

        Assert.True(content.TryGetPack("Booster", out var pack));

        // Three commons exist in the catalogue — two base, plus the generated foils — and the
        // commons pool must hold only the base printings.
        Assert.Equal(new[] { "blb-c1", "blb-c2" }, PoolIds(pack, 0));
        Assert.Equal(new[] { "blb-c1-foil", "blb-c2-foil", "blb-r1-foil" }, PoolIds(pack, 1));
        Assert.Equal(new[] { "blb-l1" }, PoolIds(pack, 2));
    }

    [Fact]
    public void A_filter_cannot_ask_to_exclude_base_printings()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(JsonContentSamples.WithoutVariantFalse));

        Assert.Contains("withoutVariant must be true or absent", error.Message, StringComparison.Ordinal);
        Assert.Contains("pools[0].filter", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_pool_can_draw_without_replacement_from_json()
    {
        var content = JsonContent.Read(JsonContentSamples.WithoutReplacement);

        Assert.True(content.TryGetPack("Booster", out var pack));
        Assert.True(pack.Slots[0].Pool.DrawsWithoutReplacement);

        // Three slots over three commons: forced to be all three, whatever the seed.
        var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(7));

        Assert.Equal(3, result.Cards.Select(c => c.Card.Id.Value).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void A_pool_cannot_ask_to_draw_with_replacement()
    {
        var error = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(JsonContentSamples.WithReplacementExplicit));

        Assert.Contains("withoutReplacement", error.Message, StringComparison.Ordinal);
        Assert.Contains("opt-in", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The property survives a normalising write, so a round trip preserves behaviour.</summary>
    [Fact]
    public void Without_replacement_survives_a_round_trip()
    {
        var written = JsonContent.Write(JsonContent.Read(JsonContentSamples.WithoutReplacement));

        Assert.Contains("withoutReplacement", written, StringComparison.Ordinal);

        var reloaded = JsonContent.Read(written);

        Assert.True(reloaded.TryGetPack("Booster", out var pack));
        Assert.True(pack.Slots[0].Pool.DrawsWithoutReplacement);

        // Idempotent, like every other normalisation the writer performs.
        Assert.Equal(written, JsonContent.Write(reloaded), StringComparer.Ordinal);
    }

    private static string[] PoolIds(PackDefinition pack, int slotIndex) =>
        pack.Slots[slotIndex].Pool.Entries.Select(e => e.Card.Id.Value).ToArray();

    private static OpeningContext Context() =>
        new OpeningContext(
            CardCollections.Owning(Id("alpha-c1"), Id("alpha-r1")),
            PityCounters.From((Key(Golden.GoldenContent.MythicCounter), 3u)),
            DuplicateProtection.PreferNew(3));

    private static string Draw(PackDefinition pack) =>
        PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest).Cards[0].Card.Id.Value;
}
