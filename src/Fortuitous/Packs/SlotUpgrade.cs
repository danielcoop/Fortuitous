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
        /// <summary>Declares an upgrade that fires on an exact integer ratio.</summary>
        /// <param name="numerator">How many times in <paramref name="denominator"/> the upgrade fires.</param>
        /// <param name="denominator">The draw space, e.g. 8 for "1 in 8".</param>
        /// <param name="pool">The pool drawn from when the upgrade fires.</param>
        /// <param name="pity">Optional bad-luck protection guaranteeing the upgrade eventually.</param>
        public SlotUpgrade(uint numerator, uint denominator, CardPool pool, PityRule? pity = null)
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
            Pity = pity;
        }

        /// <summary>How many times in <see cref="Denominator"/> the upgrade fires.</summary>
        public uint Numerator { get; }

        /// <summary>The draw space the upgrade roll is taken against.</summary>
        public uint Denominator { get; }

        /// <summary>The pool drawn from when the upgrade fires, instead of the slot's own.</summary>
        public CardPool Pool { get; }

        /// <summary>
        /// The optional bad-luck protection: after enough consecutive misses the upgrade is
        /// forced. The counter it reads lives on <see cref="OpeningContext"/>, not here.
        /// </summary>
        public PityRule? Pity { get; }

        /// <summary>Renders the upgrade the way an odds sheet would read it.</summary>
        /// <returns>Text such as <c>1 in 8 -&gt; mythics</c>, with the pity rule appended when one is set.</returns>
        public override string ToString() =>
            Pity is null
                ? $"{Numerator} in {Denominator} -> {Pool.Name}"
                : $"{Numerator} in {Denominator} -> {Pool.Name} ({Pity})";
    }
}
