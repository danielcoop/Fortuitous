using System;

namespace Fortuitous
{
    /// <summary>
    /// The upgrade/replacement mechanic: with some chance, a slot draws from a different pool
    /// instead — "the rare slot becomes a mythic 1 in 8" (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// The chance is an exact integer ratio, not a probability, keeping the selection path free
    /// of floating point (§5.3).
    /// </remarks>
    public sealed class SlotUpgrade
    {
        /// <param name="numerator">How many times in <paramref name="denominator"/> the upgrade fires.</param>
        /// <param name="denominator">The draw space, e.g. 8 for "1 in 8".</param>
        /// <param name="pool">The pool drawn from when the upgrade fires.</param>
        public SlotUpgrade(uint numerator, uint denominator, CardPool pool)
        {
            if (denominator == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(denominator), "Denominator must be greater than zero.");
            }

            if (numerator == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerator),
                    "Numerator must be greater than zero. Omit the upgrade instead of authoring one that never fires.");
            }

            if (numerator > denominator)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerator),
                    $"Numerator ({numerator}) must not exceed denominator ({denominator}).");
            }

            Numerator = numerator;
            Denominator = denominator;
            Pool = pool ?? throw new ArgumentNullException(nameof(pool));
        }

        public uint Numerator { get; }

        public uint Denominator { get; }

        public CardPool Pool { get; }

        public override string ToString() => $"{Numerator} in {Denominator} -> {Pool.Name}";
    }
}
