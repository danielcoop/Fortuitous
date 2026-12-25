using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Examples.BlazorPackOpening.Game;

/// <summary>
/// The catalogue and its packs: two sets designed for this example, each with a booster of its
/// own shape. Built once and shared by every player.
/// </summary>
public sealed class GameContent
{
    // Text rather than SetId because the browser is what holds them: they are the page's tab
    // names and its CSS classes, and become a SetId where the content is built.
    internal const string Gloomwood = "gloomwood";
    internal const string Skyreach = "skyreach";

    /// <summary>Every rarity tier the game uses, named once.</summary>
    internal static class Tiers
    {
        internal static readonly Rarity Common = new("common");
        internal static readonly Rarity Uncommon = new("uncommon");
        internal static readonly Rarity Rare = new("rare");
        internal static readonly Rarity Mythic = new("mythic");
        internal static readonly Rarity Secret = new("secret");
        internal static readonly Rarity Promo = new("promo");
    }

    private static class Variants
    {
        internal static readonly VariantDescriptor Foil = new("foil");
        internal static readonly VariantDescriptor SecretArt = new("secret-art");
    }

    public GameContent()
    {
        Catalogue = BuildCatalogue();
        Packs = BuildPacks(Catalogue);
    }

    public Catalogue Catalogue { get; }

    /// <summary>One booster per set, keyed by set id.</summary>
    public IReadOnlyDictionary<string, PackDefinition> Packs { get; }

    /// <summary>
    /// A presentation rank for a rarity. Rarity is a label, not a probability — the catalogue's
    /// ladder says how the ranked tiers order, and "secret" is deliberately off the ladder, so
    /// the example decides for itself that a secret is the most dramatic thing to reveal.
    /// </summary>
    public int PresentationRank(Rarity rarity)
    {
        if (Catalogue.RarityLadder.TryGetRank(rarity, out var rank))
        {
            return rank;
        }

        return rarity == Tiers.Secret
            ? Catalogue.RarityLadder.Ranked.Count
            : 0;
    }

