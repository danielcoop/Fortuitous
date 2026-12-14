using Fortuitous.Cards;

namespace Fortuitous.Examples.BlazorPackOpening.Game;

/// <summary>How one printing looks: which 3D model is its art, its type line, its flavour.</summary>
/// <param name="Art">The key of the procedural 3D scene in <c>wwwroot/js/art.js</c>.</param>
/// <param name="TypeLine">The line under the art. Pure presentation.</param>
/// <param name="Flavour">The italic text at the foot of the card.</param>
public sealed record CardDesign(string Art, string TypeLine, string Flavour);

/// <summary>
/// The example's art and text, in a side table keyed by <see cref="CardId"/>.
/// </summary>
/// <remarks>
/// Core carries no consumer data — no art, stats or flavour text on <see cref="CardDefinition"/>,
/// by design. Everything a card looks like lives here, in the consumer, and the library never
/// sees it. Variants are separate printings, so the foil gets its own entry; it points at the
/// same model as its base printing, while the secret-art printing has a scene of its own.
/// </remarks>
public static class CardDesigns
{
    private static readonly Dictionary<CardId, CardDesign> Designs = new()
    {
        // Gloomwood
        [new CardId("lantern-moth")] = new("lantern-moth", "Creature — Moth",
            "Lost travellers follow it home. It is not their home."),
        [new CardId("mossback-toad")] = new("mossback-toad", "Creature — Toad",
            "Three centuries asleep, and the forest grew a garden on its back."),
        [new CardId("cap-sprout")] = new("cap-sprout", "Creature — Fungus",
            "It walks a little further from the ring each night."),
        [new CardId("wisp-fox")] = new("wisp-fox", "Creature — Fox Spirit",
            "Its tail is the last light you see before the path forks."),
        [new CardId("hollow-stag")] = new("hollow-stag", "Creature — Elk Spirit",
            "Where its heart should be, a lantern burns for the herd it lost."),
        [new CardId("thornweaver")] = new("thornweaver", "Creature — Spider",
            "Every web is a map. Every map leads to the middle."),
        [new CardId("rootmother")] = new("rootmother", "Creature — Treefolk",
            "She remembers every seed she ever dropped, and where it fell."),
        [new CardId("fungal-bellringer")] = new("fungal-bellringer", "Artifact Creature — Fungus",
            "When the bells ring at midnight, the mushrooms walk."),
        [new CardId("morrowgaze")] = new("morrowgaze", "Legendary Creature — Owl",
            "She sees tomorrow, and keeps it to herself."),
        [new CardId("morrowgaze-foil")] = new("morrowgaze", "Legendary Creature — Owl",
            "She sees tomorrow, and keeps it to herself."),
        [new CardId("morrowgaze-moonbound")] = new("morrowgaze-moonbound", "Legendary Creature — Owl Avatar",
            "Tonight, at last, she said what she saw."),
        [new CardId("gloomwood-lantern")] = new("gloomwood-lantern", "Artifact",
            "Given, never found."),

        // Skyreach
        [new CardId("gale-kite")] = new("gale-kite", "Creature — Skyray",
            "Children fly kites to call them down. It never works."),
        [new CardId("cloud-ram")] = new("cloud-ram", "Creature — Sheep",
            "Shear it in spring and you will have rain for a week."),
        [new CardId("sky-skiff")] = new("sky-skiff", "Artifact — Vehicle",
            "Two oars, one sail, and a balloon full of optimism."),
        [new CardId("brass-gull")] = new("brass-gull", "Artifact Creature — Bird",
            "It steals chips just like the real ones. Nobody knows who built it to."),
        [new CardId("windmill-golem")] = new("windmill-golem", "Artifact Creature — Golem",
            "It goes where the wind tells it, and grinds what it finds."),
        [new CardId("aether-balloonist")] = new("aether-balloonist", "Creature — Gnome Pilot",
            "Ballast is for people who intend to come down."),
        [new CardId("skyforge-dreadnought")] = new("skyforge-dreadnought", "Artifact — Vehicle",
            "The storm parts for it. The storm has learned."),
        [new CardId("tempest-roc")] = new("tempest-roc", "Creature — Bird",
            "Every thunderclap is a wingbeat."),
        [new CardId("zephyra")] = new("zephyra", "Legendary Creature — Whale",
            "Whole villages live on her back and call it the world."),
        [new CardId("zephyra-foil")] = new("zephyra", "Legendary Creature — Whale",
            "Whole villages live on her back and call it the world."),
        [new CardId("zephyra-stormborn")] = new("zephyra-stormborn", "Legendary Creature — Whale Avatar",
            "When she sings, the sky answers in lightning."),
    };

    public static CardDesign For(CardDefinition card) =>
        Designs.TryGetValue(card.Id, out var design)
            ? design
            : new CardDesign("unknown", string.Empty, string.Empty);
}
