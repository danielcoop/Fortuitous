using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Examples.InteractiveConsole;

/// <summary>
/// The sample catalogue and its packs.
/// </summary>
/// <remarks>
/// Content is authored code-first here; <c>07-json-content</c> authors the same shapes in JSON.
/// Every name used more than once is declared once, below, as a typed value.
/// </remarks>
internal static class SampleContent
{
    internal static readonly SetId Emberfall = new("emberfall");
    internal static readonly SetId Tidebreak = new("tidebreak");

    /// <summary>Every rarity tier the sample uses.</summary>
    internal static class Tiers
    {
        internal static readonly Rarity Common = new("common");
        internal static readonly Rarity Uncommon = new("uncommon");
        internal static readonly Rarity Rare = new("rare");
        internal static readonly Rarity Mythic = new("mythic");

        /// <summary>Off the ladder: a marketing tier, not a rank. A pack slot names it.</summary>
        internal static readonly Rarity Secret = new("secret");

        /// <summary>Off the ladder, and in no pack.</summary>
        internal static readonly Rarity Promo = new("promo");
    }

    private static class Variants
    {
        internal static readonly VariantDescriptor Foil = new("foil");
        internal static readonly VariantDescriptor SecretArt = new("secret-art");
    }

    /// <summary>
    /// The foil printing in each set. A variant is its own printing with its own id, so a pack
    /// prices it by name rather than by toggling a flag on the regular card.
    /// </summary>
    private static readonly IReadOnlyDictionary<SetId, CardId> FoilMythic =
        new Dictionary<SetId, CardId>
        {
            [Emberfall] = new("ignis-foil"),
            [Tidebreak] = new("nerath-foil"),
        };

    internal static Catalogue BuildCatalogue()
    {
        return new CatalogueBuilder()
            // Rarity is a label; pull odds live in pack slots. The ladder declares ordering in
            // one place. "promo" is deliberately absent from it — off-ladder tiers are unranked
            // and never satisfy a comparison filter.
            .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
            .AddSet(Emberfall, "Emberfall", set => set
                .AddCard(new("cinder-imp"), "Cinder Imp", Tiers.Common)
                .AddCard(new("ash-sprite"), "Ash Sprite", Tiers.Common)
                .AddCard(new("ember-hound"), "Ember Hound", Tiers.Common)
                .AddCard(new("soot-crawler"), "Soot Crawler", Tiers.Common)
                .AddCard(new("flame-herald"), "Flame Herald", Tiers.Uncommon)
                .AddCard(new("magma-drake"), "Magma Drake", Tiers.Uncommon)
                .AddCard(new("pyre-warden"), "Pyre Warden", Tiers.Rare)
                // Renamed after publication. The old id still resolves, so a collection saved
                // before the rename keeps working.
                .AddCard(new("obsidian-colossus"), "Obsidian Colossus", Tiers.Rare,
                    previousIds: [new("obsidian-giant")])
                .AddCard(new("ignis"), "Ignis, the First Flame", Tiers.Mythic,
                    abstractCard: new("ignis"))
                // A variant is its own printing, linked to the same abstract card — not a flag
                // on the card above.
                .AddCard(new("ignis-foil"), "Ignis, the First Flame", Tiers.Mythic,
                    variant: Variants.Foil, abstractCard: new("ignis"))
                // The top of the upgrade chain. Like "promo" it is off the ladder — a secret
                // tier is a marketing tier, not a rank — but unlike promo, a pack slot names it.
                .AddCard(new("ignis-unbound"), "Ignis, Unbound", Tiers.Secret,
                    variant: Variants.SecretArt, abstractCard: new("ignis"))
                // Never appears in packs: promos are unranked, and this pack names its pools
                // explicitly anyway.
                .AddCard(new("emberfall-champion"), "Emberfall Champion", Tiers.Promo))
            .AddSet(Tidebreak, "Tidebreak", set => set
                .AddCard(new("tide-sprite"), "Tide Sprite", Tiers.Common)
                .AddCard(new("reef-crawler"), "Reef Crawler", Tiers.Common)
                .AddCard(new("salt-wraith"), "Salt Wraith", Tiers.Common)
                .AddCard(new("foam-dancer"), "Foam Dancer", Tiers.Common)
                .AddCard(new("current-weaver"), "Current Weaver", Tiers.Uncommon)
                .AddCard(new("depth-stalker"), "Depth Stalker", Tiers.Uncommon)
                .AddCard(new("abyssal-sentinel"), "Abyssal Sentinel", Tiers.Rare)
                .AddCard(new("coral-titan"), "Coral Titan", Tiers.Rare)
                .AddCard(new("nerath"), "Nerath, the Deep Tide", Tiers.Mythic,
                    abstractCard: new("nerath"))
                .AddCard(new("nerath-foil"), "Nerath, the Deep Tide", Tiers.Mythic,
                    variant: Variants.Foil, abstractCard: new("nerath"))
                .AddCard(new("nerath-unbound"), "Nerath, Unbound", Tiers.Secret,
                    variant: Variants.SecretArt, abstractCard: new("nerath")))
            .Build();
    }

