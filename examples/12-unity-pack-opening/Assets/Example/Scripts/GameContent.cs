using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace PackOpening
{
    /// <summary>
    /// The catalogue and the two boosters, authored in code with the library's builders.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each set has sixteen designs — six commons, five uncommons, three rares and two mythics —
    /// and every one of them is also printed as a foil. On top of that a secret-art printing of
    /// one mythic, and for Gloomwood a promo that no pack contains.
    /// </para>
    /// <para>
    /// A booster is ten cards: four commons, three uncommons and three rares, where each rare can
    /// upgrade to a mythic, and a mythic further to a secret. At least two of the ten are foils.
    /// The library has no pack-wide "at least N foils" rule — constraints across slots are
    /// excluded by design — so the guarantee is built the way printed products build it: one
    /// common slot and one uncommon slot always draw foils, and the rare slots can roll one too.
    /// </para>
    /// </remarks>
    public static class GameContent
    {
        public const string Gloomwood = "gloomwood";
        public const string Skyreach = "skyreach";

        private const string Foil = "foil";

        public static Catalogue BuildCatalogue()
        {
            return new CatalogueBuilder()
                .WithRarityLadder("common", "uncommon", "rare", "mythic")
                .AddSet(Gloomwood, "Gloomwood", set =>
                {
                    Card(set, "lantern-moth", "Lantern Moth", "common");
                    Card(set, "mossback-toad", "Mossback Toad", "common");
                    Card(set, "cap-sprout", "Cap Sprout", "common");
                    Card(set, "wisp-fox", "Wisp Fox", "common");
                    Card(set, "hush-bat", "Hush Bat", "common");
                    Card(set, "shellback-sage", "Shellback Sage", "common");
                    Card(set, "hollow-stag", "Hollow Stag", "uncommon");
                    Card(set, "thornweaver", "Thornweaver", "uncommon");
                    Card(set, "fungal-bellringer", "Fungal Bellringer", "uncommon");
                    Card(set, "mire-crow", "Mire Crow", "uncommon");
                    Card(set, "lamplight-sprite", "Lamplight Sprite", "uncommon");

                    // Renamed after release. The old id still resolves, so a collection saved
                    // before the rename keeps working.
                    Card(set, "rootmother", "Rootmother", "rare", previousIds: new[] { "elder-treant" });
                    Card(set, "duskfang-alpha", "Duskfang Alpha", "rare");
                    Card(set, "barrow-bear", "Barrow Bear", "rare");
                    Card(set, "morrowgaze", "Morrowgaze, Owl Queen", "mythic");
                    Card(set, "selene", "Selene, Moth Empress", "mythic");

                    // A variant is its own printing, linked to its design by the abstract card.
                    set.AddCard("morrowgaze-moonbound", "Morrowgaze, Moonbound", "secret",
                        variant: "secret-art", abstractCard: "morrowgaze");

                    // Never in packs: "promo" is off the ladder and no pool names it.
                    set.AddCard("gloomwood-lantern", "Gloomwood Lantern", "promo");
                })
                .AddSet(Skyreach, "Skyreach", set =>
                {
                    Card(set, "gale-kite", "Gale Kite", "common");
                    Card(set, "cloud-ram", "Cloud Ram", "common");
                    Card(set, "sky-skiff", "Sky Skiff", "common");
                    Card(set, "drift-jelly", "Drift Jelly", "common");
                    Card(set, "glimmerfin", "Glimmerfin", "common");
                    Card(set, "zephyr-darter", "Zephyr Darter", "common");
                    Card(set, "brass-gull", "Brass Gull", "uncommon");
                    Card(set, "windmill-golem", "Windmill Golem", "uncommon");
                    Card(set, "aether-balloonist", "Aether Balloonist", "uncommon");
                    Card(set, "beacon-keeper", "Beacon Keeper", "uncommon");
                    Card(set, "cloudshell-tortoise", "Cloudshell Tortoise", "uncommon");
                    Card(set, "skyforge-dreadnought", "Skyforge Dreadnought", "rare");
                    Card(set, "tempest-roc", "Tempest Roc", "rare");
                    Card(set, "aloft-gardens", "The Aloft Gardens", "rare");
                    Card(set, "zephyra", "Zephyra, Sky Leviathan", "mythic");
                    Card(set, "astra", "Astra, Comet Rider", "mythic");
                    set.AddCard("zephyra-stormborn", "Zephyra, Stormborn", "secret",
                        variant: "secret-art", abstractCard: "zephyra");
                })
                .Build();
        }

        /// <summary>A design and its foil: two printings sharing one abstract card.</summary>
        private static void Card(SetBuilder set, string id, string name, string rarity, string[] previousIds = null)
        {
            set.AddCard(id, name, rarity, abstractCard: id, previousIds: previousIds);
            set.AddCard(id + "-" + Foil, name, rarity, variant: Foil, abstractCard: id);
        }

        public static IReadOnlyDictionary<string, PackDefinition> BuildPacks(Catalogue catalogue)
        {
            return new Dictionary<string, PackDefinition>(StringComparer.Ordinal)
            {
                [Gloomwood] = Booster(catalogue, Gloomwood, "Gloomwood Booster",
                    mythicIn: 10, mythicPity: 30, secretIn: 5, secretPity: 10),
                [Skyreach] = Booster(catalogue, Skyreach, "Skyreach Booster",
                    mythicIn: 9, mythicPity: 27, secretIn: 4, secretPity: 8),
            };
        }

        private static PackDefinition Booster(
            Catalogue catalogue, string id, string name, uint mythicIn, uint mythicPity, uint secretIn, uint secretPity)
        {
            var b = new PackDefinitionBuilder(catalogue, name);
            CardFilter Of(string rarity) => CardFilter.Any.FromSet(id).Rarity(rarity);

            // Base printings, never repeated within a pack: a print sheet cannot deal the same
            // card twice. Without-replacement reshapes the pool before the single selection roll,
            // so it costs no extra random draws.
            var commons = b.PoolBuilder($"{id}:common").AddAll(Of("common").WithoutVariant()).WithoutReplacement().Build();
            var uncommons = b.PoolBuilder($"{id}:uncommon").AddAll(Of("uncommon").WithoutVariant()).WithoutReplacement().Build();

            // The two foil slots that make "at least two foils" true of every pack.
            var foilCommons = b.Pool($"{id}:common-foil", Of("common").Variant(Foil));
            var foilUncommons = b.Pool($"{id}:uncommon-foil", Of("uncommon").Variant(Foil));

            // Rare and mythic tiers: each printing's foil weighs a third of its base printing, so
            // one rare in four is foil. Weights are per card, integers, exact.
            var rares = b.PoolBuilder($"{id}:rare")
                .AddAll(Of("rare").WithoutVariant(), 3)
                .AddAll(Of("rare").Variant(Foil), 1)
                .WithoutReplacement()
                .Build();
            var mythics = b.PoolBuilder($"{id}:mythic")
                .AddAll(Of("mythic").WithoutVariant(), 3)
                .AddAll(Of("mythic").Variant(Foil), 1)
                .WithoutReplacement()
                .Build();
            var secrets = b.Pool($"{id}:secret", Of("secret"));

            // Every rare slot can upgrade to a mythic, and a mythic to a secret. Each tier's odds
            // are relative to the tier below — "1 in 5" secrets means one mythic in five — and
            // the three rare slots share one counter per tier, so bad-luck protection counts rare
            // slots across packs, not packs.
            var secretTier = new SlotUpgrade(1, secretIn, secrets, new PityRule($"{id}:secret", secretPity));
            var mythicTier = new SlotUpgrade(1, mythicIn, mythics, new PityRule($"{id}:mythic", mythicPity), secretTier);

            return b
                .AddSlots(3, "common", commons)
                .AddSlot("common foil", foilCommons)
                .AddSlots(2, "uncommon", uncommons)
                .AddSlot("uncommon foil", foilUncommons)
                .AddSlots(3, "rare", rares, mythicTier)
                .Build();
        }
    }
}
