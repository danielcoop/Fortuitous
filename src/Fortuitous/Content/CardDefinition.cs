using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// A specific card printing in a specific set — not an abstract card (ARCHITECTURE.md §2.1).
    /// </summary>
    /// <remarks>
    /// Carries only core-owned, collectible-economy fields. Consumer data (art, stats, flavour
    /// text, game-specific fields) lives in consumer-owned side tables keyed by <see cref="CardId"/>
    /// (§2.6), and the type stays data-shaped so gameplay remains a genuinely optional layer (§1).
    /// </remarks>
    public sealed class CardDefinition
    {
        public CardDefinition(
            CardId id,
            string name,
            SetId set,
            Rarity rarity,
            VariantDescriptor? variant = null,
            AbstractCardId? abstractCard = null,
            IReadOnlyList<string>? tags = null,
            IReadOnlyList<CardId>? previousIds = null)
        {
            if (!id.HasValue)
            {
                throw new ArgumentException("Card id must be initialised.", nameof(id));
            }

            if (!set.HasValue)
            {
                throw new ArgumentException("Set id must be initialised.", nameof(set));
            }

            if (!rarity.HasValue)
            {
                throw new ArgumentException("Rarity must be initialised.", nameof(rarity));
            }

            Id = id;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Set = set;
            Rarity = rarity;
            Variant = variant;
            AbstractCard = abstractCard;
            Tags = tags ?? Array.Empty<string>();
            PreviousIds = previousIds ?? Array.Empty<CardId>();
        }

        public CardId Id { get; }

        public string Name { get; }

        public SetId Set { get; }

        /// <summary>The rarity label. Ordering comes from the catalogue's ladder, not from here.</summary>
        public Rarity Rarity { get; }

        /// <summary>The finish or treatment, if this printing is a variant.</summary>
        public VariantDescriptor? Variant { get; }

        /// <summary>Optional grouping key shared with other printings of the same abstract card.</summary>
        public AbstractCardId? AbstractCard { get; }

        /// <summary>Arbitrary tags for cycles, subsets, promos, and chase groupings.</summary>
        public IReadOnlyList<string> Tags { get; }

        /// <summary>
        /// Ids this printing was formerly known by, flat and without chains (ARCHITECTURE.md §3.4).
        /// </summary>
        public IReadOnlyList<CardId> PreviousIds { get; }

        public override string ToString() => $"{Name} ({Id})";
    }
}
