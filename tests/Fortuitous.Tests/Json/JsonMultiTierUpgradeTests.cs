using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Upgrade chains through the content schema: the version-2 field, and what a version-1
/// document is still allowed to say.
/// </summary>
/// <remarks>
/// A document outlives the code that wrote it, so a new field is a schema change and not a
/// quiet edit to a DTO (CONTRIBUTING, "Changing the content schema"). Version 2 adds one
/// optional field and changes the meaning of nothing, which is why version 1 is still read
/// rather than migrated — and why a version-1 document that <i>uses</i> the new field is
/// refused, since it would load here and be silently misread by the build it claims to target.
/// </remarks>
public class JsonMultiTierUpgradeTests
{
    [Fact]
    public void A_nested_tier_loads_and_the_chain_opens_through_it()
    {
        Assert.True(JsonContent.Read(Tiered).TryGetPack("Tiered", out var pack));

        var missed = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(3, 0));
        OpeningResultAssert.UpgradedToTier(missed, 0, tier: 0);

        var first = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(0, 2, 0));
        OpeningResultAssert.Provenance(first, 0, slotName: "rare", poolName: "mythic");
        OpeningResultAssert.UpgradedToTier(first, 0, tier: 1);

        var second = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(0, 0, 0));
        OpeningResultAssert.Provenance(second, 0, slotName: "rare", poolName: "secret");
        OpeningResultAssert.UpgradedToTier(second, 0, tier: 2);
    }

    [Fact]
    public void Both_tiers_of_a_loaded_chain_declare_their_counter_keys()
    {
        JsonContent.Read(Tiered).TryGetPack("Tiered", out var pack);

        Assert.Equal(new[] { Key("mythic"), Key("secret") }, pack.PityCounterKeys);
    }

    [Fact]
    public void A_version_one_document_may_not_use_a_nested_tier()
    {
        // The version number is a claim about what a reader must understand. A document that
        // outran its own claim would load correctly here and lose a whole tier of the pack on
        // the version-1 build it says it targets — which is exactly the quiet wrongness the
        // number exists to prevent.
        var json = Tiered.Replace("\"schemaVersion\": 2", "\"schemaVersion\": 1", StringComparison.Ordinal);

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        Assert.Contains("packs[0].slots[0].upgrade.upgrade", error.Message, StringComparison.Ordinal);
        Assert.Contains("schemaVersion", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_version_one_document_still_loads()
    {
        // Version 2 changed the meaning of nothing in version 1, so refusing version 1 would
        // invalidate every document already written and buy nothing.
        var loaded = JsonContent.Read(JsonContentSamples.GoldenEquivalent);

        Assert.True(loaded.TryGetPack("Alpha Booster", out var pack));
        Assert.Equal(5, pack.Slots.Count);
    }

    [Fact]
    public void A_chain_survives_the_writer()
    {
        var original = JsonContent.Read(Tiered);
        var written = JsonContent.Write(original);
        var reloaded = JsonContent.Read(written);

        original.TryGetPack("Tiered", out var first);
        reloaded.TryGetPack("Tiered", out var second);

        // Every route through the chain, compared on cards and provenance. A writer that
        // stopped at the first tier would produce a document that loads without complaint and
        // opens differently, which is the failure round-tripping exists to catch.
        var scripts = new[]
        {
            new ulong[] { 3, 0 },
            new ulong[] { 0, 2, 0 },
            new ulong[] { 0, 0, 0 },
        };

        for (var i = 0; i < scripts.Length; i++)
        {
            OpeningResultAssert.Matches(
                PackOpener.Open(first, OpeningContext.Empty, new ScriptedRandomSource(scripts[i])),
                PackOpener.Open(second, OpeningContext.Empty, new ScriptedRandomSource(scripts[i])));
        }

        Assert.Equal(second.PityCounterKeys, first.PityCounterKeys);
    }

    [Fact]
    public void Normalisation_stays_idempotent_with_a_chain()
    {
        var once = JsonContent.Write(JsonContent.Read(Tiered));
        var twice = JsonContent.Write(JsonContent.Read(once));

        Assert.Equal(once, twice);
    }

    [Fact]
    public void A_written_chain_declares_the_version_it_needs()
    {
        var json = JsonContent.Write(JsonContent.Read(Tiered));

        Assert.Contains($"\"schemaVersion\": {JsonContent.SchemaVersion}", json, StringComparison.Ordinal);
        Assert.Equal(2, JsonContent.SchemaVersion);
    }

    [Fact]
    public void A_dangling_pool_reference_in_a_higher_tier_names_its_path()
    {
        var json = Tiered.Replace("\"pool\": \"secret\"", "\"pool\": \"nope\"", StringComparison.Ordinal);

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        // Without the full path a document with several hundred slots is undebuggable, and a
        // chain adds a level the path has to keep up with.
        Assert.Contains("packs[0].slots[0].upgrade.upgrade.pool", error.Message, StringComparison.Ordinal);
        Assert.Contains("'nope'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_domain_complaint_about_a_higher_tier_names_its_path()
    {
        // A threshold of 1 is a domain rule, rejected by the same code that rejects it for
        // code-first content. What the document layer adds is where in the file it is.
        var json = Tiered.Replace("\"threshold\": 3", "\"threshold\": 1", StringComparison.Ordinal);

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        Assert.Contains("packs[0].slots[0].upgrade.upgrade.pity", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_tiers_of_one_chain_sharing_a_counter_are_refused_at_load()
    {
        var json = Tiered.Replace("\"counterKey\": \"secret\"", "\"counterKey\": \"mythic\"", StringComparison.Ordinal);

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        Assert.Contains("packs[0].slots[0].upgrade", error.Message, StringComparison.Ordinal);
        Assert.Contains("one counter cannot record the misses of both", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// One slot, three tiers deep, each tier guaranteed — the product shape v1 could not author.
    /// </summary>
    private const string Tiered = """
    {
      "schemaVersion": 2,
      "rarityLadder": ["common", "rare", "mythic"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "a-r1", "name": "Forge Herald", "rarity": "rare" },
          { "id": "a-m1", "name": "Pyre Unspent", "rarity": "mythic" },
          { "id": "a-s1", "name": "Pyre Unspent", "rarity": "secret", "variant": "secret-art" } ] } ],
      "packs": [ {
        "name": "Tiered",
        "pools": [
          { "name": "rare",   "filter": { "rarities": ["rare"] } },
          { "name": "mythic", "filter": { "rarities": ["mythic"] } },
          { "name": "secret", "filter": { "rarities": ["secret"] } } ],
        "slots": [ {
          "name": "rare",
          "pool": "rare",
          "upgrade": {
            "numerator": 1,
            "denominator": 4,
            "pool": "mythic",
            "pity": { "counterKey": "mythic", "threshold": 4 },
            "upgrade": {
              "numerator": 1,
              "denominator": 3,
              "pool": "secret",
              "pity": { "counterKey": "secret", "threshold": 3 } } } } ] } ]
    }
    """;
}
