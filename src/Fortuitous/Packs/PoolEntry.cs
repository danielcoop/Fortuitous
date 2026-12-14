using System;
using Fortuitous.Cards;

namespace Fortuitous.Packs
{
    /// <summary>
    /// One printing in a pool, with its integer draw weight.
    /// </summary>
    /// <remarks>
    /// Read from <see cref="CardPool.Entries"/>. Construction is internal because the only place
    /// an entry can go is a pool, and pools are built by <see cref="CardPoolBuilder"/> against a
    /// validated <see cref="Catalogue"/>.
    /// </remarks>
    public readonly struct PoolEntry
    {
        internal PoolEntry(CardDefinition card, uint weight)
        {
            if (weight == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be greater than zero.");
            }

            Card = card ?? throw new ArgumentNullException(nameof(card));
            Weight = weight;
        }

        /// <summary>The printing this entry draws.</summary>
        public CardDefinition Card { get; }

        /// <summary>The entry's share of the pool's total weight. Always greater than zero.</summary>
        public uint Weight { get; }

        /// <summary>Renders the entry as <c>card-id xWeight</c>.</summary>
        /// <returns>Text such as <c>emberfall-001 x3</c>.</returns>
        public override string ToString() => $"{Card.Id} x{Weight}";
    }
}
