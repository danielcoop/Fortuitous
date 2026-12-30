using System;
using System.Collections.Generic;
using System.Linq;
using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Randomness;

namespace Fortuitous.Minting
{
    /// <summary>
    /// Every numbered copy issued so far, and so which numbers are left.
    /// </summary>
    /// <remarks>
    /// Immutable, like everything else an opening touches: <see cref="Mint"/> returns a new ledger, so
    /// a refused opening changes nothing. To keep one between sessions, store <see cref="Copies"/> and
    /// rebuild it with <see cref="From"/>.
    /// <para>
    /// <b>It can only count what it has seen.</b> One in each player's own save file means "500" per
    /// save, not 500 in the world. For that, players must share a database: use <c>CopyStore</c> in
    /// <c>Fortuitous.Storage</c>.
    /// </para>
    /// </remarks>
    public sealed class CopyLedger
    {
        private readonly MintedCopy[] _copies;

        private CopyLedger(MintedCopy[] copies)
        {
            _copies = copies;
        }

        /// <summary>A ledger with nothing issued.</summary>
        public static CopyLedger Empty { get; } = new CopyLedger(Array.Empty<MintedCopy>());

        /// <summary>Every copy issued, oldest first.</summary>
        public IReadOnlyList<MintedCopy> Copies => _copies;

        /// <summary>Rebuilds a ledger from the copies it held.</summary>
        /// <param name="copies">
        /// All of them. A copy left out looks as if it was never issued, and its number may be issued again.
        /// </param>
        /// <returns>The ledger.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="copies"/> or one of them is null.</exception>
        /// <exception cref="ArgumentException">
        /// Two copies of one card have the same number, or disagree about its run size.
        /// </exception>
        public static CopyLedger From(IEnumerable<MintedCopy> copies)
        {
            if (copies is null)
            {
                throw new ArgumentNullException(nameof(copies));
            }

            var all = copies.ToArray();
            var numbers = new HashSet<(CardId, uint)>();
            var sizes = new Dictionary<CardId, uint?>();

            foreach (var copy in all)
            {
                if (copy is null)
                {
                    throw new ArgumentNullException(nameof(copies), "A copy is null.");
                }

                if (!numbers.Add((copy.Card, copy.Number)))
                {
                    throw new ArgumentException($"There are two copies of {copy}.", nameof(copies));
                }

                if (sizes.TryGetValue(copy.Card, out var size) && size != copy.RunSize)
                {
                    throw new ArgumentException($"Copies of '{copy.Card}' disagree about the size of its print run.", nameof(copies));
                }

                sizes[copy.Card] = copy.RunSize;
            }

            return new CopyLedger(all);
        }

        /// <summary>
        /// Numbers every card in an opening that has a <see cref="PrintRun"/>. Cards without one are
        /// left alone.
        /// </summary>
        /// <remarks>
        /// An opening with no numbered card leaves no trace, so sending that one twice is not noticed.
        /// </remarks>
        /// <param name="openingId">Your own id for this opening, different for each one.</param>
        /// <param name="playerId">Your own id for the player.</param>
        /// <param name="result">The opening.</param>
        /// <param name="shuffle">
        /// Picks each limited card's number at random from those left. Leave it out to give them out in
        /// order: #1, #2, #3. Cards with no limit are always numbered in order.
        /// </param>
        /// <returns>
        /// A new ledger; this one is unchanged. <see cref="FindOpening"/> on it returns the new copies.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="result"/> is null.</exception>
        /// <exception cref="ArgumentException">An id is blank.</exception>
        /// <exception cref="PrintRunSoldOutException">A limited card has too few numbers left.</exception>
        /// <exception cref="OpeningAlreadyMintedException">This opening id has been used before.</exception>
        /// <exception cref="InvalidOperationException">
        /// A print run's size has changed since its first copy was issued, or a card and its previous id
        /// have both been issued the same number.
        /// </exception>
        public CopyLedger Mint(string openingId, string playerId, OpeningResult result, IRandomSource? shuffle = null)
        {
            Require.Id(openingId, "Opening id", nameof(openingId));
            Require.Id(playerId, "Player id", nameof(playerId));

            if (result is null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            if (FindOpening(openingId).Count > 0)
            {
                throw new OpeningAlreadyMintedException(openingId);
            }

            var issued = new List<MintedCopy>(_copies);
            var taken = new Dictionary<CardId, SortedSet<uint>>();

            for (var position = 0; position < result.Cards.Count; position++)
            {
                var card = result.Cards[position].Card;

                if (!(card.PrintRun is { } run))
                {
                    continue;
                }

                if (!taken.TryGetValue(card.Id, out var numbers))
                {
                    numbers = NumbersTaken(card, run);
                    taken.Add(card.Id, numbers);
                }

                var left = (run.Size ?? uint.MaxValue) - (uint)numbers.Count;

                if (left == 0)
                {
                    throw new PrintRunSoldOutException(card.Id, run.Size ?? uint.MaxValue);
                }

                var number = Free(numbers, shuffle is null || !run.IsLimited ? 0 : (uint)shuffle.NextBounded(left));
                numbers.Add(number);
                issued.Add(new MintedCopy(card.Id, number, run.Size, playerId, openingId, position));
            }

            return new CopyLedger(issued.ToArray());
        }

        /// <summary>Finds the numbers an opening was given.</summary>
        /// <param name="openingId">The id it was minted with.</param>
        /// <returns>Its copies in slot order. Empty when it held no numbered card, or never happened.</returns>
        public IReadOnlyList<MintedCopy> FindOpening(string openingId) =>
            _copies.Where(copy => string.Equals(copy.OpeningId, openingId, StringComparison.Ordinal)).OrderBy(copy => copy.Position).ToArray();

        /// <summary>Lists every numbered copy issued to a player.</summary>
        /// <param name="playerId">The player.</param>
        /// <returns>Their copies, by card id and then number.</returns>
        public IReadOnlyList<MintedCopy> FindPlayerCopies(string playerId) =>
            _copies.Where(copy => string.Equals(copy.PlayerId, playerId, StringComparison.Ordinal))
                .OrderBy(copy => copy.Card).ThenBy(copy => copy.Number).ToArray();

        /// <summary>Summarises the ledger for diagnostics.</summary>
        /// <returns>Text such as <c>12 numbered copies</c>.</returns>
        public override string ToString() => $"{_copies.Length} numbered copies";

        /// <summary>The free number with <paramref name="skip"/> free ones below it.</summary>
        private static uint Free(SortedSet<uint> taken, uint skip)
        {
            var number = skip + 1;

            foreach (var other in taken)
            {
                if (other > number)
                {
                    break;
                }

                number++;
            }

            return number;
        }

        private SortedSet<uint> NumbersTaken(CardDefinition card, PrintRun run)
        {
            var numbers = new SortedSet<uint>();

            foreach (var copy in _copies)
            {
                // A renamed card carries on with the numbers it has left. Starting again would issue
                // every number a second time.
                if (copy.Card != card.Id && !card.PreviousIds.Contains(copy.Card))
                {
                    continue;
                }

                if (copy.RunSize != run.Size)
                {
                    throw new InvalidOperationException(
                        $"Card '{card.Id}' is {run} in this content, but its first copy was issued when it was " +
                        $"{(copy.RunSize is { } was ? $"limited to {was}" : "unlimited")}. A print run cannot change once copies exist.");
                }

                if (!numbers.Add(copy.Number))
                {
                    throw new InvalidOperationException(
                        $"Card '{card.Id}' has number {copy.Number} issued under more than one of its ids.");
                }
            }

            return numbers;
        }
    }
}
