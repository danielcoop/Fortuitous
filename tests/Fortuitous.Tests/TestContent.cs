namespace Fortuitous.Tests;

/// <summary>
/// A small catalogue and pack shared across tests, standing in for the "define a set" half of
/// the M1 walking skeleton.
/// </summary>
internal static class TestContent
{
    internal const string SetId = "base";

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
    /// Three commons, one uncommon, and a rare slot that upgrades to mythic 1 in 8.
    /// </summary>
    internal static PackDefinition Booster(Catalogue catalogue)
    {
        var builder = new PackDefinitionBuilder(catalogue, "Booster");
        var commons = builder.PoolByRarity("common");
        var uncommons = builder.PoolByRarity("uncommon");
        var rares = builder.PoolByRarity("rare");
        var mythics = builder.PoolByRarity("mythic");

        return builder
            .AddSlots(3, "common", commons)
            .AddSlot("uncommon", uncommons)
            .AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics))
            .Build();
    }
}
