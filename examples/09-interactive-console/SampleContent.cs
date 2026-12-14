using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Examples.InteractiveConsole;

/// <summary>
/// The sample catalogue and its packs.
/// </summary>
/// <remarks>
/// Content is authored code-first, which is the only authoring path today; a JSON loader
/// arrives with <c>Fortuitous.Json</c> (ROADMAP M4).
/// </remarks>
internal static class SampleContent
{
    internal const string Emberfall = "emberfall";
    internal const string Tidebreak = "tidebreak";

    /// <summary>
    /// The foil printing in each set. A variant is its own printing with its own id, so a pack
    /// prices it by name rather than by toggling a flag on the regular card.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> FoilMythic =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Emberfall] = "ignis-foil",
            [Tidebreak] = "nerath-foil",
        };

    internal static Catalogue BuildCatalogue()
    {
        return new CatalogueBuilder()
            // Rarity is a label; pull odds live in pack slots. The ladder declares ordering in
            // one place. "promo" is deliberately absent from it — off-ladder tiers are unranked
            // and never satisfy a comparison filter.
            .WithRarityLadder("common", "uncommon", "rare", "mythic")
            .AddSet(Emberfall, "Emberfall", set => set
                .AddCard("cinder-imp", "Cinder Imp", "common")
                .AddCard("ash-sprite", "Ash Sprite", "common")
                .AddCard("ember-hound", "Ember Hound", "common")
                .AddCard("soot-crawler", "Soot Crawler", "common")
                .AddCard("flame-herald", "Flame Herald", "uncommon")
                .AddCard("magma-drake", "Magma Drake", "uncommon")
                .AddCard("pyre-warden", "Pyre Warden", "rare")
                // Renamed after publication. The old id still resolves, so a collection saved
                // before the rename keeps working.
                .AddCard("obsidian-colossus", "Obsidian Colossus", "rare",
                    previousIds: new[] { "obsidian-giant" })
                .AddCard("ignis", "Ignis, the First Flame", "mythic",
                    abstractCard: "ignis")
                // A variant is its own printing, linked to the same abstract card — not a flag
                // on the card above.
                .AddCard("ignis-foil", "Ignis, the First Flame", "mythic",
                    variant: "foil", abstractCard: "ignis")
                // The top of the upgrade chain. Like "promo" it is off the ladder — a secret
                // tier is a marketing tier, not a rank — but unlike promo, a pack slot names it.
                .AddCard("ignis-unbound", "Ignis, Unbound", "secret",
                    variant: "secret-art", abstractCard: "ignis")
                // Never appears in packs: promos are unranked, and this pack names its pools
                // explicitly anyway.
                .AddCard("emberfall-champion", "Emberfall Champion", "promo"))
            .AddSet(Tidebreak, "Tidebreak", set => set
                .AddCard("tide-sprite", "Tide Sprite", "common")
                .AddCard("reef-crawler", "Reef Crawler", "common")
                .AddCard("salt-wraith", "Salt Wraith", "common")
                .AddCard("foam-dancer", "Foam Dancer", "common")
                .AddCard("current-weaver", "Current Weaver", "uncommon")
                .AddCard("depth-stalker", "Depth Stalker", "uncommon")
                .AddCard("abyssal-sentinel", "Abyssal Sentinel", "rare")
                .AddCard("coral-titan", "Coral Titan", "rare")
                .AddCard("nerath", "Nerath, the Deep Tide", "mythic",
                    abstractCard: "nerath")
                .AddCard("nerath-foil", "Nerath, the Deep Tide", "mythic",
                    variant: "foil", abstractCard: "nerath")
                .AddCard("nerath-unbound", "Nerath, Unbound", "secret",
                    variant: "secret-art", abstractCard: "nerath"))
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
    internal static IReadOnlyDictionary<string, PackDefinition> BuildPacks(Catalogue catalogue)
    {
        var packs = new Dictionary<string, PackDefinition>(StringComparer.Ordinal);

        foreach (var set in catalogue.Sets)
        {
            var id = set.Id.Value;
            var builder = new PackDefinitionBuilder(catalogue, $"{set.Name} Booster");

            // Drawing without replacement is what a physical booster does: commons come off a
            // print sheet, so one pack cannot deal the same common twice. It is an opt-in POOL
            // property, and it reshapes the pool before the single selection roll rather than
            // rejecting and redrawing.
            var commons = builder.PoolBuilder($"{id}:common")
                .AddAll(CardFilter.Any.FromSet(id).Rarity("common"))
                .WithoutReplacement()
                .Build();

            var uncommons = builder.Pool($"{id}:uncommon", CardFilter.Any.FromSet(id).Rarity("uncommon"));
            var rares = builder.Pool($"{id}:rare", CardFilter.Any.FromSet(id).Rarity("rare"));
            var secrets = builder.Pool($"{id}:secret", CardFilter.Any.FromSet(id).Rarity("secret"));

            // Authored as odds rather than weights: the foil is 1 in 5 of this pool and the
            // regular printings share what is left, which is how a printed odds sheet reads.
            // Conversion to integer weights is exact, so the pool reads back as these odds.
            var mythics = builder.PoolBuilder($"{id}:mythic")
                .Add(FoilMythic[id], Odds.OneIn(5))
                .Rest(CardFilter.Any.FromSet(id).Rarity("mythic"))
                .Build();

            // Upgrades chain, and each tier's odds are relative to the tier below: "1 in 4" here
            // means one in four mythics, not one in four packs — which is how a published odds
            // sheet reads. Each tier carries its own guarantee and its own counter.
            var secretTier = new SlotUpgrade(
                1,
                4,
                secrets,
                new PityRule($"{id}:secret", threshold: 10),
                null);

            var mythicTier = new SlotUpgrade(
                1,
                8,
                mythics,
                new PityRule($"{id}:mythic", threshold: 16),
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
