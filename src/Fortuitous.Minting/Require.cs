using System;

namespace Fortuitous.Minting
{
    internal static class Require
    {
        internal static void Id(string? text, string what, string parameter)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException(what + " is blank.", parameter);
            }
        }
    }
}
