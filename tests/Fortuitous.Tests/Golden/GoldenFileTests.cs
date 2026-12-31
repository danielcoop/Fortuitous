using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Pack outcomes pinned against checked-in files.
/// </summary>
/// <remarks>
/// <see cref="Guards.DeterminismTests"/> pins the generator's raw sequence. These files pin
/// everything between a draw and a card: filter order, weights, odds conversion, pool reshaping,
/// and the order draws are taken in. A silent change to any of those would make saved seeds replay
/// to different cards.
/// <para>
/// Each scenario uses frozen content (<see cref="GoldenContent"/>), so that editing the ordinary
/// test content does not change these files.
/// </para>
/// <para>
/// <b>Most scenarios have a non-empty context.</b> Duplicate protection only changes a draw when
/// the player owns something, and a pity rule only fires once its counter has advanced.
/// </para>
/// </remarks>
public class GoldenFileTests
{
    private const int Seeds = 8;

    [Fact]
    public void A_fresh_player_opening_boosters_is_pinned()
    {
        GoldenFile.Verify("booster-fresh", FreshBoosterText(GoldenContent.Booster(GoldenContent.Catalogue())));
    }

    /// <summary>
    /// Renders the baseline scenario for a given pack.
    /// </summary>
    /// <remarks>
    /// <c>JsonContentTests</c> renders the same scenario from a pack loaded from JSON, and compares
    /// it with the same file. The two must match byte for byte.
    /// </remarks>
    internal static string FreshBoosterText(PackDefinition pack)
    {
        var writer = Writer(
            "booster-fresh",
            "A player who owns nothing, with no policies in force. The baseline: this is what\n" +
            "the pack engine does when no M2 mechanic is engaged.");

        for (ulong seed = 0; seed < Seeds; seed++)
        {
            writer.Write($"seed {seed}", PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed)));
        }

        return writer.ToText();
    }

    [Fact]
    public void Excluding_owned_cards_is_pinned()
    {
        var catalogue = GoldenContent.Catalogue();
        var pack = GoldenContent.Booster(catalogue);

        var context = new OpeningContext(
            CardCollections.Owning(Id("alpha-c1"), Id("alpha-c2"), Id("alpha-u1"), Id("alpha-r1")),
            PityCounters.From((Key(GoldenContent.MythicCounter), 2u)),
            DuplicateProtection.ExcludeOwned);

        var writer = Writer(
            "booster-exclude-owned",
            "A partially built collection with owned cards excluded, and two misses already\n" +
            "standing against the pity counter. Pins the reshaped pools, the ownership snapshot\n" +
            "the opening read, and the counter arithmetic.");

        for (ulong seed = 0; seed < Seeds; seed++)
        {
            writer.Write($"seed {seed}", PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)));
        }

        GoldenFile.Verify("booster-exclude-owned", writer.ToText());
    }

    /// <summary>
    /// A pool without replacement, pinned under a non-empty context.
    /// </summary>
    /// <remarks>
    /// The player owns cards and has a pity counter, so this also pins how removal works together
    /// with duplicate protection, which reshapes the same pool. The three common slots share the
    /// pool, so every pack here removes cards from it.
    /// </remarks>
    [Fact]
    public void Drawing_without_replacement_is_pinned()
    {
        var catalogue = GoldenContent.Catalogue();
        var pack = GoldenContent.BoosterWithoutReplacement(catalogue);

        var context = new OpeningContext(
            CardCollections.Owning(Id("alpha-c1"), Id("alpha-c2"), Id("alpha-u1"), Id("alpha-r1")),
            PityCounters.From((Key(GoldenContent.MythicCounter), 2u)),
            DuplicateProtection.PreferNew(3));

        var writer = Writer(
            "booster-without-replacement",
            "The common pool drawing without replacement, against an owned collection and a\n" +
            "standing pity counter. Pins the removal, its composition with duplicate protection\n" +
            "reweighting the same pool, and that no pack repeats a common.");

        for (ulong seed = 0; seed < Seeds; seed++)
        {
            writer.Write($"seed {seed}", PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)));
        }

        GoldenFile.Verify("booster-without-replacement", writer.ToText());
    }

    [Fact]
    public void Preferring_new_cards_is_pinned()
    {
        var catalogue = GoldenContent.Catalogue();
        var pack = GoldenContent.Booster(catalogue);

        var context = new OpeningContext(
            CardCollections.Owning(Id("alpha-c1"), Id("alpha-c3"), Id("alpha-r2")),
            PityCounters.None,
            DuplicateProtection.PreferNew(4));

        var writer = Writer(
            "booster-prefer-new",
            "Unowned cards weighted four times up. This scenario matters more than it looks:\n" +
            "reweighting changes a pool's total weight, which changes the bound handed to the\n" +
            "generator, which changes how many raw draws its rejection loop consumes. It is the\n" +
            "scenario most sensitive to a change in NextBounded.");

        for (ulong seed = 0; seed < Seeds; seed++)
        {
            writer.Write($"seed {seed}", PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)));
        }

        GoldenFile.Verify("booster-prefer-new", writer.ToText());
    }

    /// <summary>
    /// A three-tier slot, pinned across twenty packs.
    /// </summary>
    /// <remarks>
    /// One opening would only show which pool the chain landed on. Across twenty, the counters show
    /// too: a tier that is not reached does not advance its counter, so the second tier's guarantee
    /// counts mythics and not packs.
    /// </remarks>
    [Fact]
    public void A_multi_tier_upgrade_chain_is_pinned()
    {
        var catalogue = GoldenContent.Catalogue();
        var pack = GoldenContent.TieredBooster(catalogue);

        var random = new Xoshiro256StarStar(seed: 20260831);
        var collection = new Scenarios.RecordingCardCollection();
        var counters = PityCounters.From((Key(GoldenContent.MythicCounter), 2u), (Key(GoldenContent.SecretCounter), 1u));

        var writer = Writer(
            "booster-multi-tier",
            "Twenty packs whose rare slot upgrades into mythics and then again into the promo\n" +
            "tier, each tier carrying its own pity rule. Pins the variable number of upgrade\n" +
            "rolls a chained slot consumes, both counters advancing at their own rates, and the\n" +
            "tier that produced each card (the @2 on an upgrade column).");

        for (var i = 0; i < 20; i++)
        {
            var context = new OpeningContext(collection, counters, DuplicateProtection.ExcludeOwned);
            var result = PackOpener.Open(pack, context, random);

            counters = result.UpdatedPityCounters;
            collection.AddOpening(result);

            writer.Write($"pack {i}", result);
        }

        GoldenFile.Verify("booster-multi-tier", writer.ToText());
    }

    /// <summary>
    /// Limited print runs under every policy that reads the collection.
    /// </summary>
    [Fact]
    public void Protecting_a_pool_with_limited_cards_is_pinned()
    {
        var pack = GoldenContent.LimitedBooster(GoldenContent.LimitedCatalogue());
        var some = CardCollections.Owning(Id("gamma-c1"), Id("gamma-r1"), Id("gamma-r3"), Id("gamma-r4"));
        var all = CardCollections.Owning(
            Id("gamma-c1"), Id("gamma-c2"), Id("gamma-r1"), Id("gamma-r2"), Id("gamma-r3"), Id("gamma-r4"));

        var writer = Writer(
            "booster-limited-run",
            "A rare pool holding ordinary, limited (gamma-r3) and tracked but unlimited (gamma-r4)\n" +
            "cards. An owned limited card stays available while something new remains; the other\n" +
            "two do not. Once everything is owned the pool is exhausted and drawn as authored, so\n" +
            "a finished collection is not handed the limited card in every pack.");

        foreach (var (label, collection, policy) in new[]
        {
            ("exclude, some owned", some, DuplicateProtection.ExcludeOwned),
            ("prefer x4, some owned", some, DuplicateProtection.PreferNew(4)),
            ("exclude, all owned", all, DuplicateProtection.ExcludeOwned),
        })
        {
            var context = new OpeningContext(collection, PityCounters.None, policy);

            for (ulong seed = 0; seed < Seeds; seed++)
            {
                writer.Write($"{label}, seed {seed}", PackOpener.Open(pack, context, new Xoshiro256StarStar(seed)));
            }
        }

        GoldenFile.Verify("booster-limited-run", writer.ToText());
    }

    [Fact]
    public void The_odds_authored_chase_pool_is_pinned()
    {
        var catalogue = GoldenContent.Catalogue();
        var pack = GoldenContent.ChasePack(catalogue);

        var writer = Writer(
            "odds-chase",
            "One slot over a pool authored as odds rather than weights: 1 in 4 the mythic, the\n" +
            "rest shared by rare-or-better. Pins the integer weights the lowest-common-denominator\n" +
            "conversion produced, so a change to that arithmetic cannot pass as a rounding detail.");

        for (ulong seed = 0; seed < 24; seed++)
        {
            writer.Write($"seed {seed}", PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed)));
        }

        GoldenFile.Verify("odds-chase", writer.ToText());
    }

    [Fact]
    public void A_box_of_packs_carrying_state_forward_is_pinned()
    {
        var catalogue = GoldenContent.Catalogue();
        var pack = GoldenContent.Booster(catalogue);

        // One generator for all twenty packs, so that this pins the draw sequence as it continues
        // from one opening to the next.
        var random = new Xoshiro256StarStar(seed: 20260829);
        var collection = new Scenarios.RecordingCardCollection();
        var counters = PityCounters.None;

        var writer = Writer(
            "box-of-packs",
            "Twenty packs from one generator, carrying the collection and the pity counters\n" +
            "forward exactly as a product would. The integration pin: counters advancing and\n" +
            "resetting, protection tightening as the collection fills, and the draw sequence\n" +
            "running continuously rather than restarting per pack.");

        for (var i = 0; i < 20; i++)
        {
            var context = new OpeningContext(collection, counters, DuplicateProtection.ExcludeOwned);
            var result = PackOpener.Open(pack, context, random);

            counters = result.UpdatedPityCounters;
            collection.AddOpening(result);

            writer.Write($"pack {i}", result);
        }

        GoldenFile.Verify("box-of-packs", writer.ToText());
    }

    internal static GoldenWriter Writer(string scenario, string description) =>
        new GoldenWriter(scenario, new Xoshiro256StarStar(0).AlgorithmId, description);
}
