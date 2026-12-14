using System;
using Fortuitous.Cards;

namespace Fortuitous.Json
{
    /// <summary>
    /// A content document is not a valid Fortuitous document (ARCHITECTURE.md §7.1).
    /// </summary>
    /// <remarks>
    /// Distinct from <see cref="CatalogueValidationException"/> on purpose. This one means the
    /// <i>document</i> is wrong — an unknown schema version, a missing required field, a pool
    /// referring to a card that does not exist. That is a mistake in the file. A
    /// <c>CatalogueValidationException</c> means the document parsed and the <i>content</i>
    /// violates a domain invariant — a duplicate id, an alias collision — and it is raised by
    /// the same code that would raise it for content authored in C#.
    /// <para>
    /// Keeping them separate means a consumer can tell "your JSON is malformed" from "your
    /// content is contradictory" without matching on message text, and it keeps the domain rules
    /// in one place rather than reimplemented for each authoring format.
    /// </para>
    /// <para>
    /// Every message names the path it failed at, because a document with several hundred cards
    /// is unusable to debug otherwise.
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
