using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Pack outcomes pinned against checked-in files (ROADMAP M3).
/// </summary>
/// <remarks>
/// <see cref="Guards.DeterminismTests"/> pins the PRNG's raw sequence, which catches a change to the
/// generator and nothing else. Everything between a draw and a card — filter ordering, weight
/// assignment, odds conversion, pool reshaping, the order draws are consumed in — could change
/// silently, and every seed a consumer had persisted would quietly replay to different cards.
/// These files are what stands in the way.
/// <para>
/// Each scenario runs against frozen content (<see cref="GoldenContent"/>) so that editing the
/// ordinary test content does not rewrite every expectation in the repository.
/// </para>
/// <para>
/// <b>A non-empty context is the point.</b> Files pinned over <see cref="OpeningContext.Empty"/>
/// would not have caught anything M2 introduced: duplicate protection only alters a draw when
/// the player owns something, and a pity rule only fires once a counter has advanced.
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
    /// Shared with <c>JsonContentTests</c>, which renders the same scenario from a pack loaded
    /// out of a JSON document and verifies it against this same file. That is the M4 exit
    /// criterion in its strongest form: not "the cards agree" but "the JSON-authored pack
    /// reproduces, byte for byte, a file written from code-first content".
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
    /// The M5.1 property, pinned under a non-empty context (ROADMAP M5.1).
    /// </summary>
    /// <remarks>
    /// A golden file over <c>OpeningContext.Empty</c> would pin the removal but not its
    /// interaction with the mechanic that reshapes the same pool — so this carries owned cards
    /// and a standing pity counter, exactly as the other context-bearing scenarios do. The three
    /// common slots draw from one pool, so every pack here is a place the property fires.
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
    /// A three-deep upgrade chain, pinned across a run of packs (ROADMAP M11).
    /// </summary>
    /// <remarks>
    /// A single opening would pin which pool a chain landed on and nothing else. What actually
    /// needed pinning is the arithmetic across packs: a slot consumes one upgrade roll per tier
    /// it <i>reaches</i>, and a tier that is never reached never advances its counter — so the
    /// second tier's guarantee counts mythics rather than packs, and the two counters move at
    /// completely different rates. Twenty packs from one generator is the only shape that shows
    /// it, and it is the shape a run of draws would break first.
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
    /// Limited print runs under every policy that reads the collection (ROADMAP M12).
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

        // One generator across twenty packs, not twenty seeded generators: this pins the draw
        // sequence continuing across openings, which is how a real session consumes it.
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
