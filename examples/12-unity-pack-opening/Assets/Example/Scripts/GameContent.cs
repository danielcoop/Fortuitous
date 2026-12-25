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

        private static readonly VariantDescriptor Foil = new("foil");
        private static readonly VariantDescriptor SecretArt = new("secret-art");

        /// <summary>Every rarity tier the game uses, named once.</summary>
        public static class Tiers
        {
            public static readonly Rarity Common = new("common");
            public static readonly Rarity Uncommon = new("uncommon");
            public static readonly Rarity Rare = new("rare");
            public static readonly Rarity Mythic = new("mythic");

            /// <summary>Off the ladder: a marketing tier, not a rank.</summary>
            public static readonly Rarity Secret = new("secret");

            /// <summary>Off the ladder, and in no pack.</summary>
            public static readonly Rarity Promo = new("promo");
        }

        public static Catalogue BuildCatalogue()
        {
            return new CatalogueBuilder()
                .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
                .AddSet(new SetId(Gloomwood), "Gloomwood", set =>
                {
                    Card(set, "lantern-moth", "Lantern Moth", Tiers.Common);
                    Card(set, "mossback-toad", "Mossback Toad", Tiers.Common);
                    Card(set, "cap-sprout", "Cap Sprout", Tiers.Common);
                    Card(set, "wisp-fox", "Wisp Fox", Tiers.Common);
                    Card(set, "hush-bat", "Hush Bat", Tiers.Common);
                    Card(set, "shellback-sage", "Shellback Sage", Tiers.Common);
                    Card(set, "hollow-stag", "Hollow Stag", Tiers.Uncommon);
                    Card(set, "thornweaver", "Thornweaver", Tiers.Uncommon);
                    Card(set, "fungal-bellringer", "Fungal Bellringer", Tiers.Uncommon);
                    Card(set, "mire-crow", "Mire Crow", Tiers.Uncommon);
                    Card(set, "lamplight-sprite", "Lamplight Sprite", Tiers.Uncommon);

                    // Renamed after release. The old id still resolves, so a collection saved
                    // before the rename keeps working.
                    Card(set, "rootmother", "Rootmother", Tiers.Rare, previousId: "elder-treant");
                    Card(set, "duskfang-alpha", "Duskfang Alpha", Tiers.Rare);
                    Card(set, "barrow-bear", "Barrow Bear", Tiers.Rare);
                    Card(set, "morrowgaze", "Morrowgaze, Owl Queen", Tiers.Mythic);
                    Card(set, "selene", "Selene, Moth Empress", Tiers.Mythic);

                    // A variant is its own printing, linked to its design by the abstract card.
                    set.AddCard(new("morrowgaze-moonbound"), "Morrowgaze, Moonbound", Tiers.Secret,
                        variant: SecretArt, abstractCard: new("morrowgaze"));

                    // Never in packs: "promo" is off the ladder and no pool names it.
                    set.AddCard(new("gloomwood-lantern"), "Gloomwood Lantern", Tiers.Promo);
                })
                .AddSet(new SetId(Skyreach), "Skyreach", set =>
                {
                    Card(set, "gale-kite", "Gale Kite", Tiers.Common);
                    Card(set, "cloud-ram", "Cloud Ram", Tiers.Common);
                    Card(set, "sky-skiff", "Sky Skiff", Tiers.Common);
                    Card(set, "drift-jelly", "Drift Jelly", Tiers.Common);
                    Card(set, "glimmerfin", "Glimmerfin", Tiers.Common);
                    Card(set, "zephyr-darter", "Zephyr Darter", Tiers.Common);
                    Card(set, "brass-gull", "Brass Gull", Tiers.Uncommon);
                    Card(set, "windmill-golem", "Windmill Golem", Tiers.Uncommon);
                    Card(set, "aether-balloonist", "Aether Balloonist", Tiers.Uncommon);
                    Card(set, "beacon-keeper", "Beacon Keeper", Tiers.Uncommon);
                    Card(set, "cloudshell-tortoise", "Cloudshell Tortoise", Tiers.Uncommon);
                    Card(set, "skyforge-dreadnought", "Skyforge Dreadnought", Tiers.Rare);
                    Card(set, "tempest-roc", "Tempest Roc", Tiers.Rare);
                    Card(set, "aloft-gardens", "The Aloft Gardens", Tiers.Rare);
                    Card(set, "zephyra", "Zephyra, Sky Leviathan", Tiers.Mythic);
                    Card(set, "astra", "Astra, Comet Rider", Tiers.Mythic);
                    set.AddCard(new("zephyra-stormborn"), "Zephyra, Stormborn", Tiers.Secret,
                        variant: SecretArt, abstractCard: new("zephyra"));
                })
                .Build();
        }

        /// <summary>A design and its foil: two printings sharing one abstract card.</summary>
        private static void Card(SetBuilder set, string id, string name, Rarity rarity, string previousId = null)
        {
            var design = new AbstractCardId(id);
            var previousIds = previousId == null ? null : new[] { new CardId(previousId) };

            set.AddCard(new CardId(id), name, rarity, abstractCard: design, previousIds: previousIds);
            set.AddCard(new CardId(id + "-" + Foil), name, rarity, Foil, design);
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
            CardFilter Of(Rarity rarity) => CardFilter.Any.FromSet(new SetId(id)).Rarity(rarity);

            // Base printings, never repeated within a pack: a print sheet cannot deal the same
            // card twice. Without-replacement reshapes the pool before the single selection roll,
            // so it costs no extra random draws.
            var commons = b.PoolBuilder($"{id}:common").AddAll(Of(Tiers.Common).WithoutVariant()).WithoutReplacement().Build();
            var uncommons = b.PoolBuilder($"{id}:uncommon").AddAll(Of(Tiers.Uncommon).WithoutVariant()).WithoutReplacement().Build();

            // The two foil slots that make "at least two foils" true of every pack.
            var foilCommons = b.Pool($"{id}:common-foil", Of(Tiers.Common).Variant(Foil));
            var foilUncommons = b.Pool($"{id}:uncommon-foil", Of(Tiers.Uncommon).Variant(Foil));

            // Rare and mythic tiers: each printing's foil weighs a third of its base printing, so
            // one rare in four is foil. Weights are per card, integers, exact.
            var rares = b.PoolBuilder($"{id}:rare")
                .AddAll(Of(Tiers.Rare).WithoutVariant(), 3)
                .AddAll(Of(Tiers.Rare).Variant(Foil), 1)
                .WithoutReplacement()
                .Build();
            var mythics = b.PoolBuilder($"{id}:mythic")
                .AddAll(Of(Tiers.Mythic).WithoutVariant(), 3)
                .AddAll(Of(Tiers.Mythic).Variant(Foil), 1)
                .WithoutReplacement()
                .Build();
            var secrets = b.Pool($"{id}:secret", Of(Tiers.Secret));

            // Every rare slot can upgrade to a mythic, and a mythic to a secret. Each tier's odds
            // are relative to the tier below — "1 in 5" secrets means one mythic in five — and
            // the three rare slots share one counter per tier, so bad-luck protection counts rare
            // slots across packs, not packs.
            var secretTier = new SlotUpgrade(1, secretIn, secrets, new PityRule(new($"{id}:secret"), secretPity));
            var mythicTier = new SlotUpgrade(1, mythicIn, mythics, new PityRule(new($"{id}:mythic"), mythicPity), secretTier);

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
