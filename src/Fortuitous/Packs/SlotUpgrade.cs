using System;
using Fortuitous.Opening;

namespace Fortuitous.Packs
{
    /// <summary>
    /// The upgrade/replacement mechanic: with some chance, a slot draws from a different pool
    /// instead — "the rare slot becomes a mythic 1 in 8" (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// The chance is an exact integer ratio, not a probability, keeping the selection path free
    /// of floating point (§5.3).
    /// <para>
    /// <b>Upgrades chain.</b> An upgrade may carry an <see cref="Upgrade"/> of its own, so a
    /// slot can read the way an odds sheet does — <c>rare 1 in 8 -&gt; mythic, 1 in 25 -&gt;
    /// secret</c> — with each tier's odds stated <i>relative to the tier below it</i>. A tier is
    /// reached only when the tier before it fired, which is what makes "1 in 25" unambiguous: it
    /// is one in twenty-five mythics, not one in twenty-five packs. The flat alternative — an
    /// ordered list of tiers hanging off the slot — cannot say which of those two it means.
    /// </para>
    /// <para>
    /// Each tier carries its own <see cref="Pity"/>, and therefore its own counter. That is the
    /// half of this a single upgrade could not express at all: "guaranteed mythic every 30,
    /// guaranteed secret every 200" needs two rules on one slot.
    /// </para>
    /// </remarks>
    public sealed class SlotUpgrade
    {
        /// <summary>Declares an upgrade that fires on an exact integer ratio.</summary>
        /// <param name="numerator">How many times in <paramref name="denominator"/> the upgrade fires.</param>
        /// <param name="denominator">The draw space, e.g. 8 for "1 in 8".</param>
        /// <param name="pool">The pool drawn from when the upgrade fires.</param>
        /// <param name="pity">Optional bad-luck protection guaranteeing the upgrade eventually.</param>
        public SlotUpgrade(uint numerator, uint denominator, CardPool pool, PityRule? pity = null)
            : this(numerator, denominator, pool, pity, null)
        {
        }

        /// <summary>
        /// Declares an upgrade that may itself upgrade further — one tier of a chain.
        /// </summary>
        /// <param name="numerator">How many times in <paramref name="denominator"/> this tier fires.</param>
        /// <param name="denominator">The draw space, e.g. 8 for "1 in 8".</param>
        /// <param name="pool">The pool drawn from when this tier fires and the next does not.</param>
        /// <param name="pity">Bad-luck protection for <b>this tier</b>, counted in attempts at it.</param>
        /// <param name="upgrade">The next tier up, attempted only when this one fires. Null ends the chain.</param>
        /// <remarks>
        /// A separate constructor rather than a fifth optional parameter on the one above: the
        /// public surface is frozen, and adding an optional parameter changes an existing
        /// signature instead of adding to it.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="denominator"/> is zero, <paramref name="numerator"/> is zero, or the
        /// numerator exceeds the denominator.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="pool"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// A later tier of <paramref name="upgrade"/> reads the same pity counter key as this one.
        /// </exception>
        public SlotUpgrade(
            uint numerator,
            uint denominator,
            CardPool pool,
            PityRule? pity,
            SlotUpgrade? upgrade)
        {
            if (denominator == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(denominator), "Denominator must be greater than zero.");
            }

            if (numerator == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerator),
                    "Numerator must be greater than zero. Omit the upgrade instead of authoring one that never fires.");
            }

            if (numerator > denominator)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(numerator),
                    $"Numerator ({numerator}) must not exceed denominator ({denominator}).");
            }

            Numerator = numerator;
            Denominator = denominator;
            Pool = pool ?? throw new ArgumentNullException(nameof(pool));
            Pity = pity;
            Upgrade = upgrade;

            RejectRepeatedCounterKey(pity, upgrade);
        }

        /// <summary>How many times in <see cref="Denominator"/> the upgrade fires.</summary>
        public uint Numerator { get; }

        /// <summary>The draw space the upgrade roll is taken against.</summary>
        public uint Denominator { get; }

        /// <summary>The pool drawn from when the upgrade fires, instead of the slot's own.</summary>
        public CardPool Pool { get; }

        /// <summary>
        /// The optional bad-luck protection: after enough consecutive misses the upgrade is
        /// forced. The counter it reads lives on <see cref="OpeningContext"/>, not here.
        /// </summary>
        /// <remarks>
        /// <b>Attempts at this tier</b> — not packs, and not slots. A tier deeper in a chain is
        /// attempted only when the tier below it fires, so "guaranteed at 30" on a second tier
        /// means thirty attempts at that tier: thirty mythics, not thirty packs. That is the
        /// "attempts, not packs" rule of §4.2 read through a chain whose odds are already
        /// relative to the tier below.
        /// </remarks>
        public PityRule? Pity { get; }

        /// <summary>
        /// The next tier up, attempted only when this one fires. Null for the last tier.
        /// </summary>
        /// <remarks>
        /// Chained rather than listed so each tier's odds stay relative to the tier below, which
        /// is how published odds sheets are written. Cycles are impossible by construction: a
        /// chain is assembled from its top tier downwards and every tier is immutable.
        /// </remarks>
        public SlotUpgrade? Upgrade { get; }

        /// <summary>Renders the upgrade the way an odds sheet would read it.</summary>
        /// <returns>
        /// Text such as <c>1 in 8 -&gt; mythics</c>, with the pity rule appended when one is set
        /// and each further tier appended after <c>then</c>.
        /// </returns>
        public override string ToString()
        {
            var tier = Pity is null
                ? $"{Numerator} in {Denominator} -> {Pool.Name}"
                : $"{Numerator} in {Denominator} -> {Pool.Name} ({Pity})";

            return Upgrade is null ? tier : $"{tier}, then {Upgrade}";
        }

        /// <summary>
        /// Refuses a chain in which two tiers of one slot read the same pity counter.
        /// </summary>
        /// <remarks>
        /// Sharing a counter <i>between slots</i> is deliberate and documented (§4.2): several
        /// slots may advance one guarantee. Sharing it between two tiers of the <i>same</i>
        /// chain is a different thing and has no coherent reading — the lower tier firing resets
        /// the counter to zero, and the tier above then writes it again within the same slot
        /// resolution, so the counter records neither tier's misses. It is knowable when the
        /// pack is built, so it is reported when the pack is built (§7.1).
        /// <para>
        /// One level of walking suffices: every tier below was validated against its own tail
        /// when it was constructed.
        /// </para>
        /// </remarks>
        private static void RejectRepeatedCounterKey(PityRule? pity, SlotUpgrade? upgrade)
        {
            if (pity is null)
            {
                return;
            }

            var tier = upgrade;
            var above = 1;

            while (tier is not null)
            {
                if (tier.Pity is { } other &&
                    string.Equals(other.CounterKey, pity.CounterKey, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"Two tiers of one upgrade chain both read pity counter '{pity.CounterKey}' — this tier " +
                        $"and the one {above} above it. Tiers are attempted in sequence within a single slot, so " +
                        "one counter cannot record the misses of both. Give each tier its own key. Sharing a key " +
                        "between separate slots is legitimate and unaffected.",
                        nameof(upgrade));
                }

                tier = tier.Upgrade;
                above++;
            }
        }
    }
}
