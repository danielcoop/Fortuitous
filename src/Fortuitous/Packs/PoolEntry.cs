using System;

namespace Fortuitous
{
    /// <summary>
    /// One printing in a pool, with its integer draw weight.
    /// </summary>
    public readonly struct PoolEntry
    {
        public PoolEntry(CardDefinition card, uint weight)
        {
            if (weight == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(weight), "Weight must be greater than zero.");
            }

            Card = card ?? throw new ArgumentNullException(nameof(card));
            Weight = weight;
        }

        public CardDefinition Card { get; }

        public uint Weight { get; }

        public override string ToString() => $"{Card.Id} x{Weight}";
    }
}
