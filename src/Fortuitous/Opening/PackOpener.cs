using System;
using System.Collections.Generic;

namespace Fortuitous
{
    /// <summary>
    /// Opens packs. Opening is a pure function of <c>(pack, context, rng)</c> (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// <b>Draw order is part of the determinism contract.</b> For each slot in authoring order:
    /// the upgrade roll is consumed first (when the slot has an upgrade), then the selection
    /// roll. Reordering these, or consuming a draw conditionally where the contract says
    /// unconditionally, shifts every subsequent value and changes results for the same seed.
    /// </remarks>
    public static class PackOpener
    {
        public static OpeningResult Open(PackDefinition pack, OpeningContext context, IRandomSource random)
        {
            if (pack is null)
            {
                throw new ArgumentNullException(nameof(pack));
            }

            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (random is null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var slots = pack.Slots;
            var drawn = new List<OpenedCard>(slots.Count);

            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var pool = slot.Pool;
                var upgraded = false;

                if (slot.Upgrade is not null)
                {
                    var upgrade = slot.Upgrade;
                    var roll = random.NextBounded(upgrade.Denominator);

                    if (roll < upgrade.Numerator)
                    {
                        pool = upgrade.Pool;
                        upgraded = true;
                    }
                }

                var card = Select(pool, random);
                drawn.Add(new OpenedCard(card, i, slot.Name, pool.Name, upgraded));
            }

            return new OpeningResult(pack, drawn);
        }

        /// <summary>
        /// Weighted selection by cumulative integer weight over entries in authoring order.
        /// </summary>
        private static CardDefinition Select(CardPool pool, IRandomSource random)
        {
            var roll = random.NextBounded(pool.TotalWeight);
            var entries = pool.Entries;
            ulong cumulative = 0;

            for (var i = 0; i < entries.Count; i++)
            {
                cumulative += entries[i].Weight;

                if (roll < cumulative)
                {
                    return entries[i].Card;
                }
            }

            throw new InvalidOperationException(
                $"Pool '{pool.Name}' failed to select for roll {roll} against total weight {pool.TotalWeight}. " +
                "This indicates the pool's total weight disagrees with its entries.");
        }
    }
}
