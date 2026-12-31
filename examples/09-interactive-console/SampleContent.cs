using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Examples.InteractiveConsole;

/// <summary>
/// The sample catalogue and its packs.
/// </summary>
/// <remarks>
/// Content is written in C# here; <c>07-json-content</c> does the same in JSON. Every name used
/// more than once is declared once, below, as a typed value.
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

        /// <summary>
        /// Off the ladder, because it is a marketing tier and not a rank. A pack slot names it.
        /// </summary>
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
    /// The foil printing in each set. A variant is its own printing with its own id, so a pack sets
    /// its odds by name.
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
            // Rarity is a label; pull odds live in pack slots. The ladder sets the order in one
            // place. "secret" and "promo" are not on it, so they are unranked and never match a
            // comparison filter.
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
                // A variant is its own printing, linked to the same abstract card.
                .AddCard(new("ignis-foil"), "Ignis, the First Flame", Tiers.Mythic,
                    variant: Variants.Foil, abstractCard: new("ignis"))
                // The top of the upgrade chain. Like "promo" it is off the ladder, but a pack slot
                // names it.
                .AddCard(new("ignis-unbound"), "Ignis, Unbound", Tiers.Secret,
                    variant: Variants.SecretArt, abstractCard: new("ignis"))
                // Never appears in packs, because promos are unranked and no pool names this one.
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
    /// upgrades to mythic 1 in 8 and then again to the secret tier 1 in 4 of those, with bad-luck
    /// protection on each tier.
    /// </summary>
    /// <remarks>
    /// Every pool is scoped to its own set. A catalogue holds every set a game has shipped, so
    /// without this an Emberfall pack could contain a Tidebreak card.
    /// </remarks>
    internal static IReadOnlyDictionary<SetId, PackDefinition> BuildPacks(Catalogue catalogue)
    {
        var packs = new Dictionary<SetId, PackDefinition>();

        foreach (var set in catalogue.Sets)
        {
            var id = set.Id;
            var builder = new PackDefinitionBuilder(catalogue, $"{set.Name} Booster");

            // A physical booster cannot deal the same common twice, because commons come off a
            // print sheet. This setting on the POOL does the same. It removes the cards already
            // drawn before the single selection roll, and never redraws.
            var commons = builder.PoolBuilder($"{id}:common")
                .AddAll(CardFilter.Any.FromSet(id).Rarity(Tiers.Common))
                .WithoutReplacement()
                .Build();

            var uncommons = builder.Pool($"{id}:uncommon", CardFilter.Any.FromSet(id).Rarity(Tiers.Uncommon));
            var rares = builder.Pool($"{id}:rare", CardFilter.Any.FromSet(id).Rarity(Tiers.Rare));
            var secrets = builder.Pool($"{id}:secret", CardFilter.Any.FromSet(id).Rarity(Tiers.Secret));

            // Authored as odds, as on a printed odds sheet: the foil is 1 in 5 of this pool and the
            // regular printings share the rest. The conversion to integer weights is exact, so the
            // pool can report these odds.
            var mythics = builder.PoolBuilder($"{id}:mythic")
                .Add(FoilMythic[id], Odds.OneIn(5))
                .Rest(CardFilter.Any.FromSet(id).Rarity(Tiers.Mythic))
                .Build();

            // Each tier's odds are relative to the tier below, as on a published odds sheet: "1 in
            // 4" here means one in four mythics, not one in four packs. Each tier has its own
            // guarantee and its own counter.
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
    /// Flavour text, in a table keyed by <see cref="CardId"/>. Core holds no art, stats or flavour
    /// text, so a consumer keeps its own.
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
