using System;
using System.Collections.Generic;

namespace Fortuitous.Testing
{
    /// <summary>
    /// Assertions over opening provenance, phrased in domain terms rather than indices.
    /// </summary>
    /// <remarks>
    /// Deliberately framework-agnostic: these throw <see cref="OpeningAssertionException"/>
    /// rather than depending on a particular test framework's assertion type.
    /// </remarks>
    public static class OpeningResultAssert
    {
        /// <summary>Asserts the opening produced exactly <paramref name="expected"/> cards.</summary>
        public static void CardCount(OpeningResult result, int expected)
        {
            Require(result);

            if (result.Cards.Count != expected)
            {
                throw new OpeningAssertionException(
                    $"Expected {expected} card(s) but the opening produced {result.Cards.Count}.");
            }
        }

        /// <summary>Asserts the card ids drawn, in slot order.</summary>
        public static void CardIdsInSlotOrder(OpeningResult result, params string[] expected)
        {
            Require(result);

            if (expected is null)
            {
                throw new ArgumentNullException(nameof(expected));
            }

            var actual = new string[result.Cards.Count];
            for (var i = 0; i < result.Cards.Count; i++)
            {
                actual[i] = result.Cards[i].Card.Id.Value;
            }

            if (actual.Length != expected.Length)
            {
                throw new OpeningAssertionException(
                    $"Expected {expected.Length} card(s) but the opening produced {actual.Length}: " +
                    $"[{string.Join(", ", actual)}].");
            }

            for (var i = 0; i < expected.Length; i++)
            {
                if (!string.Equals(actual[i], expected[i], StringComparison.Ordinal))
                {
                    throw new OpeningAssertionException(
                        $"Card at slot {i} was '{actual[i]}' but '{expected[i]}' was expected. " +
                        $"Full result: [{string.Join(", ", actual)}].");
                }
            }
        }

        /// <summary>Returns the card produced by a given slot position.</summary>
        public static OpenedCard FromSlot(OpeningResult result, int slotIndex)
        {
            Require(result);

            if (slotIndex < 0 || slotIndex >= result.Cards.Count)
            {
                throw new OpeningAssertionException(
                    $"Slot index {slotIndex} is out of range; the opening produced {result.Cards.Count} card(s).");
            }

            return result.Cards[slotIndex];
        }

        /// <summary>Asserts a slot produced its card via the upgrade rule.</summary>
        public static void Upgraded(OpeningResult result, int slotIndex)
        {
            var card = FromSlot(result, slotIndex);

            if (!card.WasUpgraded)
            {
                throw new OpeningAssertionException(
                    $"Expected slot {slotIndex} ('{card.SlotName}') to have upgraded, but it drew " +
                    $"'{card.Card.Id}' from pool '{card.PoolName}' without upgrading.");
            }
        }

        /// <summary>Asserts a slot produced its card without upgrading.</summary>
        public static void NotUpgraded(OpeningResult result, int slotIndex)
        {
            var card = FromSlot(result, slotIndex);

            if (card.WasUpgraded)
            {
                throw new OpeningAssertionException(
                    $"Expected slot {slotIndex} ('{card.SlotName}') not to upgrade, but it drew " +
                    $"'{card.Card.Id}' from upgrade pool '{card.PoolName}'.");
            }
        }

        /// <summary>Asserts the slot name and pool name recorded against a result position.</summary>
        public static void Provenance(OpeningResult result, int slotIndex, string slotName, string poolName)
        {
            var card = FromSlot(result, slotIndex);

            if (!string.Equals(card.SlotName, slotName, StringComparison.Ordinal))
            {
                throw new OpeningAssertionException(
                    $"Slot {slotIndex} reported source slot '{card.SlotName}' but '{slotName}' was expected.");
            }

            if (!string.Equals(card.PoolName, poolName, StringComparison.Ordinal))
            {
                throw new OpeningAssertionException(
                    $"Slot {slotIndex} reported pool '{card.PoolName}' but '{poolName}' was expected.");
            }
        }

        /// <summary>Asserts two openings produced identical cards and identical provenance.</summary>
        public static void Matches(OpeningResult first, OpeningResult second)
        {
            Require(first);

            if (second is null)
            {
                throw new ArgumentNullException(nameof(second));
            }

            if (first.Cards.Count != second.Cards.Count)
            {
                throw new OpeningAssertionException(
                    $"Openings differ in size: {first.Cards.Count} vs {second.Cards.Count}.");
            }

            for (var i = 0; i < first.Cards.Count; i++)
            {
                var a = first.Cards[i];
                var b = second.Cards[i];

                if (a.Card.Id != b.Card.Id)
                {
                    throw new OpeningAssertionException(
                        $"Openings differ at slot {i}: '{a.Card.Id}' vs '{b.Card.Id}'.");
                }

                if (a.WasUpgraded != b.WasUpgraded)
                {
                    throw new OpeningAssertionException(
                        $"Openings differ at slot {i}: upgrade fired {a.WasUpgraded} vs {b.WasUpgraded}.");
                }

                if (!string.Equals(a.PoolName, b.PoolName, StringComparison.Ordinal))
                {
                    throw new OpeningAssertionException(
                        $"Openings differ at slot {i}: pool '{a.PoolName}' vs '{b.PoolName}'.");
                }
            }
        }

        /// <summary>Counts how many times each card id appears across many openings.</summary>
        public static IReadOnlyDictionary<string, int> CountByCardId(IEnumerable<OpeningResult> results)
        {
            if (results is null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (var result in results)
            {
                for (var i = 0; i < result.Cards.Count; i++)
                {
                    var id = result.Cards[i].Card.Id.Value;
                    counts.TryGetValue(id, out var current);
                    counts[id] = current + 1;
                }
            }

            return counts;
        }

        private static void Require(OpeningResult result)
        {
            if (result is null)
            {
                throw new ArgumentNullException(nameof(result));
            }
        }
    }
}
