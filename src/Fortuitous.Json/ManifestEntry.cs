using Fortuitous.Cards;

namespace Fortuitous.Json
{
    /// <summary>One card in a <see cref="ContentManifest"/>, or one retired id.</summary>
    internal sealed class ManifestEntry
    {
        internal ManifestEntry(CardId id, CardLook look, IReadOnlyList<CardId> previousIds)
        {
            Id = id;
            Look = look;
            PreviousIds = previousIds;
        }

        internal CardId Id { get; }

        internal CardLook Look { get; }

        /// <summary>Always empty for a retired id.</summary>
        internal IReadOnlyList<CardId> PreviousIds { get; }
    }

    /// <summary>
    /// What a manifest compares to tell whether an id still means the same card: its set, name and
    /// variant (ARCHITECTURE.md §7.2).
    /// </summary>
    /// <remarks>Not unique. A set can hold several printings that share all three.</remarks>
    internal sealed class CardLook
    {
        internal CardLook(SetId set, string name, VariantDescriptor? variant)
        {
            Set = set;
            Name = name;
            Variant = variant;
        }

        internal SetId Set { get; }

        internal string Name { get; }

        internal VariantDescriptor? Variant { get; }

        internal static CardLook Of(CardDefinition card) => new CardLook(card.Set, card.Name, card.Variant);

        /// <summary>How many of the three are different. Zero means the same card.</summary>
        internal int DifferencesFrom(CardLook other) =>
            (Set == other.Set ? 0 : 1)
            + (string.Equals(Name, other.Name, StringComparison.Ordinal) ? 0 : 1)
            + (Variant == other.Variant ? 0 : 1);

        public override string ToString() => Variant is { } variant
            ? $"'{Name}' ({variant}) in set '{Set}'"
            : $"'{Name}' in set '{Set}'";
    }
}
