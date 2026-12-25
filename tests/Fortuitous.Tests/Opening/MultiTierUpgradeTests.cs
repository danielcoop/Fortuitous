using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Upgrade chains: a slot several tiers deep, each tier with its own odds and its own guarantee
/// (ROADMAP M11).
/// </summary>
/// <remarks>
/// The shape v1 could not express. A single <c>SlotUpgrade</c> gives a slot one two-way branch,
/// so an ordinary <c>rare -&gt; mythic -&gt; secret</c> product had to flatten into one weighted
/// pool — which costs the product its analytics (every card reports the same pool) and makes
/// "guaranteed mythic every 30, guaranteed secret every 200" inexpressible, because only one
/// tier could carry a pity rule.
/// <para>
/// Two properties matter more than the rest and are tested first: a tier is <b>reached</b> only
/// when the tier below it fires, and a slot with a single upgrade consumes exactly the draws it
/// always did. The second is what makes this additive rather than a seed-invalidating change,
/// and the golden files pinned before chains existed are the wider proof of it.
/// </para>
/// </remarks>
public class MultiTierUpgradeTests
{
    private const string MythicCounter = "mythic";
    private const string SecretCounter = "secret";

    [Fact]
    public void A_higher_tier_is_reached_only_when_the_tier_below_it_fires()
    {
        var pack = TieredPack();

        // Draw order: the first tier's roll, then a second tier roll only if it fired, then the
        // selection roll. A 3 misses the 1-in-4 first tier, so two draws is the whole slot.
        var missed = new ScriptedRandomSource(3, 0);
        var result = PackOpener.Open(pack, OpeningContext.Empty, missed);

        OpeningResultAssert.UpgradedToTier(result, slotIndex: 0, tier: 0);
        Assert.Equal(2, missed.Consumed);
    }

    [Fact]
    public void A_slot_consumes_one_upgrade_roll_per_tier_it_reaches()
    {
        // Reaching the first tier and stopping there: two upgrade rolls, then the selection.
        var stoppedAtTheFirst = new ScriptedRandomSource(0, 2, 0);
        PackOpener.Open(TieredPack(), OpeningContext.Empty, stoppedAtTheFirst);
        Assert.Equal(3, stoppedAtTheFirst.Consumed);

        // Reaching the second: the same count, because the chain ends there.
        var reachedTheSecond = new ScriptedRandomSource(0, 0, 1);
        PackOpener.Open(TieredPack(), OpeningContext.Empty, reachedTheSecond);
        Assert.Equal(3, reachedTheSecond.Consumed);
    }

