using System;

namespace Fortuitous.Economy
{
    internal static class IdText
    {
        // The same rule as core's ids, whose own check is internal to it.
        internal static string Validate(string value, string parameter, string what)
        {
            if (value is null)
            {
                throw new ArgumentNullException(parameter);
            }

            if (value.Trim().Length == 0 || value.Trim().Length != value.Length)
            {
                throw new ArgumentException($"{what} '{value}' is blank or has spaces around it.", parameter);
            }

            return value;
        }
    }
}
