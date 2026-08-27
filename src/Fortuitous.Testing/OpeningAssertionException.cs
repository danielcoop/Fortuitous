using System;

namespace Fortuitous.Testing
{
    /// <summary>
    /// Thrown when an assertion in <see cref="OpeningResultAssert"/> fails.
    /// </summary>
    public sealed class OpeningAssertionException : Exception
    {
        public OpeningAssertionException(string message)
            : base(message)
        {
        }
    }
}
