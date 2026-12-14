using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Shared validation for the string-backed identity types.
    /// </summary>
    /// <remarks>
    /// Deliberately minimal. Core rejects only genuinely malformed text (ARCHITECTURE.md §7.1);
    /// it mandates no charset, casing, or format policy (§3.1).
    /// </remarks>
    internal static class IdText
    {
        internal static string Validate(string value, string paramName, string description)
        {
            if (value is null)
            {
                throw new ArgumentNullException(paramName);
            }

            if (value.Length == 0)
            {
                throw new ArgumentException($"{description} must not be empty.", paramName);
            }

            if (value.Trim().Length != value.Length)
            {
                throw new ArgumentException(
                    $"{description} must not have leading or trailing whitespace: '{value}'.",
                    paramName);
            }

            return value;
        }
    }
}
