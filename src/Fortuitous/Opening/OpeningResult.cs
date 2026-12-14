using System;
using System.Collections.Generic;
using Fortuitous.Packs;

namespace Fortuitous.Opening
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

        /// <remarks>
        /// <b>Internal</b>, for the same reason <see cref="OpenedCard"/>'s is — see there.
        /// </remarks>
        internal OpeningResult(
            PackDefinition pack,
            IReadOnlyList<OpenedCard> cards,
            PityCounters? updatedPityCounters = null,
            OpeningReplayRecord? replayRecord = null)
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

            UpdatedPityCounters = updatedPityCounters ?? PityCounters.None;
            ReplayRecord = replayRecord;
        }

        /// <summary>The pack that was opened.</summary>
        public PackDefinition Pack { get; }

        /// <summary>The cards drawn, in slot order.</summary>
        public IReadOnlyList<OpenedCard> Cards => _cards;

        /// <summary>
        /// The pity counters as they stand after this opening — incremented where an upgrade
        /// missed, reset where one fired.
        /// </summary>
        /// <remarks>
        /// The engine holds no state between openings, so this is how a pity rule advances:
        /// persist these and pass them in on the next <see cref="OpeningContext"/>. Ignoring
        /// them leaves the counter frozen and the guarantee never arrives.
        /// </remarks>
        public PityCounters UpdatedPityCounters { get; }

        /// <summary>
        /// What this opening read, so it can be produced again (ARCHITECTURE.md §5.4).
        /// </summary>
        /// <remarks>
        /// Null only for a result constructed by hand rather than by
        /// <see cref="PackOpener.Open"/> — the engine always supplies one.
        /// </remarks>
        public OpeningReplayRecord? ReplayRecord { get; }

        /// <summary>Summarises the opening for diagnostics.</summary>
        /// <returns>Text such as <c>Booster: 11 cards</c>.</returns>
        public override string ToString() => $"{Pack.Name}: {_cards.Length} cards";
    }
}