    private static Catalogue BuildCatalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
            .AddSet(new SetId(Gloomwood), "Gloomwood", set => set
                .AddCard(new("lantern-moth"), "Lantern Moth", Tiers.Common)
                .AddCard(new("mossback-toad"), "Mossback Toad", Tiers.Common)
                .AddCard(new("cap-sprout"), "Cap Sprout", Tiers.Common)
                .AddCard(new("wisp-fox"), "Wisp Fox", Tiers.Common)
                .AddCard(new("hollow-stag"), "Hollow Stag", Tiers.Uncommon)
                .AddCard(new("thornweaver"), "Thornweaver", Tiers.Uncommon)
                // Renamed after release. The old id still resolves, so a collection saved
                // before the rename keeps working.
                .AddCard(new("rootmother"), "Rootmother", Tiers.Rare,
                    previousIds: [new("elder-treant")])
                .AddCard(new("fungal-bellringer"), "Fungal Bellringer", Tiers.Rare)
                .AddCard(new("morrowgaze"), "Morrowgaze, Owl Queen", Tiers.Mythic,
                    abstractCard: new("morrowgaze"))
                // A variant is its own printing, linked to the same abstract card — not a flag.
                .AddCard(new("morrowgaze-foil"), "Morrowgaze, Owl Queen", Tiers.Mythic,
                    variant: Variants.Foil, abstractCard: new("morrowgaze"))
                .AddCard(new("morrowgaze-moonbound"), "Morrowgaze, Moonbound", Tiers.Secret,
                    variant: Variants.SecretArt, abstractCard: new("morrowgaze"))
                // Never in packs: "promo" is off the ladder and no pool names it. The collection
                // shows it as a card you cannot pull.
                .AddCard(new("gloomwood-lantern"), "Gloomwood Lantern", Tiers.Promo))
            .AddSet(new SetId(Skyreach), "Skyreach", set => set
                .AddCard(new("gale-kite"), "Gale Kite", Tiers.Common)
                .AddCard(new("cloud-ram"), "Cloud Ram", Tiers.Common)
                .AddCard(new("sky-skiff"), "Sky Skiff", Tiers.Common)
                .AddCard(new("brass-gull"), "Brass Gull", Tiers.Uncommon)
                .AddCard(new("windmill-golem"), "Windmill Golem", Tiers.Uncommon)
                .AddCard(new("aether-balloonist"), "Aether Balloonist", Tiers.Uncommon)
                .AddCard(new("skyforge-dreadnought"), "Skyforge Dreadnought", Tiers.Rare)
                .AddCard(new("tempest-roc"), "Tempest Roc", Tiers.Rare)
                .AddCard(new("zephyra"), "Zephyra, Sky Leviathan", Tiers.Mythic,
                    abstractCard: new("zephyra"))
                .AddCard(new("zephyra-foil"), "Zephyra, Sky Leviathan", Tiers.Mythic,
                    variant: Variants.Foil, abstractCard: new("zephyra"))
                .AddCard(new("zephyra-stormborn"), "Zephyra, Stormborn", Tiers.Secret,
                    variant: Variants.SecretArt, abstractCard: new("zephyra")))
            .Build();
    }

    /// <summary>
    /// Two boosters of different shapes. Gloomwood: three commons, an uncommon and a rare slot.
    /// Skyreach: two commons and two uncommons — neither repeating within a pack — and a rare
    /// slot. Each rare slot upgrades to mythic and then to the secret tier, with a guarantee on
    /// each tier.
    /// </summary>
    private static IReadOnlyDictionary<string, PackDefinition> BuildPacks(Catalogue catalogue)
    {
        return new Dictionary<string, PackDefinition>(StringComparer.Ordinal)
        {
            [Gloomwood] = Booster(catalogue, Gloomwood, "Gloomwood Booster", foil: new("morrowgaze-foil"),
                commons: 3, uncommons: 1, foilOdds: 4, mythicIn: 7, mythicPity: 14, secretIn: 5, secretPity: 8),
            [Skyreach] = Booster(catalogue, Skyreach, "Skyreach Booster", foil: new("zephyra-foil"),
                commons: 2, uncommons: 2, foilOdds: 5, mythicIn: 6, mythicPity: 12, secretIn: 4, secretPity: 10),
        };
    }

    private static PackDefinition Booster(
        Catalogue catalogue, string id, string name, CardId foil, int commons, int uncommons,
        uint foilOdds, uint mythicIn, uint mythicPity, uint secretIn, uint secretPity)
    {
        var builder = new PackDefinitionBuilder(catalogue, name);
        var set = CardFilter.Any.FromSet(new SetId(id));

        // Without replacement: a print sheet cannot deal the same card twice into one pack.
        // It reshapes the pool before the single selection roll rather than rejecting and
        // redrawing, so it costs no extra random draws.
        var commonPool = builder.PoolBuilder($"{id}:common")
            .AddAll(set.Rarity(Tiers.Common))
            .WithoutReplacement()
            .Build();

        var uncommonPool = builder.PoolBuilder($"{id}:uncommon")
            .AddAll(set.Rarity(Tiers.Uncommon))
            .WithoutReplacement()
            .Build();

        var rares = builder.Pool($"{id}:rare", set.Rarity(Tiers.Rare));
        var secrets = builder.Pool($"{id}:secret", set.Rarity(Tiers.Secret));

        // Authored as odds, the way a printed odds sheet reads: the foil is 1 in N of this pool
        // and the regular printing takes the rest. Conversion to integer weights is exact.
        var mythics = builder.PoolBuilder($"{id}:mythic")
            .Add(foil, Odds.OneIn(foilOdds))
            .Rest(set.Rarity(Tiers.Mythic))
            .Build();

        // Each tier's odds are relative to the tier below: the secret tier's "1 in N" means one
        // in N mythics, not one in N packs.
        var secretTier = new SlotUpgrade(1, secretIn, secrets, new PityRule(new($"{id}:secret"), secretPity), null);
        var mythicTier = new SlotUpgrade(1, mythicIn, mythics, new PityRule(new($"{id}:mythic"), mythicPity), secretTier);

        return builder
            .AddSlots(commons, "common", commonPool)
            .AddSlots(uncommons, "uncommon", uncommonPool)
            .AddSlot("rare", rares, mythicTier)
            .Build();
    }
}
