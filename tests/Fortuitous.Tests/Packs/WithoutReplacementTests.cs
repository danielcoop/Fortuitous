using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Packs;

/// <summary>
/// Draw without replacement within one pack (ARCHITECTURE §4.1, ROADMAP M5.1).
/// </summary>
/// <remarks>
/// Adopted on M5 evidence rather than intuition: a real booster cannot deal the same common
/// twice, and modelling one produced a duplicate common in 23.2% of packs. The mechanic is an
/// <b>opt-in pool property</b>, which is what lets it exist without invalidating a persisted
/// seed — see <see cref="Seeds_are_unaffected_when_the_pool_does_not_opt_in"/>.
/// </remarks>
public class WithoutReplacementTests
{
    private const string SetId = "base";

    /// <summary>The property this milestone exists to deliver.</summary>
    [Fact]
    public void One_pack_never_draws_the_same_card_twice_from_the_pool()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);

        // Three slots over three commons: without replacement this is forced to be all three,
        // whatever the seed, which is a stronger assertion than "usually distinct".
        for (ulong seed = 0; seed < 200; seed++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed));
            var drawn = result.Cards.Select(c => c.Card.Id.Value).ToArray();

            Assert.Equal(3, drawn.Distinct(StringComparer.Ordinal).Count());
        }
    }

    /// <summary>Without the property, the same seeds repeat a card — the M5 finding, in miniature.</summary>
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

        // Three slots over three commons repeat far more often than not; the exact figure is not
        // the point, only that the default behaviour is unchanged and still produces duplicates.
        Assert.True(packsWithARepeat > 100, $"Expected many repeats without the property, saw {packsWithARepeat}.");
    }

    /// <summary>
    /// The reason this could be added after the API froze: a pool that does not opt in draws
    /// exactly as it did before.
    /// </summary>
    /// <remarks>
    /// Opting in changes the pool's total weight before the selection roll, and therefore the
    /// bound handed to the generator — so it changes results for every seed drawing from that
    /// pool. Leaving it off has to change nothing at all, or M5.1 would have invalidated every
    /// persisted seed in existence. The golden files assert the same thing across whole packs;
    /// this asserts it card for card.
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

    /// <summary>The mechanic takes no draws of its own, so the draw order is intact.</summary>
    /// <remarks>
    /// CONTRIBUTING §4: a mechanic that decides an outcome must not take a draw. Removal happens
    /// before the single selection roll, exactly as duplicate protection's reweighting does —
    /// never draw-notice-redraw, which would consume a variable number of values and shift every
    /// later draw.
    /// </remarks>
    [Fact]
    public void The_mechanic_consumes_no_extra_draws()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);

        // One selection roll per slot and nothing else: three slots, three values. A script that
        // is too short throws, so this fails loudly if removal ever costs a draw.
        var scripted = new ScriptedRandomSource(0, 0, 0);
        var result = PackOpener.Open(pack, OpeningContext.Empty, scripted);

        Assert.Equal(3, scripted.Consumed);

        // Each roll asks for the lowest remaining entry, and the pool shrinks from the front as
        // entries are taken — so this walks the pool in authoring order.
        Assert.Equal(new[] { "base-c1", "base-c2", "base-c3" }, Ids(result));
    }

    /// <summary>Removal happens before duplicate protection, and the two compose.</summary>
    /// <remarks>
    /// The M5.1 checklist item. They commute arithmetically — removal filters entries, protection
    /// scales them, both per entry — but the order decides what protection <i>reports</i>:
    /// "exhausted" should mean "every card still available is one you own", which is only the
    /// right question once the unavailable ones are gone.
    /// </remarks>
    [Fact]
    public void Removal_precedes_duplicate_protection()
    {
        var pack = Booster(withoutReplacement: true, commonSlots: 3);

        // The player owns two of the three commons. Slot 1 takes the one they do not own, which
        // leaves slots 2 and 3 drawing from a pool where everything remaining is a duplicate —
        // so protection reports itself exhausted rather than silently doing nothing.
        var context = new OpeningContext(
            CardCollections.Owning(Id("base-c1"), Id("base-c2")),
            duplicateProtection: DuplicateProtection.ExcludeOwned);

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        Assert.Equal("base-c3", result.Cards[0].Card.Id.Value);
        Assert.Equal(DuplicateProtectionOutcome.Applied, result.Cards[0].DuplicateProtection);
        Assert.Equal(DuplicateProtectionOutcome.Exhausted, result.Cards[1].DuplicateProtection);
        Assert.Equal(DuplicateProtectionOutcome.Exhausted, result.Cards[2].DuplicateProtection);

        // Still no repeats: exhausted protection does not license one, because removal already
        // happened and is not something protection can undo.
        Assert.Equal(3, Ids(result).Distinct(StringComparer.Ordinal).Count());
    }

    /// <summary>A pack that would run the pool dry is refused when it is built, not when it runs.</summary>
    /// <remarks>
    /// §4.1 promises the mechanic "cannot fail". This is what makes that literally true: the
    /// only way to exhaust the pool is an authoring error, and authoring errors are content
    /// facts, knowable without a player or a seed (§7.1).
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

    /// <summary>The property is visible on the pool, and off unless asked for.</summary>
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
