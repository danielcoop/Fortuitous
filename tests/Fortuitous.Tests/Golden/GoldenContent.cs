using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Frozen content for the golden files. **Do not edit.**
/// </summary>
/// <remarks>
/// Every golden file depends on this content, so changing a card, a rarity, the authoring order or
/// a pool weight here invalidates all of them at once.
/// <para>
/// It is separate from <see cref="TestContent"/>, so that adding a card for an unrelated test does
/// not rewrite every pinned outcome. Nobody would read a diff that routine.
/// </para>
/// <para>
/// There are two sets, so that a mistake in set scoping shows, and an off-ladder <c>promo</c> tier,
/// so that a comparison filter that starts to match it shows too.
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
    /// The same booster with its common pool drawing without replacement.
    /// </summary>
    /// <remarks>
    /// It is identical to <see cref="Booster"/> in every other way, so its golden file differs from
    /// <c>booster-fresh</c> for this reason only. The three common slots share the pool.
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
    /// The same booster with a three-tier rare slot: a rare, which can upgrade to a mythic, which
    /// can upgrade to an off-ladder promo. Each upgrade has its own pity rule.
    /// </summary>
    /// <remarks>
    /// The odds are shorter than a real product's (1 in 4, then 1 in 3), so that twenty packs take
    /// every route through the chain.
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
    /// A one-slot pack over the odds-authored chase pool, so that the integer weights converted
    /// from the odds are pinned directly.
    /// </summary>
    internal static PackDefinition ChasePack(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Chase Pack");

        return builder.AddSlot("chase", Chase(catalogue)).Build();
    }

    /// <summary>"1 in 4 of this slot is the mythic, the rest are rares", from Alpha only.</summary>
    internal static CardPool Chase(Catalogue catalogue)
    {
        return new CardPoolBuilder(catalogue, "alpha:chase")
            .Add("alpha-m1", Odds.OneIn(4))
            .Rest(CardFilter.Any.FromSet(Alpha).RarityAtLeast("rare"))
            .Build();
    }
}
