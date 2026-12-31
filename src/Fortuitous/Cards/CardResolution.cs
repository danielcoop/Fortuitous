
namespace Fortuitous.Cards
{
    /// <summary>
    /// The result of <see cref="Catalogue.Resolve"/>, which says whether a retired id was
    /// redirected (ARCHITECTURE.md §3.4).
    /// </summary>
    /// <remarks>
    /// Ordinary lookups follow aliases silently, so stored collections survive a rename. Use this
    /// when you want to move stored data to the new ids.
    /// </remarks>
    public readonly struct CardResolution
    {
        private CardResolution(CardDefinition? card, bool wasRedirected)
        {
            Card = card;
            WasRedirected = wasRedirected;
        }

        /// <summary>The resolved printing, or null when the id is unknown.</summary>
        public CardDefinition? Card { get; }

        /// <summary>True when the requested id was a retired alias rather than the canonical id.</summary>
        public bool WasRedirected { get; }

        /// <summary>True when the id resolved to a printing, directly or through an alias.</summary>
        public bool Found => Card is not null;

        /// <summary>The current canonical id. Only meaningful when <see cref="Found"/>.</summary>
        public CardId CanonicalId => Card?.Id ?? default;

        internal static CardResolution Direct(CardDefinition card) => new CardResolution(card, wasRedirected: false);

        internal static CardResolution Redirected(CardDefinition card) => new CardResolution(card, wasRedirected: true);

        internal static CardResolution NotFound() => new CardResolution(null, wasRedirected: false);
    }
}
