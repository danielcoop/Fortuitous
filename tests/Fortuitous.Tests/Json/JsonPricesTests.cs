using Fortuitous.Economy;
using Fortuitous.Json;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Price lists written in JSON. A document has to mean what the same list written in C# means, and a
/// mistake in one has to say where it is.
/// </summary>
public sealed class JsonPricesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static readonly LoadedContent Content = JsonContent.Read("""
        {
          "schemaVersion": 3,
          "rarityLadder": ["common"],
          "sets": [{ "id": "base", "name": "Base", "cards": [{ "id": "moth", "name": "Moth", "rarity": "common" }] }],
          "packs": [
            { "name": "Booster", "pools": [{ "name": "all", "filter": { "rarities": ["common"] } }], "slots": [{ "name": "only", "pool": "all" }] },
            { "name": "Premium", "pools": [{ "name": "all", "filter": { "rarities": ["common"] } }], "slots": [{ "name": "only", "pool": "all" }] }
          ]
        }
        """);

    [Fact]
    public void A_document_says_everything_the_builder_can()
    {
        var prices = Read("""
            {
              "schemaVersion": 1,
              // Shared by both packs.
              "freePacks": [
                { "id": "timer", "everyMinutes": 720, "holdUpTo": 2 },
                { "id": "daily", "daily": 3, "resetsAtUtc": "04:30" },
              ],
              "packs": [
                {
                  "pack": "Booster",
                  "free": "timer",
                  "prices": [{ "currency": "coins", "amount": 100 }, { "currency": "gems", "amount": 5 }],
                  "bundles": [{ "packs": 10, "currency": "coins", "amount": 900 }]
                },
                { "pack": "Premium", "free": "daily" }
              ]
            }
            """);

        Assert.True(Content.TryGetPack("Booster", out var booster));
        Assert.True(Content.TryGetPack("Premium", out var premium));
        Assert.Equal("2 free, or 100 coins, or 5 gems, or 10 for 900 coins", prices.Quote(Purse.Empty, booster, Noon).ToString());

        var purse = Purse.Empty.Pay(prices, booster, Noon).Pay(prices, premium, Noon);
        Assert.Equal(Noon.AddHours(12), prices.Quote(purse, booster, Noon).NextFreePackAt);
        Assert.Equal((2u, Noon.AddHours(16.5)), (prices.Quote(purse, premium, Noon).FreePacks, prices.Quote(purse, premium, Noon).NextFreePackAt));
    }

    [Fact]
    public void A_daily_supply_resets_at_midnight_unless_told_otherwise()
    {
        var prices = Read(Packs("""{ "pack": "Booster", "free": "daily" }""", """{ "id": "daily", "daily": 1 }"""));
        Assert.True(Content.TryGetPack("Booster", out var booster));

        Assert.Equal(Noon.AddHours(12), prices.Quote(Purse.Empty.Pay(prices, booster, Noon), booster, Noon).NextFreePackAt);
    }

    [Theory]
    [InlineData("""{ "pack": "Bosoter", "prices": [] }""", "packs[0].pack names 'Bosoter'")]
    [InlineData("""{ "prices": [] }""", "packs[0].pack is missing")]
    [InlineData("""null""", "packs[0] is missing")]
    [InlineData("""{ "pack": "Booster" }""", "packs[0]: 'Booster' has neither")]
    [InlineData("""{ "pack": "Booster", "free": "other" }""", "packs: 'Booster' uses free packs 'other'")]
    [InlineData("""{ "pack": "Booster", "free": " " }""", "packs[0].free: ")]
    [InlineData("""{ "pack": "Booster", "prices": [{ "currency": "coins", "amount": 1 }, { "currency": "coins", "amount": 2 }] }""", "packs[0].prices[1]: ")]
    [InlineData("""{ "pack": "Booster", "prices": [{ "currency": "coins", "amount": 0 }] }""", "packs[0].prices[0]: ")]
    [InlineData("""{ "pack": "Booster", "prices": [{ "currency": "coins" }] }""", "packs[0].prices[0].amount is missing")]
    [InlineData("""{ "pack": "Booster", "prices": [{ "amount": 5 }] }""", "packs[0].prices[0].currency is missing")]
    [InlineData("""{ "pack": "Booster", "bundles": [{ "packs": 1, "currency": "coins", "amount": 5 }] }""", "packs[0].bundles[0]: ")]
    [InlineData("""{ "pack": "Booster", "bundles": [{ "currency": "coins", "amount": 5 }] }""", "packs[0].bundles[0].packs is missing")]
    [InlineData("""{ "pack": "Booster", "price": 100 }""", "could not be parsed")]
    [InlineData("""{ "pack": "Booster", "prices": [{ "currency": "coins", "amount": 1.5 }] }""", "$.packs[0].prices[0].amount")]
    [InlineData("""{ "pack": "Booster", "prices": [{ "currency": "coins", "amount": 1 }] }, { "pack": "Booster", "prices": [{ "currency": "coins", "amount": 1 }] }""", "packs[1]: 'Booster' already has a price")]
    public void A_mistake_in_a_pack_says_where_it_is(string pack, string expected) =>
        Assert.Contains(expected, Refused(Packs(pack)));

    [Theory]
    [InlineData("""{ "id": "a", "everyMinutes": 720 }""", "freePacks[0] must have either")]
    [InlineData("""{ "id": "a", "everyMinutes": 720, "holdUpTo": 2, "daily": 2 }""", "freePacks[0] must have either")]
    [InlineData("""{ "id": "a", "everyMinutes": 720, "holdUpTo": 2, "resetsAtUtc": "04:00" }""", "freePacks[0] must have either")]
    [InlineData("""{ "id": "a", "everyMinutes": -1, "holdUpTo": 2 }""", "freePacks[0]: ")]
    [InlineData("""{ "id": "a", "daily": 0 }""", "freePacks[0]: ")]
    [InlineData("""{ "id": "a", "daily": 1, "resetsAtUtc": "24:00" }""", "freePacks[0].resetsAtUtc is '24:00'")]
    [InlineData("""{ "daily": 1 }""", "freePacks[0].id is missing")]
    [InlineData("""{ "id": "a", "daily": 1 }, { "id": "a", "daily": 2 }""", "freePacks[1]: ")]
    public void A_mistake_in_a_supply_says_where_it_is(string supply, string expected) =>
        Assert.Contains(expected, Refused(Packs("""{ "pack": "Booster", "prices": [{ "currency": "coins", "amount": 1 }] }""", supply)));

    [Theory]
    [InlineData("{}", "no 'schemaVersion'")]
    [InlineData("""{ "schemaVersion": 2 }""", "declares schema version 2")]
    [InlineData("null", "literal null")]
    [InlineData("{", "could not be parsed")]
    public void A_document_of_the_wrong_kind_is_refused(string json, string expected) => Assert.Contains(expected, Refused(json));

    [Fact]
    public void Nothing_to_read_is_refused()
    {
        Assert.Equal(1, JsonPrices.SchemaVersion);
        Assert.Throws<ArgumentNullException>(() => JsonPrices.Read(null!, Content.Packs));
        Assert.Throws<ArgumentNullException>(() => JsonPrices.Read("{}", null!));
    }

    private static PriceList Read(string json) => JsonPrices.Read(json, Content.Packs);

    private static string Refused(string json) => Assert.Throws<JsonContentException>(() => Read(json)).Message;

    private static string Packs(string packs, string supplies = "") =>
        $$"""{ "schemaVersion": 1, "freePacks": [{{supplies}}], "packs": [{{packs}}] }""";
}
