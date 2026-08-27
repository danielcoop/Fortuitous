using System;

namespace Fortuitous
{
    /// <summary>
    /// Thrown when content violates a load-time invariant (ARCHITECTURE.md §7.1).
    /// </summary>
    public sealed class CatalogueValidationException : Exception
    {
        public CatalogueValidationException(string message)
            : base(message)
        {
        }

        public CatalogueValidationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
