using System.Collections.Generic;
using Fortuitous.Cards;

namespace Fortuitous.Collections
{
    /// <summary>
    /// How Fortuitous asks what a player owns (ARCHITECTURE.md §6).
    /// </summary>
    /// <remarks>
    /// Core stores nothing about ownership. Implement this over whatever storage you already have.
    /// <para>
    /// <b>The engine asks for a whole pool at once.</b> Asking "do I own this?" for every candidate
    /// in every slot would query your database over and over in the middle of an opening. Instead
    /// the engine asks once per pool per opening, before it selects a card from that pool.
    /// </para>
    /// <para>
    /// Implementations must be pure reads. If the collection changes during an opening, that
    /// opening cannot be replayed.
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
