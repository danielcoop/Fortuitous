using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Something that looks wrong but does not stop the content loading. Errors throw instead
    /// (ARCHITECTURE.md §7.1).
    /// </summary>
    public sealed class CatalogueDiagnostic
    {
        /// <summary>Creates a diagnostic.</summary>
        /// <param name="code">A stable identifier for the kind of problem.</param>
        /// <param name="message">The human-readable detail.</param>
        /// <exception cref="ArgumentNullException">Either argument is null.</exception>
        public CatalogueDiagnostic(string code, string message)
        {
            Code = code ?? throw new ArgumentNullException(nameof(code));
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        /// <summary>
        /// A stable identifier for the kind of problem, e.g. <c>CaseOnlyIdCollision</c>.
        /// </summary>
        public string Code { get; }

        /// <summary>The detail, naming what was found and where.</summary>
        public string Message { get; }

        /// <summary>Renders the diagnostic as <c>Code: message</c>.</summary>
        /// <returns>Text such as <c>CaseOnlyIdCollision: ...</c>.</returns>
        public override string ToString() => $"{Code}: {Message}";
    }
}
