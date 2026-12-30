using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Frozen content for the golden files. **Do not edit.**
/// </summary>
/// <remarks>
/// Every golden file is a function of this content, so changing a card, a rarity, an authoring
/// order, or a pool weight here invalidates all of them at once. That is correct — the content
/// really did change — but it is only useful if it never happens by accident.
/// <para>
/// This is deliberately separate from <see cref="TestContent"/>. Sharing it would mean that
/// adding one card to make an unrelated test readable rewrites every pinned outcome in the
/// repository, and the resulting diff would be so routine that nobody would read it. A golden
/// file that is regenerated on reflex protects nothing.
/// </para>
/// <para>
/// Two sets, because set scoping is invisible against one. An off-ladder <c>promo</c> tier,
/// because a comparison filter that started matching it would otherwise be silent.
/// </para>
/// </remarks>
public static class GoldenContent
{
    internal const string Alpha = "alpha";
    internal const string Beta = "beta";
    internal const string MythicCounter = "alpha:mythic";
    internal const string SecretCounter = "alpha:secret";

    internal static Catalogue Catalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare", "mythic")
            .AddSet(Alpha, "Alpha Set", set => set
                .AddCard("alpha-c1", "Ember Moth", "common")
                .AddCard("alpha-c2", "Cinder Vole", "common")
                .AddCard("alpha-c3", "Ash Newt", "common")
                .AddCard("alpha-c4", "Soot Finch", "common")
                .AddCard("alpha-u1", "Kiln Warden", "uncommon")
                .AddCard("alpha-u2", "Flue Serpent", "uncommon")
                .AddCard("alpha-r1", "Forge Herald", "rare")
                .AddCard("alpha-r2", "Slag Colossus", "rare")
                .AddCard("alpha-m1", "Pyre, the Unspent", "mythic")
                .AddCard("alpha-p1", "Alpha Promo", "promo"))
            .AddSet(Beta, "Beta Set", set => set
                .AddCard("beta-c1", "Tide Moth", "common")
                .AddCard("beta-c2", "Silt Vole", "common")
                .AddCard("beta-r1", "Reef Herald", "rare")
                .AddCard("beta-m1", "Nerath, the Unspent", "mythic"))
            .Build();
    }

    /// <summary>
    /// Three commons, one uncommon, and an Alpha-scoped rare slot upgrading 1 in 8 into a chase
    /// pool, guaranteed by the sixth attempt.
    /// </summary>
    internal static PackDefinition Booster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Alpha Booster");
        var scope = CardFilter.Any.FromSet(Alpha);

        return builder
            .AddSlots(3, "common", builder.Pool("alpha:common", scope.Rarity("common")))
            .AddSlot("uncommon", builder.Pool("alpha:uncommon", scope.Rarity("uncommon")))
            .AddSlot(
                "rare",
                builder.Pool("alpha:rare", scope.Rarity("rare")),
                new SlotUpgrade(1, 8, Chase(catalogue), new PityRule(Key(MythicCounter), threshold: 6)))
            .Build();
    }

    /// <summary>
    /// The same booster with its common pool drawing without replacement (M5.1).
    /// </summary>
    /// <remarks>
    /// Deliberately identical to <see cref="Booster"/> in every other respect, so the golden
    /// file it produces differs from <c>booster-fresh</c> in exactly one variable. The three
    /// common slots share the pool, which is the arrangement the property exists for.
    /// </remarks>
    internal static PackDefinition BoosterWithoutReplacement(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Alpha Booster");
        var scope = CardFilter.Any.FromSet(Alpha);

        var commons = builder.PoolBuilder("alpha:common")
            .AddAll(scope.Rarity("common"))
            .WithoutReplacement()
            .Build();

        return builder
            .AddSlots(3, "common", commons)
            .AddSlot("uncommon", builder.Pool("alpha:uncommon", scope.Rarity("uncommon")))
            .AddSlot(
                "rare",
                builder.Pool("alpha:rare", scope.Rarity("rare")),
                new SlotUpgrade(1, 8, Chase(catalogue), new PityRule(Key(MythicCounter), threshold: 6)))
            .Build();
    }

    /// <summary>
    /// The same booster with a three-deep rare slot: rare, upgrading into mythics, upgrading
    /// again into the off-ladder promo tier — each tier carrying its own pity rule.
    /// </summary>
    /// <remarks>
    /// The shape of an ordinary modern product, and the one v1 could not express: two
    /// guarantees on one slot, and provenance that can tell a mythic pull from a secret one.
    /// <para>
    /// Built from the frozen catalogue without adding a card to it — the promo tier is already
    /// there, off the ladder, reachable only by naming it. Odds are shortened from a product's
    /// (1 in 4, then 1 in 3, rather than 1 in 8 then 1 in 25) so that twenty packs actually
    /// exercise every route through the chain instead of pinning twenty misses.
    /// </para>
    /// </remarks>
    internal static PackDefinition TieredBooster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Alpha Tiered Booster");
        var scope = CardFilter.Any.FromSet(Alpha);

        var secret = new SlotUpgrade(
            1,
            3,
            builder.Pool("alpha:secret", scope.Rarity("promo")),
            new PityRule(Key(SecretCounter), threshold: 3));

        var mythic = new SlotUpgrade(
            1,
            4,
            builder.Pool("alpha:mythic", scope.Rarity("mythic")),
            new PityRule(Key(MythicCounter), threshold: 4),
            secret);

        return builder
            .AddSlots(3, "common", builder.Pool("alpha:common", scope.Rarity("common")))
            .AddSlot("uncommon", builder.Pool("alpha:uncommon", scope.Rarity("uncommon")))
            .AddSlot("rare", builder.Pool("alpha:rare", scope.Rarity("rare")), mythic)
            .Build();
    }

    /// <summary>
    /// A set with limited cards in it, separate so that nothing pinned before it can move.
    /// </summary>
    internal static Catalogue LimitedCatalogue()
    {
        var rare = new Rarity("rare");

        return new CatalogueBuilder()
            .WithRarityLadder("common", "rare")
            .AddSet("gamma", "Gamma Set", set => set
                .AddCard("gamma-c1", "Dune Moth", "common")
                .AddCard("gamma-c2", "Grit Vole", "common")
                .AddCard("gamma-r1", "Mesa Herald", "rare")
                .AddCard("gamma-r2", "Salt Colossus", "rare")
                .AddCard(new CardId("gamma-r3"), "Oasis, Numbered", rare, PrintRun.Limited(500))
                .AddCard(new CardId("gamma-r4"), "Mirage, Tracked", rare, PrintRun.Unlimited))
            .Build();
    }

    /// <summary>Two commons, and two rares drawn from a pool holding every kind of print run.</summary>
    internal static PackDefinition LimitedBooster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Gamma Booster");

        return builder
            .AddSlots(2, "common", builder.Pool("gamma:common", CardFilter.Any.Rarity("common")))
            .AddSlots(2, "rare", builder.Pool("gamma:rare", CardFilter.Any.Rarity("rare")))
            .Build();
    }

    /// <summary>
    /// A one-slot pack over the odds-authored chase pool, so the integer weights produced by the
    /// lowest-common-denominator conversion are pinned directly rather than through a booster.
    /// </summary>
    internal static PackDefinition ChasePack(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Chase Pack");

        return builder.AddSlot("chase", Chase(catalogue)).Build();
    }

    /// <summary>"1 in 4 of this slot is the mythic, the rest are rares" — Alpha only.</summary>
    internal static CardPool Chase(Catalogue catalogue)
    {
        return new CardPoolBuilder(catalogue, "alpha:chase")
            .Add("alpha-m1", Odds.OneIn(4))
            .Rest(CardFilter.Any.FromSet(Alpha).RarityAtLeast("rare"))
            .Build();
    }
}
