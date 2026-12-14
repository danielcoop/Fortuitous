namespace Fortuitous.Packs
{
    /// <summary>
    /// An exact non-negative rational, always held in lowest terms.
    /// </summary>
    /// <remarks>
    /// Used only while converting authored <see cref="Odds"/> into integer pool weights. It
    /// never reaches the selection path: by the time a pool exists, every share has become an
    /// integer weight.
    /// </remarks>
    internal readonly struct Rational
    {
        internal Rational(ulong numerator, ulong denominator)
        {
            if (numerator == 0)
            {
                Numerator = 0;
                Denominator = 1;
                return;
            }

            var divisor = IntegerMath.Gcd(numerator, denominator);
            Numerator = numerator / divisor;
            Denominator = denominator / divisor;
        }

        internal static Rational Zero => new Rational(0, 1);

        internal static Rational One => new Rational(1, 1);

        internal ulong Numerator { get; }

        internal ulong Denominator { get; }

        internal bool IsZero => Numerator == 0;

        internal static bool TryAdd(Rational left, Rational right, out Rational sum)
        {
            if (!TryAlign(left, right, out var leftNumerator, out var rightNumerator, out var denominator)
                || leftNumerator > ulong.MaxValue - rightNumerator)
            {
                sum = Zero;
                return false;
            }

            sum = new Rational(leftNumerator + rightNumerator, denominator);
            return true;
        }

        /// <summary>Subtracts <paramref name="right"/>, failing when the result would be negative.</summary>
        internal static bool TrySubtract(Rational left, Rational right, out Rational difference)
        {
            if (!TryAlign(left, right, out var leftNumerator, out var rightNumerator, out var denominator)
                || leftNumerator < rightNumerator)
            {
                difference = Zero;
                return false;
            }

            difference = new Rational(leftNumerator - rightNumerator, denominator);
            return true;
        }

        /// <summary>Divides into <paramref name="parts"/> equal shares.</summary>
        internal bool TryDivide(ulong parts, out Rational share)
        {
            if (parts == 0 || !IntegerMath.TryMultiply(Denominator, parts, out var denominator))
            {
                share = Zero;
                return false;
            }

            share = new Rational(Numerator, denominator);
            return true;
        }

        internal int CompareToOne() => Numerator == Denominator ? 0 : Numerator < Denominator ? -1 : 1;

        public override string ToString() => $"{Numerator}/{Denominator}";

        private static bool TryAlign(
            Rational left,
            Rational right,
            out ulong leftNumerator,
            out ulong rightNumerator,
            out ulong denominator)
        {
            leftNumerator = 0;
            rightNumerator = 0;

            if (!IntegerMath.TryLcm(left.Denominator, right.Denominator, out denominator))
            {
                return false;
            }

            return IntegerMath.TryMultiply(left.Numerator, denominator / left.Denominator, out leftNumerator)
                && IntegerMath.TryMultiply(right.Numerator, denominator / right.Denominator, out rightNumerator);
        }
    }
}
