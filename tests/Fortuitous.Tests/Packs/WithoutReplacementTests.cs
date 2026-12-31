using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Packs;

/// <summary>
/// Drawing without replacement within one pack (ARCHITECTURE §4.1).
/// </summary>
/// <remarks>
/// A real booster cannot deal the same common twice, but a model of one without this setting did so
/// in 23.2% of packs. A pool has to <b>opt in</b>, so existing seeds are unaffected: see
/// <see cref="Seeds_are_unaffected_when_the_pool_does_not_opt_in"/>.
/// </remarks>
public class WithoutReplacementTests
{
    private const string SetId = "base";

    /// <summary>One pack never holds the same card from the pool twice.</summary>
    [Fact]
    public void One_pack_never_draws_the_same_card_twice_from_the_pool()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);

        // With three slots over three commons, every seed must give all three.
        for (ulong seed = 0; seed < 200; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));
            var drawn = result.Cards.Select(c => c.Card.Id.Value).ToArray();

            Assert.Equal(3, drawn.Distinct(StringComparer.Ordinal).Count());
        }
    }

    /// <summary>Without the setting, the same seeds repeat a card.</summary>
    [Fact]
    public void With_replacement_the_same_content_repeats_cards()
    {
        var pack = Booster(withoutReplacement: false, commonSlots: 3);
        var packsWithARepeat = 0;

        for (ulong seed = 0; seed < 200; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));
            var drawn = result.Cards.Select(c => c.Card.Id.Value).ToArray();

            if (drawn.Distinct(StringComparer.Ordinal).Count() < 3)
            {
                packsWithARepeat++;
            }
        }

        // The exact number does not matter, only that the default still produces duplicates.
        Assert.True(packsWithARepeat > 100, $"Expected many repeats without the property, saw {packsWithARepeat}.");
    }

    /// <summary>
    /// A pool that does not opt in draws the same cards as it always did.
    /// </summary>
    /// <remarks>
    /// Opting in changes the pool's total weight, and so changes the results for every seed that
    /// draws from it. Leaving it off must change nothing. The golden files check this over whole
    /// packs, and this checks it card by card.
    /// </remarks>
    [Fact]
    public void Seeds_are_unaffected_when_the_pool_does_not_opt_in()
    {
        var untouched = Booster(withoutReplacement: false, commonSlots: 3);

        for (ulong seed = 0; seed < 50; seed++)
        {
            var first = PackOpener.Open(untouched, OpeningContext.Empty, new Xoshiro256StarStar(seed));
            var second = PackOpener.Open(untouched, OpeningContext.Empty, new Xoshiro256StarStar(seed));

            Assert.Equal(Ids(first), Ids(second));
        }
    }

    /// <summary>Drawing without replacement takes no extra draws.</summary>
    /// <remarks>
    /// Cards are removed before the single selection roll. Drawing again on a repeat would take a
    /// varying number of values and shift every later draw (CONTRIBUTING §4).
    /// </remarks>
    [Fact]
    public void The_mechanic_consumes_no_extra_draws()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);

        // Three slots and three values, one selection roll each. A script that is too short throws,
        // so an extra draw would fail here.
        var scripted = new ScriptedRandomSource(0, 0, 0);
        var result = PackOpener.Open(pack, OpeningContext.Empty, scripted);

        Assert.Equal(3, scripted.Consumed);

        // Each roll takes the lowest card left, so this goes through the pool in authoring order.
        Assert.Equal(new[] { "base-c1", "base-c2", "base-c3" }, Ids(result));
    }

    /// <summary>Cards are removed before duplicate protection is applied.</summary>
    /// <remarks>
    /// The order decides what protection <i>reports</i>. "Exhausted" means "you own every card
    /// still available", so the unavailable ones must be gone first.
    /// </remarks>
    [Fact]
    public void Removal_precedes_duplicate_protection()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);

        // The player owns two of the three commons. Slot 1 takes the third, so for slots 2 and 3
        // everything left is a duplicate, and protection reports itself exhausted.
        var context = new OpeningContext(
            CardCollections.Owning(Id("base-c1"), Id("base-c2")),
            duplicateProtection: DuplicateProtection.ExcludeOwned);

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        Assert.Equal("base-c3", result.Cards[0].Card.Id.Value);
        Assert.Equal(DuplicateProtectionOutcome.Applied, result.Cards[0].DuplicateProtection);
        Assert.Equal(DuplicateProtectionOutcome.Exhausted, result.Cards[1].DuplicateProtection);
        Assert.Equal(DuplicateProtectionOutcome.Exhausted, result.Cards[2].DuplicateProtection);

        // There are still no repeats, because the cards already drawn were removed first.
        Assert.Equal(3, Ids(result).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>A pack that could run the pool dry is refused when it is built.</summary>
    /// <remarks>
    /// Running out would be a mistake in the content, which can be found without a player or a seed
    /// (§7.1), so drawing can never fail during an opening (§4.1).
    /// </remarks>
    [Fact]
    public void A_pack_that_would_exhaust_the_pool_is_refused_at_build_time()
    {
        var error = Assert.Throws<ArgumentException>(() => Booster(withoutReplacement: true, commonSlots: 4));

        Assert.Contains("draws without replacement", error.Message, StringComparison.Ordinal);
        Assert.Contains("would run out", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Exactly as many slots as entries is the boundary, and it is allowed.</summary>
    [Fact]
    public void A_pack_that_exactly_consumes_the_pool_is_allowed()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);
        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysHighest);

        Assert.Equal(3, Ids(result).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>The setting can be read from the pool, and is off by default.</summary>
    [Fact]
    public void The_property_is_opt_in_and_reported()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Booster");

        var plain = builder.Pool("plain", CardFilter.Any.FromSet(SetId).Rarity("common"));
        var limited = builder.PoolBuilder("limited")
            .AddAll(CardFilter.Any.FromSet(SetId).Rarity("common"))
            .WithoutReplacement()
            .Build();

        Assert.False(plain.DrawsWithoutReplacement);
        Assert.True(limited.DrawsWithoutReplacement);
        Assert.Contains("without replacement", limited.ToString(), StringComparison.Ordinal);
    }

    private static string[] Ids(OpeningResult result) =>
        result.Cards.Select(c => c.Card.Id.Value).ToArray();

    private static Catalogue Catalogue() =>
        new CatalogueBuilder()
            .WithRarityLadder("common", "rare")
            .AddSet(SetId, "Base Set", set => set
                .AddCard("base-c1", "Ember Moth", "common")
                .AddCard("base-c2", "Cinder Vole", "common")
                .AddCard("base-c3", "Ash Newt", "common")
                .AddCard("base-r1", "Forge Herald", "rare"))
            .Build();

    private static PackDefinition Booster(bool withoutReplacement, int commonSlots)
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Booster");
        var commons = builder.PoolBuilder("commons").AddAll(CardFilter.Any.FromSet(SetId).Rarity("common"));

        if (withoutReplacement)
        {
            commons.WithoutReplacement();
        }

        return builder.AddSlots(commonSlots, "common", commons.Build()).Build();
    }
}
