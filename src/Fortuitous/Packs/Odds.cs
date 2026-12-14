using System;

namespace Fortuitous.Packs
{
    /// <summary>
    /// A designer-facing share of a pool, written as <c>1 in N</c> (ARCHITECTURE.md §4.4).
    /// </summary>
    /// <remarks>
    /// The model stores <b>integer weights</b>; odds are authoring sugar over them. Conversion
    /// is exact — <see cref="CardPoolBuilder"/> puts every authored share over a common
    /// denominator, so a card written as <c>1 in 8</c> really is drawn one time in eight — and
    /// it round-trips: <see cref="CardPool.TryGetOdds(int, out Odds)"/> recovers the authored
    /// form from the stored weights for display.
    /// <para>
    /// Held as an exact reduced ratio rather than a probability. A <c>double</c> here would put
    /// floating point one step away from the selection path, which §5.3 forbids.
    /// </para>
    /// </remarks>
    public readonly struct Odds : IEquatable<Odds>
    {
        private readonly uint _numerator;
        private readonly uint _denominator;

        private Odds(uint numerator, uint denominator)
        {
            _numerator = numerator;
            _denominator = denominator;
        }

        /// <summary>One draw in <paramref name="n"/>, the form odds sheets are written in.</summary>
        public static Odds OneIn(uint n) => Ratio(1, n);

        /// <summary>
        /// An exact ratio, for shares that are not unit fractions — <c>3 in 8</c>.
        /// </summary>
        public static Odds Ratio(uint numerator, uint denominator)
        {
            if (numerator == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerator),
                    "Odds numerator must be greater than zero. Omit the card instead of giving it a zero share.");
            }

            if (denominator == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(denominator), "Odds denominator must be greater than zero.");
            }

            if (numerator > denominator)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerator),
                    $"Odds of {numerator} in {denominator} exceed certainty.");
            }

            var divisor = (uint)IntegerMath.Gcd(numerator, denominator);
            return new Odds(numerator / divisor, denominator / divisor);
        }

        /// <summary>False for a default-constructed value.</summary>
        public bool HasValue => _denominator != 0;

        /// <summary>How many of the draw space this share takes. Reduced against the denominator.</summary>
        public uint Numerator => _numerator;

        /// <summary>The draw space. Reduced, so <c>2 in 16</c> reads back as <c>1 in 8</c>.</summary>
        public uint Denominator => _denominator;

        /// <summary>
        /// Recovers the <c>1 in N</c> form, which exists only when the ratio is a unit fraction.
        /// </summary>
        /// <param name="n">Receives the denominator when the ratio is a unit fraction.</param>
        /// <returns>True when the odds can be expressed as <c>1 in n</c>.</returns>
        public bool TryGetOneIn(out uint n)
        {
            n = _denominator;
            return HasValue && _numerator == 1;
        }

        /// <summary>Equality on the reduced ratio, so <c>2 in 16</c> equals <c>1 in 8</c>.</summary>
        /// <param name="other">The odds to compare against.</param>
        /// <returns>True when both reduce to the same ratio.</returns>
        public bool Equals(Odds other) => _numerator == other._numerator && _denominator == other._denominator;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Odds other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(((int)_numerator * 397) ^ (int)_denominator);

        /// <summary>Renders the odds the way an odds sheet reads them.</summary>
        /// <returns>Text such as <c>1 in 8</c>, or <c>(no odds)</c> for a default value.</returns>
        public override string ToString() => HasValue ? $"{_numerator} in {_denominator}" : "(no odds)";

        /// <summary>Equality on the reduced ratio.</summary>
        /// <param name="left">The left odds.</param>
        /// <param name="right">The right odds.</param>
        /// <returns>True when both reduce to the same ratio.</returns>
        public static bool operator ==(Odds left, Odds right) => left.Equals(right);

        /// <summary>Inequality on the reduced ratio.</summary>
        /// <param name="left">The left odds.</param>
        /// <param name="right">The right odds.</param>
        /// <returns>True when the two reduce to different ratios.</returns>
        public static bool operator !=(Odds left, Odds right) => !left.Equals(right);

        internal Rational AsRational() => new Rational(_numerator, _denominator);

        /// <summary>Reduces a weight against a pool total, for round-tripping to display.</summary>
        internal static bool TryFromWeight(ulong weight, ulong total, out Odds odds)
        {
            if (weight == 0 || total == 0 || weight > total)
            {
                odds = default;
                return false;
            }

            var divisor = IntegerMath.Gcd(weight, total);
            var numerator = weight / divisor;
            var denominator = total / divisor;

            if (denominator > uint.MaxValue)
            {
                odds = default;
                return false;
            }

            odds = new Odds((uint)numerator, (uint)denominator);
            return true;
        }
    }
}
