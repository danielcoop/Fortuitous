using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Thrown when content breaks one of the rules checked at load time (ARCHITECTURE.md §7.1).
    /// </summary>
    public sealed class CatalogueValidationException : Exception
    {
        /// <summary>Creates the exception with a message naming the broken rule.</summary>
        /// <param name="message">What was wrong with the content.</param>
        public CatalogueValidationException(string message)
            : base(message)
        {
        }

        /// <summary>Creates the exception wrapping an underlying failure.</summary>
        /// <param name="message">What was wrong with the content.</param>
        /// <param name="innerException">The underlying failure.</param>
        public CatalogueValidationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
