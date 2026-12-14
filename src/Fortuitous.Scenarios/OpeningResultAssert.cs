using System;
using System.Collections.Generic;
using Fortuitous.Opening;

namespace Fortuitous.Scenarios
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

        /// <summary>
        /// Asserts how far up its upgrade chain a slot went: 0 for no upgrade, 1 for the slot's
        /// own upgrade, 2 for the tier nested in that.
        /// </summary>
        /// <remarks>
        /// The assertion a multi-tier slot needs. <see cref="Upgraded"/> only says that
        /// <i>something</i> fired, which for a three-deep slot is the question already answered
        /// by the card being unusual — what a test wants to pin is which tier produced it.
        /// </remarks>
        public static void UpgradedToTier(OpeningResult result, int slotIndex, int tier)
        {
            var card = FromSlot(result, slotIndex);

            if (card.UpgradeTier != tier)
            {
                throw new OpeningAssertionException(
                    $"Expected slot {slotIndex} ('{card.SlotName}') to reach upgrade tier {tier}, but it reached " +
                    $"tier {card.UpgradeTier} — it drew '{card.Card.Id}' from pool '{card.PoolName}' " +
                    $"({card.UpgradeSource}).");
            }
        }

        /// <summary>Asserts a slot's upgrade came from bad-luck protection rather than the roll.</summary>
        public static void UpgradedByPity(OpeningResult result, int slotIndex)
        {
            var card = FromSlot(result, slotIndex);

            if (card.UpgradeSource != UpgradeSource.Pity)
            {
                throw new OpeningAssertionException(
                    $"Expected slot {slotIndex} ('{card.SlotName}') to upgrade by pity, but its upgrade source " +
                    $"was {card.UpgradeSource}.");
            }
        }

        /// <summary>Asserts what duplicate protection did to a slot's draw.</summary>
        public static void DuplicateProtection(
            OpeningResult result,
            int slotIndex,
            DuplicateProtectionOutcome expected)
        {
            var card = FromSlot(result, slotIndex);

            if (card.DuplicateProtection != expected)
            {
                throw new OpeningAssertionException(
                    $"Expected duplicate protection at slot {slotIndex} ('{card.SlotName}') to be {expected}, " +
                    $"but it was {card.DuplicateProtection} — it drew '{card.Card.Id}' from pool '{card.PoolName}'.");
            }
        }

        /// <summary>Asserts the misses standing against a pity counter after an opening.</summary>
        public static void PityMisses(OpeningResult result, string counterKey, uint expected)
        {
            Require(result);

            var actual = result.UpdatedPityCounters.MissesFor(counterKey);

            if (actual != expected)
            {
                throw new OpeningAssertionException(
                    $"Expected pity counter '{counterKey}' to stand at {expected} miss(es) after the opening, " +
                    $"but it stands at {actual}.");
            }
        }

        /// <summary>Asserts no card in the opening is one the collection already held.</summary>
        public static void NoDuplicatesOf(OpeningResult result, params string[] ownedCardIds)
        {
            Require(result);

            if (ownedCardIds is null)
            {
                throw new ArgumentNullException(nameof(ownedCardIds));
            }

            for (var i = 0; i < result.Cards.Count; i++)
            {
                var id = result.Cards[i].Card.Id.Value;

                for (var j = 0; j < ownedCardIds.Length; j++)
                {
                    if (string.Equals(id, ownedCardIds[j], StringComparison.Ordinal))
                    {
                        throw new OpeningAssertionException(
                            $"Slot {i} ('{result.Cards[i].SlotName}') produced '{id}', which was already owned. " +
                            $"Duplicate protection reported {result.Cards[i].DuplicateProtection}.");
                    }
                }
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

                if (a.UpgradeSource != b.UpgradeSource)
                {
                    throw new OpeningAssertionException(
                        $"Openings differ at slot {i}: upgrade source {a.UpgradeSource} vs {b.UpgradeSource}.");
                }

                // Two openings that landed on the same pool by different routes up a chain are
                // not the same opening, and a round-trip that lost a tier would otherwise pass
                // here as long as the pools happened to line up.
                if (a.UpgradeTier != b.UpgradeTier)
                {
                    throw new OpeningAssertionException(
                        $"Openings differ at slot {i}: upgrade tier {a.UpgradeTier} vs {b.UpgradeTier}.");
                }

                if (a.DuplicateProtection != b.DuplicateProtection)
                {
                    throw new OpeningAssertionException(
                        $"Openings differ at slot {i}: duplicate protection {a.DuplicateProtection} vs " +
                        $"{b.DuplicateProtection}.");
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