    /// <summary>
    /// The constraint that made this shippable after the API freeze, stated as a test.
    /// </summary>
    /// <remarks>
    /// A slot with one upgrade must consume exactly the draws it consumed before chains
    /// existed, or every seed a consumer persisted would replay to different cards — the M5.1
    /// precedent, unchanged. The six golden files pinned before this feature are byte-identical
    /// across it, which is the same claim over whole pack outcomes; this one localises it to the
    /// draw count so a failure says which property broke.
    /// </remarks>
    [Fact]
    public void A_slot_with_a_single_upgrade_consumes_exactly_the_draws_it_always_did()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());

        // Three common selections, one uncommon selection, then the rare slot's upgrade roll
        // and its selection roll. Six, as it was in M1.
        var random = new ScriptedRandomSource(0, 0, 0, 0, 0, 0);
        var result = PackOpener.Open(pack, OpeningContext.Empty, random);

        Assert.Equal(6, random.Consumed);
        OpeningResultAssert.UpgradedToTier(result, slotIndex: 4, tier: 1);
    }

    [Fact]
    public void Provenance_names_the_tier_that_produced_the_card()
    {
        var pack = TieredPack();

        var none = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(3, 0));
        OpeningResultAssert.Provenance(none, 0, slotName: "rare", poolName: "rare");
        OpeningResultAssert.UpgradedToTier(none, 0, tier: 0);
        Assert.False(none.Cards[0].WasUpgraded);

        var first = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(0, 2, 0));
        OpeningResultAssert.Provenance(first, 0, slotName: "rare", poolName: "mythic");
        OpeningResultAssert.UpgradedToTier(first, 0, tier: 1);

        var second = PackOpener.Open(pack, OpeningContext.Empty, new ScriptedRandomSource(0, 0, 1));
        OpeningResultAssert.Provenance(second, 0, slotName: "rare", poolName: "secret");
        OpeningResultAssert.UpgradedToTier(second, 0, tier: 2);
        Assert.Equal("t-s2", second.Cards[0].Card.Id.Value);
    }

    /// <summary>
    /// What the pool name alone could not answer (ARCHITECTURE §4.3).
    /// </summary>
    /// <remarks>
    /// Each tier is its own pool, so <c>PoolName</c> already distinguishes them — but only to
    /// somebody who knows the product's pool names. A product asking "how often does the chain
    /// go all the way" is asking a structural question, and this is the structural answer.
    /// </remarks>
    [Fact]
    public void The_tier_is_reported_structurally_rather_than_only_by_pool_name()
    {
        var result = PackOpener.Open(TieredPack(), OpeningContext.Empty, RandomSources.AlwaysLowest);

        Assert.Equal(2, result.Cards[0].UpgradeTier);
        Assert.True(result.Cards[0].WasUpgraded);
        Assert.Equal(UpgradeSource.Roll, result.Cards[0].UpgradeSource);
    }

    [Fact]
    public void Each_tier_advances_its_own_counter()
    {
        // The first tier fires, so its counter resets; the second is reached and misses, so its
        // counter advances. One slot resolution moving two counters in opposite directions is
        // the thing a single upgrade could not do at all.
        var result = PackOpener.Open(
            TieredPack(),
            new OpeningContext(CardCollections.Empty, PityCounters.From((Key(MythicCounter), 2u))),
            new ScriptedRandomSource(0, 2, 0));

        OpeningResultAssert.PityMisses(result, Key(MythicCounter), 0);
        OpeningResultAssert.PityMisses(result, Key(SecretCounter), 1);
    }

    [Fact]
    public void A_tier_that_is_never_reached_never_advances_its_counter()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Unguaranteed First Tier");
        var secret = new SlotUpgrade(
            1,
            3,
            builder.Pool("secret", CardFilter.Any.Rarity("secret")),
            new PityRule(Key(SecretCounter), threshold: 3),
            null);

        // No guarantee on the first tier, so a run of misses really is a run of misses.
        var pack = builder
            .AddSlot(
                "rare",
                builder.Pool("rare", CardFilter.Any.Rarity("rare")),
                new SlotUpgrade(1, 4, builder.Pool("mythic", CardFilter.Any.Rarity("mythic")), null, secret))
            .Build();

        var counters = PityCounters.None;

        for (var i = 0; i < 10; i++)
        {
            var context = new OpeningContext(CardCollections.Empty, counters);
            counters = PackOpener.Open(pack, context, new ScriptedRandomSource(3, 0)).UpdatedPityCounters;
        }

        // Ten packs, no attempt at the second tier, so its guarantee has not moved a step
        // closer. A guarantee at three means three attempts at that tier — not three packs,
        // which is the same "attempts, not packs" rule §4.2 already states.
        Assert.Equal(0u, counters.MissesFor(Key(SecretCounter)));
    }

    /// <summary>
    /// A guarantee below reaches the tier above: pity fires the lower tier, and the chain
    /// carries on from there.
    /// </summary>
    /// <remarks>
    /// "Reached" means the tier below fired, not that it fired <i>on its roll</i> — otherwise a
    /// player whose bad-luck protection finally paid out would be denied the tier above it, and
    /// the guarantee would quietly be worth less than the same result arrived at by luck.
    /// </remarks>
    [Fact]
    public void A_guarantee_on_a_lower_tier_still_reaches_the_tier_above_it()
    {
        var pack = TieredPack();
        var counters = PityCounters.From((Key(MythicCounter), 3u));

        // The fourth consecutive miss against a threshold of four: the first tier is forced,
        // and the second is therefore attempted — a third draw this slot would not otherwise
        // have taken.
        var random = new ScriptedRandomSource(3, 2, 0);
        var result = PackOpener.Open(pack, new OpeningContext(CardCollections.Empty, counters), random);

        OpeningResultAssert.UpgradedToTier(result, slotIndex: 0, tier: 1);
        OpeningResultAssert.UpgradedByPity(result, slotIndex: 0);
        Assert.Equal(3, random.Consumed);

        // Reached and missed, so the second tier's own counter advances for the first time.
        OpeningResultAssert.PityMisses(result, Key(SecretCounter), 1);
    }

    [Fact]
    public void Bad_luck_protection_on_a_higher_tier_forces_it_without_taking_an_extra_draw()
    {
        // Two misses stand against the second tier, whose threshold is three. The first tier
        // fires, the second tier's roll misses, and pity overrides the roll it has already
        // consumed — the rule that kept the draw order intact through M2, applied a tier up.
        var random = new ScriptedRandomSource(0, 2, 1);

        var result = PackOpener.Open(
            TieredPack(),
            new OpeningContext(CardCollections.Empty, PityCounters.From((Key(SecretCounter), 2u))),
            random);

        OpeningResultAssert.UpgradedByPity(result, slotIndex: 0);
        OpeningResultAssert.UpgradedToTier(result, slotIndex: 0, tier: 2);
        Assert.Equal(3, random.Consumed);
        OpeningResultAssert.PityMisses(result, Key(SecretCounter), 0);
    }

    [Fact]
    public void Two_guarantees_on_one_slot_are_expressible_and_declared()
    {
        var pack = TieredPack();

        // "Guaranteed mythic every 4, guaranteed secret every 3" — the sentence a single
        // SlotUpgrade could not say, because PityRule hangs off the upgrade.
        Assert.Equal(new[] { Key(MythicCounter), Key(SecretCounter) }, pack.PityCounterKeys);
    }

    /// <summary>
    /// A consumer validating counter keys against storage must be handed all of them.
    /// </summary>
    /// <remarks>
    /// <c>PityCounterKeys</c> exists because a key that does not match what was persisted reads
    /// as zero misses forever, and a guarantee that never arrives is indistinguishable from bad
    /// luck (§4.2). A chain-blind implementation would return half the keys and the check would
    /// pass while the deeper guarantee silently never fired.
    /// </remarks>
    [Fact]
    public void Counter_keys_are_collected_from_every_tier_across_every_slot()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Two Chained Slots");
        var rares = builder.Pool("rare", CardFilter.Any.Rarity("rare"));
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));
        var secrets = builder.Pool("secret", CardFilter.Any.Rarity("secret"));

        var pack = builder
            .AddSlot("first", rares, Chain(mythics, secrets, MythicCounter, SecretCounter))
            .AddSlot("second", rares, Chain(mythics, secrets, "other-mythic", "other-secret"))
            .Build();

        Assert.Equal(
            new[] { Key(MythicCounter), Key(SecretCounter), Key("other-mythic"), Key("other-secret") },
            pack.PityCounterKeys);
    }

    [Fact]
    public void Two_tiers_of_one_chain_may_not_read_the_same_counter()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Confused");
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));
        var secrets = builder.Pool("secret", CardFilter.Any.Rarity("secret"));

        var error = Assert.Throws<ArgumentException>(
            () => Chain(mythics, secrets, MythicCounter, MythicCounter));

        Assert.Contains(MythicCounter, error.Message, StringComparison.Ordinal);
        Assert.Contains("one counter cannot record the misses of both", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Separate_slots_may_still_share_one_counter()
    {
        // Deliberate and documented (§4.2): several slots can advance one guarantee. Only two
        // tiers of the same chain are refused, and the check must not confuse the two cases.
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Shared");
        var rares = builder.Pool("rare", CardFilter.Any.Rarity("rare"));
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));
        var shared = new PityRule(Key(MythicCounter), threshold: 4);

        var pack = builder
            .AddSlot("first", rares, new SlotUpgrade(1, 4, mythics, shared))
            .AddSlot("second", rares, new SlotUpgrade(1, 4, mythics, shared))
            .Build();

        Assert.Equal(new[] { Key(MythicCounter) }, pack.PityCounterKeys);
    }

    [Fact]
    public void A_chain_is_not_limited_to_two_tiers()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Deep");
        var commons = builder.Pool("common", CardFilter.Any.Rarity("common"));
        var rares = builder.Pool("rare", CardFilter.Any.Rarity("rare"));
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));
        var secrets = builder.Pool("secret", CardFilter.Any.Rarity("secret"));

        var third = new SlotUpgrade(1, 2, secrets, null, null);
        var second = new SlotUpgrade(1, 2, mythics, null, third);
        var first = new SlotUpgrade(1, 2, rares, null, second);

        var pack = builder.AddSlot("common", commons, first).Build();
        var result = PackOpener.Open(pack, OpeningContext.Empty, RandomSources.AlwaysLowest);

        OpeningResultAssert.UpgradedToTier(result, slotIndex: 0, tier: 3);
        OpeningResultAssert.Provenance(result, 0, slotName: "common", poolName: "secret");
    }

    /// <summary>
    /// Composition needed no new thinking, and this is the test that says so.
    /// </summary>
    /// <remarks>
    /// Whichever pool the chain lands on feeds the existing reshaping path unchanged — removal,
    /// then duplicate protection, then the single selection roll. The chain decides <i>which</i>
    /// pool; it does not participate in what happens to that pool afterwards.
    /// </remarks>
    [Fact]
    public void The_pool_a_chain_lands_on_feeds_duplicate_protection_unchanged()
    {
        var result = PackOpener.Open(
            TieredPack(),
            new OpeningContext(
                CardCollections.Owning(Id("t-s1")),
                PityCounters.None,
                DuplicateProtection.ExcludeOwned),
            new ScriptedRandomSource(0, 0, 0));

        OpeningResultAssert.UpgradedToTier(result, slotIndex: 0, tier: 2);
        OpeningResultAssert.DuplicateProtection(result, 0, DuplicateProtectionOutcome.Applied);
        Assert.Equal("t-s2", result.Cards[0].Card.Id.Value);
    }

    [Fact]
    public void Every_tier_of_a_chain_counts_against_a_without_replacement_pool()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Exhausting");
        var rares = builder.Pool("rare", CardFilter.Any.Rarity("rare"));

        // One entry, drawn without replacement, reachable from two slots through their chains.
        var mythics = builder.PoolBuilder("mythic")
            .AddAll(CardFilter.Any.Rarity("mythic"))
            .WithoutReplacement()
            .Build();

        var error = Assert.Throws<ArgumentException>(
            () => builder
                .AddSlot("first", rares, new SlotUpgrade(1, 4, rares, null, new SlotUpgrade(1, 4, mythics)))
                .AddSlot("second", rares, new SlotUpgrade(1, 4, rares, null, new SlotUpgrade(1, 4, mythics)))
                .Build());

        Assert.Contains("would run out", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_chain_renders_the_way_an_odds_sheet_reads()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Readable");
        var mythics = builder.Pool("mythic", CardFilter.Any.Rarity("mythic"));
        var secrets = builder.Pool("secret", CardFilter.Any.Rarity("secret"));

        Assert.Equal(
            "1 in 4 -> mythic (pity 'mythic' at 4), then 1 in 3 -> secret (pity 'secret' at 3)",
            Chain(mythics, secrets, MythicCounter, SecretCounter).ToString());
    }

    [Fact]
    public void A_card_from_a_higher_tier_says_so_when_rendered()
    {
        var result = PackOpener.Open(TieredPack(), OpeningContext.Empty, new ScriptedRandomSource(0, 0, 0));

        Assert.Equal("t-s1 from 'rare' (upgraded to tier 2, pool 'secret')", result.Cards[0].ToString());
    }

    /// <summary>
    /// Two commons, two rares, one mythic, and two off-ladder secrets.
    /// </summary>
    /// <remarks>
    /// A secret tier sits off the rarity ladder in real products — it is a marketing tier rather
    /// than a rank — so it is reachable only by naming it, which is what §2.5 says an unranked
    /// tier is for.
    /// </remarks>
    private static Catalogue Catalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "rare", "mythic")
            .AddSet("tiered", "Tiered Set", set => set
                .AddCard("t-c1", "Kindling", "common")
                .AddCard("t-c2", "Tinder", "common")
                .AddCard("t-r1", "Forge Herald", "rare")
                .AddCard("t-r2", "Slag Colossus", "rare")
                .AddCard("t-m1", "Pyre Unspent", "mythic")
                .AddCard("t-s1", "Pyre Unspent", "secret", variant: "secret-art")
                .AddCard("t-s2", "Forge Herald", "secret", variant: "secret-art"))
            .Build();
    }

    /// <summary>
    /// One slot: rare, 1 in 4 into mythics, 1 in 3 again into secrets, a guarantee on each.
    /// </summary>
    private static PackDefinition TieredPack()
    {
        var catalogue = Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Tiered");

        return builder
            .AddSlot(
                "rare",
                builder.Pool("rare", CardFilter.Any.Rarity("rare")),
                Chain(
                    builder.Pool("mythic", CardFilter.Any.Rarity("mythic")),
                    builder.Pool("secret", CardFilter.Any.Rarity("secret")),
                    MythicCounter,
                    SecretCounter))
            .Build();
    }

    private static SlotUpgrade Chain(CardPool mythics, CardPool secrets, string firstKey, string secondKey)
    {
        var secret = new SlotUpgrade(1, 3, secrets, new PityRule(Key(secondKey), threshold: 3), null);

        return new SlotUpgrade(1, 4, mythics, new PityRule(Key(firstKey), threshold: 4), secret);
    }
}
