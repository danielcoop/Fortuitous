using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// A non-fatal load-time suspicion. Errors throw; suspicions surface here (ARCHITECTURE.md §7.1).
    /// </summary>
    public sealed class CatalogueDiagnostic
    {
        /// <summary>Records one suspicion.</summary>
        /// <param name="code">A stable identifier for the kind of suspicion.</param>
        /// <param name="message">The human-readable detail.</param>
        /// <exception cref="ArgumentNullException">Either argument is null.</exception>
        public CatalogueDiagnostic(string code, string message)
        {
            Code = code ?? throw new ArgumentNullException(nameof(code));
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        /// <summary>A stable identifier for the kind of suspicion, e.g. <c>CaseOnlyIdCollision</c>.</summary>
        public string Code { get; }

        /// <summary>The detail, naming what was found and where.</summary>
        public string Message { get; }

        /// <summary>Renders the diagnostic as <c>Code: message</c>.</summary>
        /// <returns>Text such as <c>CaseOnlyIdCollision: ...</c>.</returns>
        public override string ToString() => $"{Code}: {Message}";
    }
}
