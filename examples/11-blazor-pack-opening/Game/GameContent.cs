using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Examples.BlazorPackOpening.Game;

/// <summary>
/// The catalogue and its packs: two sets designed for this example, each with a booster of its
/// own shape. Built once and shared by every player.
/// </summary>
public sealed class GameContent
{
    internal const string Gloomwood = "gloomwood";
    internal const string Skyreach = "skyreach";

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

        return string.Equals(rarity.Value, "secret", StringComparison.Ordinal)
            ? Catalogue.RarityLadder.Ranked.Count
            : 0;
    }

    private static Catalogue BuildCatalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare", "mythic")
            .AddSet(Gloomwood, "Gloomwood", set => set
                .AddCard("lantern-moth", "Lantern Moth", "common")
                .AddCard("mossback-toad", "Mossback Toad", "common")
                .AddCard("cap-sprout", "Cap Sprout", "common")
                .AddCard("wisp-fox", "Wisp Fox", "common")
                .AddCard("hollow-stag", "Hollow Stag", "uncommon")
                .AddCard("thornweaver", "Thornweaver", "uncommon")
                // Renamed after release. The old id still resolves, so a collection saved
                // before the rename keeps working.
                .AddCard("rootmother", "Rootmother", "rare",
                    previousIds: new[] { "elder-treant" })
                .AddCard("fungal-bellringer", "Fungal Bellringer", "rare")
                .AddCard("morrowgaze", "Morrowgaze, Owl Queen", "mythic",
                    abstractCard: "morrowgaze")
                // A variant is its own printing, linked to the same abstract card — not a flag.
                .AddCard("morrowgaze-foil", "Morrowgaze, Owl Queen", "mythic",
                    variant: "foil", abstractCard: "morrowgaze")
                .AddCard("morrowgaze-moonbound", "Morrowgaze, Moonbound", "secret",
                    variant: "secret-art", abstractCard: "morrowgaze")
                // Never in packs: "promo" is off the ladder and no pool names it. The collection
                // shows it as a card you cannot pull.
                .AddCard("gloomwood-lantern", "Gloomwood Lantern", "promo"))
            .AddSet(Skyreach, "Skyreach", set => set
                .AddCard("gale-kite", "Gale Kite", "common")
                .AddCard("cloud-ram", "Cloud Ram", "common")
                .AddCard("sky-skiff", "Sky Skiff", "common")
                .AddCard("brass-gull", "Brass Gull", "uncommon")
                .AddCard("windmill-golem", "Windmill Golem", "uncommon")
                .AddCard("aether-balloonist", "Aether Balloonist", "uncommon")
                .AddCard("skyforge-dreadnought", "Skyforge Dreadnought", "rare")
                .AddCard("tempest-roc", "Tempest Roc", "rare")
                .AddCard("zephyra", "Zephyra, Sky Leviathan", "mythic",
                    abstractCard: "zephyra")
                .AddCard("zephyra-foil", "Zephyra, Sky Leviathan", "mythic",
                    variant: "foil", abstractCard: "zephyra")
                .AddCard("zephyra-stormborn", "Zephyra, Stormborn", "secret",
                    variant: "secret-art", abstractCard: "zephyra"))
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
            [Gloomwood] = Booster(catalogue, Gloomwood, "Gloomwood Booster", foil: "morrowgaze-foil",
                commons: 3, uncommons: 1, foilOdds: 4, mythicIn: 7, mythicPity: 14, secretIn: 5, secretPity: 8),
            [Skyreach] = Booster(catalogue, Skyreach, "Skyreach Booster", foil: "zephyra-foil",
                commons: 2, uncommons: 2, foilOdds: 5, mythicIn: 6, mythicPity: 12, secretIn: 4, secretPity: 10),
        };
    }

    private static PackDefinition Booster(
        Catalogue catalogue, string id, string name, string foil, int commons, int uncommons,
        uint foilOdds, uint mythicIn, uint mythicPity, uint secretIn, uint secretPity)
    {
        var builder = new PackDefinitionBuilder(catalogue, name);

        // Without replacement: a print sheet cannot deal the same card twice into one pack.
        // It reshapes the pool before the single selection roll rather than rejecting and
        // redrawing, so it costs no extra random draws.
        var commonPool = builder.PoolBuilder($"{id}:common")
            .AddAll(CardFilter.Any.FromSet(id).Rarity("common"))
            .WithoutReplacement()
            .Build();

        var uncommonPool = builder.PoolBuilder($"{id}:uncommon")
            .AddAll(CardFilter.Any.FromSet(id).Rarity("uncommon"))
            .WithoutReplacement()
            .Build();

        var rares = builder.Pool($"{id}:rare", CardFilter.Any.FromSet(id).Rarity("rare"));
        var secrets = builder.Pool($"{id}:secret", CardFilter.Any.FromSet(id).Rarity("secret"));

        // Authored as odds, the way a printed odds sheet reads: the foil is 1 in N of this pool
        // and the regular printing takes the rest. Conversion to integer weights is exact.
        var mythics = builder.PoolBuilder($"{id}:mythic")
            .Add(foil, Odds.OneIn(foilOdds))
            .Rest(CardFilter.Any.FromSet(id).Rarity("mythic"))
            .Build();

        // Each tier's odds are relative to the tier below: the secret tier's "1 in N" means one
        // in N mythics, not one in N packs.
        var secretTier = new SlotUpgrade(1, secretIn, secrets, new PityRule($"{id}:secret", secretPity), null);
        var mythicTier = new SlotUpgrade(1, mythicIn, mythics, new PityRule($"{id}:mythic", mythicPity), secretTier);

        return builder
            .AddSlots(commons, "common", commonPool)
            .AddSlots(uncommons, "uncommon", uncommonPool)
            .AddSlot("rare", rares, mythicTier)
            .Build();
    }
}
