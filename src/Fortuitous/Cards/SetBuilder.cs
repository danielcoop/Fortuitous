using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Code-first authoring for the printings in one set.
    /// </summary>
    public sealed class SetBuilder
    {
        private readonly List<CardDefinition> _cards = new List<CardDefinition>();
        private readonly SetId _id;
        private readonly string _name;

        internal SetBuilder(SetId id, string name)
        {
            _id = id;
            _name = name ?? throw new ArgumentNullException(nameof(name));
        }

        /// <summary>
        /// Adds a printing to this set.
        /// </summary>
        /// <param name="id">Globally unique across the catalogue (§3.1).</param>
        /// <param name="name">The display name. Never used for identity.</param>
        /// <param name="rarity">
        /// The rarity <i>label</i> — ordering comes from the catalogue's ladder, and pull
        /// probability from pack slots (§2.5). A tier absent from the ladder is unranked and can
        /// only be reached by naming it, which is how a basic land or a promo stays out of a
        /// "rare or better" pool.
        /// </param>
        /// <param name="variant">The finish or treatment; variants are separate printings (§2.2).</param>
        /// <param name="abstractCard">Optional grouping key shared with other printings of the same card (§2.3).</param>
        /// <param name="tags">
        /// Arbitrary tags for cycles, subsets, seasons and chase groupings. Selected with
        /// <see cref="Fortuitous.Packs.CardFilter.Tagged"/>.
        /// </param>
        /// <param name="previousIds">Ids this printing was formerly known by, flat and without chains (§3.4).</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="id"/>, <paramref name="rarity"/>, <paramref name="variant"/>,
        /// <paramref name="abstractCard"/>, a tag, or a previous id is default-constructed.
        /// </exception>
        public SetBuilder AddCard(
            CardId id,
            string name,
            Rarity rarity,
            VariantDescriptor? variant = null,
            AbstractCardId? abstractCard = null,
            IReadOnlyList<Tag>? tags = null,
            IReadOnlyList<CardId>? previousIds = null)
        {
            _cards.Add(new CardDefinition(id, name, _id, rarity, variant, abstractCard, tags, previousIds));
            return this;
        }

        /// <summary>
        /// Adds a printing whose copies are told apart, such as one limited to 500.
        /// </summary>
        /// <param name="id">Globally unique across the catalogue (§3.1).</param>
        /// <param name="name">The display name. Never used for identity.</param>
        /// <param name="rarity">The rarity <i>label</i>.</param>
        /// <param name="printRun">
        /// How many copies exist, if there is a limit (§2.4). It belongs to this printing alone: a
        /// foil limited to 50 states its own run beside a base card limited to 500.
        /// </param>
        /// <param name="variant">The finish or treatment; variants are separate printings (§2.2).</param>
        /// <param name="abstractCard">Optional grouping key shared with other printings of the same card (§2.3).</param>
        /// <param name="tags">Arbitrary tags for cycles, subsets, seasons and chase groupings.</param>
        /// <param name="previousIds">Ids this printing was formerly known by, flat and without chains (§3.4).</param>
        /// <returns>This builder, for chaining.</returns>
        /// <exception cref="ArgumentException">
        /// <paramref name="printRun"/> or any other typed value is default-constructed.
        /// </exception>
        public SetBuilder AddCard(
            CardId id,
            string name,
            Rarity rarity,
            PrintRun printRun,
            VariantDescriptor? variant = null,
            AbstractCardId? abstractCard = null,
            IReadOnlyList<Tag>? tags = null,
            IReadOnlyList<CardId>? previousIds = null)
        {
            _cards.Add(new CardDefinition(id, name, _id, rarity, printRun, variant, abstractCard, tags, previousIds));
            return this;
        }

        internal SetDefinition Build() => new SetDefinition(_id, _name, _cards.ToArray());
    }
}
