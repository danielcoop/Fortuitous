using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Tests;

/// <summary>
/// A small catalogue and pack shared across tests, standing in for the "define a set" half of
/// the M1 walking skeleton.
/// </summary>
internal static class TestContent
{
    internal const string SetId = "base";

    internal const string OtherSetId = "sequel";

    internal static Catalogue Catalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare", "mythic")
            .AddSet(SetId, "Base Set", set => set
                .AddCard("bulbasaur", "Bulbasaur", "common")
                .AddCard("charmander", "Charmander", "common")
                .AddCard("squirtle", "Squirtle", "common")
                .AddCard("pikachu", "Pikachu", "uncommon")
                .AddCard("machop", "Machop", "uncommon")
                .AddCard("charizard", "Charizard", "rare")
                .AddCard("blastoise", "Blastoise", "rare")
                .AddCard("mewtwo", "Mewtwo", "mythic"))
            .Build();
    }

    /// <summary>
    /// Two sets sharing a rarity ladder, plus an off-ladder promo tier. Set scoping and
    /// comparison filters are both invisible against single-set content.
    /// </summary>
    internal static Catalogue TwoSetCatalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare", "mythic")
            .AddSet(SetId, "Base Set", set => set
                .AddCard("bulbasaur", "Bulbasaur", "common")
                .AddCard("charmander", "Charmander", "common")
                .AddCard("pikachu", "Pikachu", "uncommon")
                .AddCard("charizard", "Charizard", "rare")
                .AddCard("blastoise", "Blastoise", "rare")
                .AddCard("mewtwo", "Mewtwo", "mythic")
                .AddCard("base-promo", "Base Promo", "promo"))
            .AddSet(OtherSetId, "Sequel Set", set => set
                .AddCard("chikorita", "Chikorita", "common")
                .AddCard("totodile", "Totodile", "common")
                .AddCard("furret", "Furret", "uncommon")
                .AddCard("feraligatr", "Feraligatr", "rare")
                .AddCard("lugia", "Lugia", "mythic")
                .AddCard("sequel-promo", "Sequel Promo", "promo"))
            .Build();
    }

    /// <summary>
    /// A set with foils and seasonal tags — the two axes a real product needs (REAL-PRODUCT-VALIDATION).
    /// </summary>
    /// <remarks>
    /// Deliberately shaped like the real product that exposed the gap: every foil is a separate
    /// printing that <b>inherits its base card's rarity</b>, so a filter naming only
    /// <c>"common"</c> reaches twice as many printings as intended. The seasonal lands sit on an
    /// off-ladder tier and are told apart only by tag.
    /// </remarks>
    internal static Catalogue VariantCatalogue()
    {
        return new CatalogueBuilder()
            .WithRarityLadder("common", "uncommon", "rare")
            .AddSet(SetId, "Base Set", set => set
                .AddCard("bulbasaur", "Bulbasaur", "common")
                .AddCard("bulbasaur-foil", "Bulbasaur", "common", variant: "foil")
                .AddCard("charmander", "Charmander", "common")
                .AddCard("charmander-foil", "Charmander", "common", variant: "foil")
                .AddCard("pikachu", "Pikachu", "uncommon")
                .AddCard("pikachu-foil", "Pikachu", "uncommon", variant: "foil")
                .AddCard("charizard", "Charizard", "rare")
                .AddCard("charizard-etched", "Charizard", "rare", variant: "etched-foil")
                .AddCard("plains-spring", "Plains", "land", tags: new[] { "land", "spring" })
                .AddCard("plains-winter", "Plains", "land", tags: new[] { "land", "winter" })
                .AddCard("forest-spring", "Forest", "land", tags: new[] { "land", "spring" }))
            .Build();
    }

    /// <summary>
    /// Three commons, one uncommon, and a rare slot that upgrades to mythic 1 in 8.
    /// </summary>
    internal static PackDefinition Booster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");
        var commons = builder.Pool("common", CardFilter.Any.FromSet(SetId).Rarity("common"));
        var uncommons = builder.Pool("uncommon", CardFilter.Any.FromSet(SetId).Rarity("uncommon"));
        var rares = builder.Pool("rare", CardFilter.Any.FromSet(SetId).Rarity("rare"));
        var mythics = builder.Pool("mythic", CardFilter.Any.FromSet(SetId).Rarity("mythic"));

        return builder
            .AddSlots(3, "common", commons)
            .AddSlot("uncommon", uncommons)
            .AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics))
            .Build();
    }
}
