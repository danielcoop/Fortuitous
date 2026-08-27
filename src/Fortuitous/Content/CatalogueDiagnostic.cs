using System;

namespace Fortuitous
{
    /// <summary>
    /// A non-fatal load-time suspicion. Errors throw; suspicions surface here (ARCHITECTURE.md §7.1).
    /// </summary>
    public sealed class CatalogueDiagnostic
    {
        public CatalogueDiagnostic(string code, string message)
        {
            Code = code ?? throw new ArgumentNullException(nameof(code));
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        /// <summary>A stable identifier for the kind of suspicion, e.g. <c>CaseOnlyIdCollision</c>.</summary>
        public string Code { get; }

        public string Message { get; }

        public override string ToString() => $"{Code}: {Message}";
    }
}
