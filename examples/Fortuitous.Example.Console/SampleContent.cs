namespace Fortuitous.Example.ConsoleApp;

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
                    variant: "foil", abstractCard: "nerath"))
            .Build();
    }

    /// <summary>
    /// One booster per set: three commons, one uncommon, and a rare slot that upgrades to
    /// mythic 1 in 8.
    /// </summary>
    internal static IReadOnlyDictionary<string, PackDefinition> BuildPacks(Catalogue catalogue)
    {
        var packs = new Dictionary<string, PackDefinition>(StringComparer.Ordinal);

        foreach (var set in catalogue.Sets)
        {
            var commons = PoolFor(catalogue, set.Id, "common");
            var uncommons = PoolFor(catalogue, set.Id, "uncommon");
            var rares = PoolFor(catalogue, set.Id, "rare");

            // Weighted rather than uniform: the foil printing is four times rarer than the
            // regular one. Weights are integers, never probabilities.
            var mythics = WeightedPool(
                catalogue,
                set.Id,
                $"{set.Id}:mythic",
                (card => card.Variant is null, 4u),
                (card => card.Variant is not null, 1u));

            var builder = new PackDefinitionBuilder(catalogue, $"{set.Name} Booster");

            packs.Add(
                set.Id.Value,
                builder
                    .AddSlots(3, "common", commons)
                    .AddSlot("uncommon", uncommons)
                    .AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics))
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
            [new CardId("nerath")] = "Every tide is a slow answer to an old question.",
            [new CardId("nerath-foil")] = "Every tide is a slow answer to an old question.",
            [new CardId("pyre-warden")] = "She guards the coals, not the flame.",
            [new CardId("obsidian-colossus")] = "Cooled, but never settled.",
            [new CardId("abyssal-sentinel")] = "It has counted every ship.",
            [new CardId("coral-titan")] = "Older than the reef it wears.",
        };

    /// <summary>
    /// Builds an equal-weight pool of one set's cards at a given rarity.
    /// </summary>
    /// <remarks>
    /// Built here rather than with <c>PackDefinitionBuilder.PoolByRarity</c>, which matches on
    /// rarity across the whole catalogue and would mix Tidebreak cards into an Emberfall pack.
    /// </remarks>
    private static CardPool PoolFor(Catalogue catalogue, SetId set, string rarity)
    {
        var label = new Rarity(rarity);
        var entries = new List<PoolEntry>();

        // Walk the catalogue's authoring-ordered list. Pool order is stable, which the
        // determinism contract depends on.
        foreach (var card in catalogue.Cards)
        {
            if (card.Set == set && card.Rarity == label)
            {
                entries.Add(new PoolEntry(card, 1));
            }
        }

        return new CardPool($"{set}:{rarity}", entries);
    }

    private static CardPool WeightedPool(
        Catalogue catalogue,
        SetId set,
        string name,
        params (Func<CardDefinition, bool> Match, uint Weight)[] rules)
    {
        var label = new Rarity("mythic");
        var entries = new List<PoolEntry>();

        foreach (var card in catalogue.Cards)
        {
            if (card.Set != set || card.Rarity != label)
            {
                continue;
            }

            foreach (var rule in rules)
            {
                if (rule.Match(card))
                {
                    entries.Add(new PoolEntry(card, rule.Weight));
                    break;
                }
            }
        }

        return new CardPool(name, entries);
    }
}
