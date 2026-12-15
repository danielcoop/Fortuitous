using System.Collections.Generic;
using UnityEngine;

namespace PackOpening
{
    /// <summary>What a printing's procedural painting is built from.</summary>
    public enum Motif
    {
        Moth, Toad, Mushroom, Fox, Stag, Spider, Tree, Bell, Owl, Lantern,
        Bat, Snail, Crow, Sprite, Wolf, Bear,
        Kite, Ram, Skiff, Gull, Windmill, Balloon, Airship, Roc, Whale,
        Jelly, Fish, Dragonfly, Lighthouse, Tortoise, Island, Comet,
    }

    /// <summary>How one printing looks: its painting, its type line, its flavour.</summary>
    public sealed class CardDesign
    {
        public CardDesign(Motif motif, Color sky, Color accent, string typeLine, string flavour, bool night = false)
        {
            Motif = motif;
            Sky = sky;
            Accent = accent;
            TypeLine = typeLine;
            Flavour = flavour;
            Night = night;
        }

        public Motif Motif { get; }

        /// <summary>The upper colour of the painting's sky.</summary>
        public Color Sky { get; }

        /// <summary>The subject's light: eyes, lanterns, lightning.</summary>
        public Color Accent { get; }

        public string TypeLine { get; }

        public string Flavour { get; }

        /// <summary>Paints a moon and storm over the scene: the secret-art printings.</summary>
        public bool Night { get; }
    }

    /// <summary>
    /// The example's art and text, in a side table keyed by card id — the same text as example 11.
    /// </summary>
    /// <remarks>
    /// Core carries no consumer data: no art, stats or flavour on <c>CardDefinition</c>, by design.
    /// What a card looks like lives here, in the game, and the library never sees it. Keyed by
    /// design: a foil printing looks up its abstract card, while the secret-art printing has a
    /// scene of its own.
    /// </remarks>
    public static class CardDesigns
    {
        private static readonly Color Dusk = new Color(0.10f, 0.22f, 0.20f);
        private static readonly Color Moss = new Color(0.16f, 0.30f, 0.16f);
        private static readonly Color Violet = new Color(0.20f, 0.12f, 0.32f);
        private static readonly Color Day = new Color(0.36f, 0.62f, 0.92f);
        private static readonly Color Dawn = new Color(0.95f, 0.62f, 0.45f);
        private static readonly Color Storm = new Color(0.18f, 0.20f, 0.34f);
        private static readonly Color Glow = new Color(1.00f, 0.85f, 0.40f);
        private static readonly Color Ghost = new Color(0.55f, 1.00f, 0.85f);
        private static readonly Color Ember = new Color(1.00f, 0.50f, 0.20f);
        private static readonly Color Spark = new Color(0.65f, 0.85f, 1.00f);

