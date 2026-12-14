using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Criterion (a): a pack can be authored and opened.
/// </summary>
public class PackOpeningTests
{
    [Fact]
    public void A_pack_can_be_authored_and_opened()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 1));

        OpeningResultAssert.CardCount(result, 5);
    }

    [Fact]
    public void Cards_are_returned_in_slot_order()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 7));

        // Core defines no reveal ordering: results come back in authoring order (ARCHITECTURE §4.3).
        Assert.Equal(new[] { "common", "common", "common", "uncommon", "rare" },
            result.Cards.Select(c => c.SlotName));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, result.Cards.Select(c => c.SlotIndex));
    }

    [Fact]
    public void Every_drawn_card_comes_from_its_slots_rarity()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        for (ulong seed = 0; seed < 50; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));

            Assert.Equal("common", result.Cards[0].Card.Rarity.Value);
            Assert.Equal("common", result.Cards[1].Card.Rarity.Value);
            Assert.Equal("common", result.Cards[2].Card.Rarity.Value);
            Assert.Equal("uncommon", result.Cards[3].Card.Rarity.Value);

            // The rare slot yields a rare, or a mythic when its upgrade fires.
            var last = result.Cards[4];
            Assert.Equal(last.WasUpgraded ? "mythic" : "rare", last.Card.Rarity.Value);
        }
    }

    [Fact]
    public void Repeated_openings_of_one_pack_definition_do_not_drift()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);

        // Opening is pure (ARCHITECTURE §4.2): reusing a pack definition must not accumulate
        // state that perturbs a later opening from the same seed.
        var first = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 3));

        for (var i = 0; i < 5; i++)
        {
            PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: (ulong)(100 + i)));
        }

        var afterOtherOpenings = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 3));

        OpeningResultAssert.Matches(first, afterOtherOpenings);
    }
}
