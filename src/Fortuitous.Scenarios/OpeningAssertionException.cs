using System;

namespace Fortuitous.Scenarios
{
    /// <summary>
    /// Thrown when an assertion in <see cref="OpeningResultAssert"/> fails.
    /// </summary>
    public sealed class OpeningAssertionException : Exception
    {
        /// <summary>Creates the exception describing the assertion that failed.</summary>
        /// <param name="message">What was expected, and what the opening actually did.</param>
        public OpeningAssertionException(string message)
            : base(message)
        {
        }
    }
}
