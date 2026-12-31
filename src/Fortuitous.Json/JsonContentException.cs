using System;
using Fortuitous.Cards;

namespace Fortuitous.Json
{
    /// <summary>
    /// A content document is not a valid Fortuitous document (ARCHITECTURE.md §7.1).
    /// </summary>
    /// <remarks>
    /// This means that the <i>document</i> is wrong: an unknown schema version, a missing required
    /// field, or a pool that names a card the document does not define. A
    /// <see cref="CatalogueValidationException"/> means that the document was read, but its
    /// <i>content</i> breaks a rule, such as a duplicate id.
    /// <para>
    /// Every message says where in the document the problem is.
    /// </para>
    /// </remarks>
    public sealed class JsonContentException : Exception
    {
        /// <summary>Creates the exception with a message naming the failing path.</summary>
        /// <param name="message">What is wrong with the document, and where.</param>
        public JsonContentException(string message)
            : base(message)
        {
        }

        /// <summary>Creates the exception wrapping an underlying parse failure.</summary>
        /// <param name="message">What is wrong with the document, and where.</param>
        /// <param name="innerException">The underlying failure, typically a <c>JsonException</c>.</param>
        public JsonContentException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
