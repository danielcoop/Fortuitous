using Fortuitous.Json;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Every way a pool document can be wrong, and one way of authoring that no other test covers.
/// </summary>
/// <remarks>
/// Every document error must name the path that failed (ARCHITECTURE §7.1). Each case below checks
/// the path, and a phrase that says what to do about it.
/// </remarks>
public class PoolReaderTests
{
    private const string PoolPath = "packs[0].pools[0]";

    /// <summary>A one-set, two-card document whose only pool is <paramref name="pool"/>.</summary>
    private static string WithPool(string pool) => $$"""
    {
      "schemaVersion": 2,
      "rarityLadder": ["common"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "a-one", "name": "One", "rarity": "common" },
          { "id": "a-two", "name": "Two", "rarity": "common" } ] } ],
      "packs": [ {
        "name": "Tiny",
        "pools": [ { "name": "p", {{pool}} } ],
        "slots": [ { "name": "only", "pool": "p" } ] } ]
    }
    """;

    public static TheoryData<string, string, string> BrokenPools => new()
    {
        // The pool as a whole.
        { "\"weight\": 1", PoolPath, "declares no contents" },
        { "\"filter\": { \"sets\": [\"alpha\"] }, \"rest\": { \"sets\": [\"alpha\"] }", PoolPath, "'rest' without 'odds'" },
        { "\"entries\": [ { \"card\": \"a-one\" } ], \"weight\": 3", PoolPath, "'weight' without 'filter'" },
        { "\"entries\": []", PoolPath, "empty 'entries' list" },
        { "\"odds\": []", PoolPath, "empty 'odds' list" },

        // One line of odds.
        { "\"odds\": [ { \"card\": \"a-one\", \"filter\": { \"sets\": [\"alpha\"] }, \"oneIn\": 1 } ]", $"{PoolPath}.odds[0]", "both a 'card' and a 'filter'" },
        { "\"odds\": [ { \"oneIn\": 1 } ]", $"{PoolPath}.odds[0]", "neither a 'card' nor a 'filter'" },
        { "\"odds\": [ { \"card\": \"a-one\", \"oneIn\": 2, \"ratio\": { \"numerator\": 1, \"denominator\": 2 } } ]", $"{PoolPath}.odds[0]", "both 'oneIn' and 'ratio'" },
        { "\"odds\": [ { \"card\": \"a-one\" } ]", $"{PoolPath}.odds[0]", "declares no share" },
        { "\"odds\": [ { \"card\": \"a-one\", \"oneIn\": 0 } ]", $"{PoolPath}.odds[0]: ", "" },
        { "\"odds\": [ { \"card\": \"a-one\", \"ratio\": { \"numerator\": 0, \"denominator\": 2 } } ]", $"{PoolPath}.odds[0]: ", "" },

        // The builder has these rules; the document layer adds where in the file to look.
        { "\"entries\": [ { \"card\": \"no-such-card\" } ]", $"{PoolPath}: ", "no-such-card" },
        { "\"odds\": [ { \"card\": \"a-one\", \"oneIn\": 3 } ]", $"{PoolPath}: ", "" },
    };

    [Theory]
    [MemberData(nameof(BrokenPools))]
    public void A_broken_pool_names_its_path_and_the_fix(string pool, string path, string phrase)
    {
        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(WithPool(pool)));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
        Assert.Contains(phrase, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_builder_error_keeps_the_original_exception()
    {
        // The message adds a path, and the inner exception keeps the builder's own type, so that a
        // caller can still tell the errors apart.
        var unknownCard = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(WithPool("\"entries\": [ { \"card\": \"no-such-card\" } ]")));
        var oddsShort = Assert.Throws<JsonContentException>(
            () => JsonContent.Read(WithPool("\"odds\": [ { \"card\": \"a-one\", \"oneIn\": 3 } ]")));

        Assert.IsAssignableFrom<ArgumentException>(unknownCard.InnerException);
        Assert.IsType<InvalidOperationException>(oddsShort.InnerException);
    }

    [Fact]
    public void Odds_may_be_written_as_ratios()
    {
        var content = JsonContent.Read(WithPool(
            "\"odds\": [ { \"card\": \"a-one\", \"ratio\": { \"numerator\": 1, \"denominator\": 4 } }, " +
            "{ \"card\": \"a-two\", \"ratio\": { \"numerator\": 3, \"denominator\": 4 } } ]"));

        var pool = Assert.Single(content.Packs).Slots[0].Pool;

        Assert.Equal(new uint[] { 1, 3 }, pool.Entries.Select(entry => entry.Weight).ToArray());
    }
}
