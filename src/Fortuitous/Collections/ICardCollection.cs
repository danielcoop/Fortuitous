using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Collections
{
    /// <summary>
    /// The read surface Fortuitous needs over what a player owns (ARCHITECTURE.md §6).
    /// </summary>
    /// <remarks>
    /// Core ships no storage and owns no ownership state. This is the whole of what the engine
    /// asks of a consumer's collection, implemented over whatever the consumer already has.
    /// <para>
    /// <b>The interface is bulk-shaped on purpose.</b> If duplicate protection asked "do I own
    /// this?" once per candidate per slot, that would be an N+1 against the consumer's database
    /// executed inside the selection loop. Instead the engine asks for a whole pool's ids at
    /// once, once per pool per opening, before any selection happens.
    /// </para>
    /// <para>
    /// Implementations must be pure reads: opening is a pure function of
    /// <c>(pack, context, rng)</c>, and a collection that changed under the engine would break
    /// replayability.
    /// </para>
    /// </remarks>
    public interface ICardCollection
    {
        /// <summary>
        /// Returns the owned counts for <paramref name="ids"/>. Ids the player does not own may
        /// be omitted from the result.
        /// </summary>
        OwnedCards GetOwned(IReadOnlyList<CardId> ids);
    }
}