        private static readonly Dictionary<string, CardDesign> Designs = new Dictionary<string, CardDesign>
        {
            // Gloomwood
            ["lantern-moth"] = new CardDesign(Motif.Moth, Dusk, Glow, "Creature — Moth",
                "Lost travellers follow it home. It is not their home."),
            ["mossback-toad"] = new CardDesign(Motif.Toad, Moss, Ghost, "Creature — Toad",
                "Three centuries asleep, and the forest grew a garden on its back."),
            ["cap-sprout"] = new CardDesign(Motif.Mushroom, Dusk, Ember, "Creature — Fungus",
                "It walks a little further from the ring each night."),
            ["wisp-fox"] = new CardDesign(Motif.Fox, Violet, Ghost, "Creature — Fox Spirit",
                "Its tail is the last light you see before the path forks."),
            ["hollow-stag"] = new CardDesign(Motif.Stag, Moss, Glow, "Creature — Elk Spirit",
                "Where its heart should be, a lantern burns for the herd it lost."),
            ["thornweaver"] = new CardDesign(Motif.Spider, Violet, Ghost, "Creature — Spider",
                "Every web is a map. Every map leads to the middle."),
            ["rootmother"] = new CardDesign(Motif.Tree, Moss, Glow, "Creature — Treefolk",
                "She remembers every seed she ever dropped, and where it fell."),
            ["fungal-bellringer"] = new CardDesign(Motif.Bell, Dusk, Ember, "Artifact Creature — Fungus",
                "When the bells ring at midnight, the mushrooms walk."),
            ["morrowgaze"] = new CardDesign(Motif.Owl, Violet, Glow, "Legendary Creature — Owl",
                "She sees tomorrow, and keeps it to herself."),
            ["hush-bat"] = new CardDesign(Motif.Bat, Violet, Ghost, "Creature — Bat",
                "It hears your heartbeat from three trees away, and counts it."),
            ["shellback-sage"] = new CardDesign(Motif.Snail, Moss, Glow, "Creature — Snail Elder",
                "Ask it the way. Come back next season for the answer."),
            ["mire-crow"] = new CardDesign(Motif.Crow, Dusk, Ember, "Creature — Bird",
                "It collects lost things, and it is very good at losing them for you."),
            ["lamplight-sprite"] = new CardDesign(Motif.Sprite, Violet, Glow, "Creature — Faerie",
                "Paid in candle stubs. Never late, never early, never quite on time."),
            ["duskfang-alpha"] = new CardDesign(Motif.Wolf, Violet, Ghost, "Creature — Wolf",
                "The pack does not howl at the moon. The moon howls back."),
            ["barrow-bear"] = new CardDesign(Motif.Bear, Moss, Ember, "Creature — Bear Spirit",
                "It sleeps on a hill of kings, and none of them has complained."),
            ["selene"] = new CardDesign(Motif.Moth, new Color(0.06f, 0.05f, 0.2f), Ghost, "Legendary Creature — Moth",
                "Every lantern in the wood is lit in her honour, whether it knows it or not.", night: true),
            ["morrowgaze-moonbound"] = new CardDesign(Motif.Owl, new Color(0.05f, 0.05f, 0.18f), Ghost,
                "Legendary Creature — Owl Avatar", "Tonight, at last, she said what she saw.", night: true),
            ["gloomwood-lantern"] = new CardDesign(Motif.Lantern, Dusk, Glow, "Artifact",
                "Given, never found."),

            // Skyreach
            ["gale-kite"] = new CardDesign(Motif.Kite, Day, Ember, "Creature — Skyray",
                "Children fly kites to call them down. It never works."),
            ["cloud-ram"] = new CardDesign(Motif.Ram, Day, Glow, "Creature — Sheep",
                "Shear it in spring and you will have rain for a week."),
            ["sky-skiff"] = new CardDesign(Motif.Skiff, Dawn, Ember, "Artifact — Vehicle",
                "Two oars, one sail, and a balloon full of optimism."),
            ["brass-gull"] = new CardDesign(Motif.Gull, Day, Glow, "Artifact Creature — Bird",
                "It steals chips just like the real ones. Nobody knows who built it to."),
            ["windmill-golem"] = new CardDesign(Motif.Windmill, Dawn, Glow, "Artifact Creature — Golem",
                "It goes where the wind tells it, and grinds what it finds."),
            ["aether-balloonist"] = new CardDesign(Motif.Balloon, Dawn, Ember, "Creature — Gnome Pilot",
                "Ballast is for people who intend to come down."),
            ["skyforge-dreadnought"] = new CardDesign(Motif.Airship, Storm, Ember, "Artifact — Vehicle",
                "The storm parts for it. The storm has learned."),
            ["tempest-roc"] = new CardDesign(Motif.Roc, Storm, Spark, "Creature — Bird",
                "Every thunderclap is a wingbeat."),
            ["zephyra"] = new CardDesign(Motif.Whale, Day, Spark, "Legendary Creature — Whale",
                "Whole villages live on her back and call it the world."),
            ["drift-jelly"] = new CardDesign(Motif.Jelly, Day, Spark, "Creature — Jellyfish",
                "It drifts on warm air, and stings only the clouds that deserve it."),
            ["glimmerfin"] = new CardDesign(Motif.Fish, Dawn, Glow, "Creature — Fish",
                "Swims upstream through sunsets. Spawns in the afterglow."),
            ["zephyr-darter"] = new CardDesign(Motif.Dragonfly, Day, Ember, "Creature — Insect",
                "It has never once landed. Nobody has asked it to."),
            ["beacon-keeper"] = new CardDesign(Motif.Lighthouse, Storm, Glow, "Creature — Keeper",
                "Every ship that ever crashed into the sky sends her a postcard."),
            ["cloudshell-tortoise"] = new CardDesign(Motif.Tortoise, Day, Glow, "Creature — Turtle",
                "Ten thousand years old, and still not sure what it is doing up here."),
            ["aloft-gardens"] = new CardDesign(Motif.Island, Dawn, Ghost, "Land — Floating Isle",
                "The waterfall has been falling for a century. It has not landed yet."),
            ["astra"] = new CardDesign(Motif.Comet, new Color(0.05f, 0.06f, 0.22f), Spark, "Legendary Creature — Star Rider",
                "She was late for the end of the world, so she started a new one.", night: true),
            ["zephyra-stormborn"] = new CardDesign(Motif.Whale, new Color(0.08f, 0.06f, 0.20f), Spark,
                "Legendary Creature — Whale Avatar", "When she sings, the sky answers in lightning.", night: true),
        };

        public static CardDesign For(string cardId) =>
            Designs.TryGetValue(cardId, out var design)
                ? design
                : new CardDesign(Motif.Lantern, Dusk, Glow, string.Empty, string.Empty);
    }
}
