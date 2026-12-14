namespace Fortuitous.Packs
{
    /// <summary>
    /// Exact integer helpers for odds conversion.
    /// </summary>
    /// <remarks>
    /// Everything here is integer-only and overflow-checked by returning <c>false</c> rather
    /// than wrapping. Odds authoring feeds pool weights, and pool weights are walked by the
    /// selection path, so a floating-point shortcut here would break the determinism contract
    /// (ARCHITECTURE.md §5.3).
    /// </remarks>
    internal static class IntegerMath
    {
        internal static ulong Gcd(ulong a, ulong b)
        {
            while (b != 0)
            {
                var remainder = a % b;
                a = b;
                b = remainder;
            }

            return a;
        }

        /// <summary>Lowest common multiple, or <c>false</c> when it would overflow.</summary>
        internal static bool TryLcm(ulong a, ulong b, out ulong lcm)
        {
            if (a == 0 || b == 0)
            {
                lcm = 0;
                return false;
            }

            var quotient = a / Gcd(a, b);

            if (quotient > ulong.MaxValue / b)
            {
                lcm = 0;
                return false;
            }

            lcm = quotient * b;
            return true;
        }

        /// <summary>Multiplication guarded against overflow.</summary>
        internal static bool TryMultiply(ulong a, ulong b, out ulong product)
        {
            if (a != 0 && b > ulong.MaxValue / a)
            {
                product = 0;
                return false;
            }

            product = a * b;
            return true;
        }
    }
}
