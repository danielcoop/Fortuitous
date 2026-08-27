using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// The outcome of opening one pack (ARCHITECTURE.md §4.3).
    /// </summary>
    /// <remarks>
    /// Cards are returned in <b>slot order</b>. Core takes no position on the order they should
    /// be revealed in — building suspense is presentation, and presentation is the consumer's.
    /// </remarks>
    public sealed class OpeningResult
    {
        private readonly OpenedCard[] _cards;

        public OpeningResult(PackDefinition pack, IReadOnlyList<OpenedCard> cards)
        {
            Pack = pack ?? throw new ArgumentNullException(nameof(pack));

            if (cards is null)
            {
                throw new ArgumentNullException(nameof(cards));
            }

            _cards = new OpenedCard[cards.Count];
            for (var i = 0; i < cards.Count; i++)
            {
                _cards[i] = cards[i];
            }
        }

        public PackDefinition Pack { get; }

        /// <summary>The cards drawn, in slot order.</summary>
        public IReadOnlyList<OpenedCard> Cards => _cards;

        public override string ToString() => $"{Pack.Name}: {_cards.Length} cards";
    }
}