    /// <summary>
    /// One booster per set: three commons that never repeat, one uncommon, and a rare slot that
    /// upgrades to mythic 1 in 8 and then again to the secret tier 1 in 4 of those — with
    /// bad-luck protection on each tier.
    /// </summary>
    /// <remarks>
    /// Every pool is scoped to its own set. A catalogue holds every set a game has shipped, so
    /// an unscoped filter would let a Tidebreak card fall out of an Emberfall pack.
    /// </remarks>
    internal static IReadOnlyDictionary<SetId, PackDefinition> BuildPacks(Catalogue catalogue)
    {
        var packs = new Dictionary<SetId, PackDefinition>();

        foreach (var set in catalogue.Sets)
        {
            var id = set.Id;
            var builder = new PackDefinitionBuilder(catalogue, $"{set.Name} Booster");

            // Drawing without replacement is what a physical booster does: commons come off a
            // print sheet, so one pack cannot deal the same common twice. It is an opt-in POOL
            // property, and it reshapes the pool before the single selection roll rather than
            // rejecting and redrawing.
            var commons = builder.PoolBuilder($"{id}:common")
                .AddAll(CardFilter.Any.FromSet(id).Rarity(Tiers.Common))
                .WithoutReplacement()
                .Build();

            var uncommons = builder.Pool($"{id}:uncommon", CardFilter.Any.FromSet(id).Rarity(Tiers.Uncommon));
            var rares = builder.Pool($"{id}:rare", CardFilter.Any.FromSet(id).Rarity(Tiers.Rare));
            var secrets = builder.Pool($"{id}:secret", CardFilter.Any.FromSet(id).Rarity(Tiers.Secret));

            // Authored as odds rather than weights: the foil is 1 in 5 of this pool and the
            // regular printings share what is left, which is how a printed odds sheet reads.
            // Conversion to integer weights is exact, so the pool reads back as these odds.
            var mythics = builder.PoolBuilder($"{id}:mythic")
                .Add(FoilMythic[id], Odds.OneIn(5))
                .Rest(CardFilter.Any.FromSet(id).Rarity(Tiers.Mythic))
                .Build();

            // Upgrades chain, and each tier's odds are relative to the tier below: "1 in 4" here
            // means one in four mythics, not one in four packs — which is how a published odds
            // sheet reads. Each tier carries its own guarantee and its own counter.
            var secretTier = new SlotUpgrade(
                1,
                4,
                secrets,
                new PityRule(new PityCounterKey($"{id}:secret"), threshold: 10),
                null);

            var mythicTier = new SlotUpgrade(
                1,
                8,
                mythics,
                new PityRule(new PityCounterKey($"{id}:mythic"), threshold: 16),
                secretTier);

            packs.Add(
                id,
                builder
                    .AddSlots(3, "common", commons)
                    .AddSlot("uncommon", uncommons)
                    .AddSlot("rare", rares, mythicTier)
                    .Build());
        }

        return packs;
    }

    /// <summary>
    /// Consumer data lives in a side table keyed by <see cref="CardId"/>. Core carries no art,
    /// stats, or flavour text — that is the consumer's, and it never touches the domain model.
    /// </summary>
    internal static IReadOnlyDictionary<CardId, string> FlavourText { get; } =
        new Dictionary<CardId, string>
        {
            [new CardId("ignis")] = "The first ember never truly went out.",
            [new CardId("ignis-foil")] = "The first ember never truly went out.",
            [new CardId("ignis-unbound")] = "Nothing held it. Nothing ever had.",
            [new CardId("nerath")] = "Every tide is a slow answer to an old question.",
            [new CardId("nerath-foil")] = "Every tide is a slow answer to an old question.",
            [new CardId("nerath-unbound")] = "The question, at last, asked back.",
            [new CardId("pyre-warden")] = "She guards the coals, not the flame.",
            [new CardId("obsidian-colossus")] = "Cooled, but never settled.",
            [new CardId("abyssal-sentinel")] = "It has counted every ship.",
            [new CardId("coral-titan")] = "Older than the reef it wears.",
        };
}
