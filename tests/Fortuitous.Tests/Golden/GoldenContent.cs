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
                new SlotUpgrade(1, 8, Chase(catalogue), new PityRule(MythicCounter, threshold: 6)))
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
                new SlotUpgrade(1, 8, Chase(catalogue), new PityRule(MythicCounter, threshold: 6)))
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
