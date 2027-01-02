using Fortuitous.Cards;

namespace Fortuitous.Json
{
    /// <summary>One change found by <see cref="ContentManifest.Compare"/>.</summary>
    public sealed class ManifestProblem
    {
        internal ManifestProblem(
            ManifestProblemKind kind,
            bool isError,
            CardId id,
            IReadOnlyList<CardId> likelyMatches,
            string message)
        {
            Kind = kind;
            IsError = isError;
            Id = id;
            LikelyMatches = likelyMatches;
            Message = message;
        }

        /// <summary>What kind of change it is.</summary>
        public ManifestProblemKind Kind { get; }

        /// <summary>
        /// True when saved collections would break. False when the change may be harmless, such as a
        /// corrected spelling, and a person should look.
        /// </summary>
        /// <remarks>
        /// Only a <see cref="ManifestProblemKind.ChangedCard"/> can be false. It is true when more than
        /// one of the card's set, name and variant changed, or when the old card is now under another
        /// id. It is false for an id you listed in a card's previous ids.
        /// </remarks>
        public bool IsError { get; }

        /// <summary>The released id that is affected.</summary>
        public CardId Id { get; }

        /// <summary>
        /// Cards in the new content that look like the one <see cref="Id"/> used to mean, because their
        /// set, name and variant match. Often empty, and sometimes more than one.
        /// </summary>
        public IReadOnlyList<CardId> LikelyMatches { get; }

        /// <summary>What changed, and what to do about it.</summary>
        public string Message { get; }

        /// <summary>Renders the problem as <c>Kind: message</c>.</summary>
        /// <returns>Text such as <c>LostId: ...</c>.</returns>
        public override string ToString() => $"{Kind}: {Message}";
    }
}
