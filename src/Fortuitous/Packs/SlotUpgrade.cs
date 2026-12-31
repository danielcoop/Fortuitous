using System;

namespace Fortuitous.Packs
{
    /// <summary>
    /// A chance that a slot draws from a different pool: "the rare slot becomes a mythic 1 in 8"
    /// (ARCHITECTURE.md §4.1).
    /// </summary>
    /// <remarks>
    /// The chance is an exact integer ratio, because selection must not use floating point (§5.3).
    /// <para>
    /// <b>Upgrades chain.</b> An upgrade may carry an <see cref="Upgrade"/> of its own, so a slot
    /// can read like an odds sheet: <c>rare 1 in 8 -&gt; mythic, 1 in 25 -&gt; secret</c>. Each
    /// tier's odds are <i>relative to the tier below it</i>, because a tier is reached only when
    /// the one below fires. "1 in 25" is one in twenty-five mythics, not one in twenty-five packs.
    /// </para>
    /// <para>
    /// Each tier has its own <see cref="Pity"/> rule and counter, so one slot can have "guaranteed
    /// mythic every 30, guaranteed secret every 200".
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
        /// Declares an upgrade that may itself upgrade further, as one tier of a chain.
        /// </summary>
        /// <param name="numerator">How many times in <paramref name="denominator"/> this tier
        /// fires.</param>
        /// <param name="denominator">The draw space, e.g. 8 for "1 in 8".</param>
        /// <param name="pool">The pool drawn from when this tier fires and the next does
        /// not.</param>
        /// <param name="pity">Bad-luck protection for <b>this tier</b>, counted in attempts at
        /// it.</param>
        /// <param name="upgrade">The next tier up, attempted only when this one fires. Null ends
        /// the chain.</param>
        /// <remarks>
        /// This is a separate constructor because the public API is frozen, and adding an optional
        /// parameter would change an existing signature.
        /// </remarks>
        /// <exception cref="ArgumentOutOfRangeException"> <paramref name="denominator"/> is zero,
        /// <paramref name="numerator"/> is zero, or the numerator exceeds the denominator.
        /// </exception>
        /// <exception cref="ArgumentNullException"><paramref name="pool"/> is null.</exception>
        /// <exception cref="ArgumentException"> A later tier of <paramref name="upgrade"/> reads
        /// the same pity counter key as this one. </exception>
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
        /// The optional bad-luck protection: after enough consecutive misses the upgrade is forced.
        /// Its counter is on <see cref="Fortuitous.Opening.OpeningContext"/>.
        /// </summary>
        /// <remarks>
        /// It counts <b>attempts at this tier</b>, not packs or slots. A higher tier is attempted
        /// only when the one below it fires, so "guaranteed at 30" on a second tier means thirty
        /// mythics, not thirty packs (§4.2).
        /// </remarks>
        public PityRule? Pity { get; }

        /// <summary>
        /// The next tier up, attempted only when this one fires. Null for the last tier.
        /// </summary>
        /// <remarks>
        /// A chain cannot loop, because it is built from its top tier down and every tier is
        /// immutable.
        /// </remarks>
        public SlotUpgrade? Upgrade { get; }

        /// <summary>Renders the upgrade the way an odds sheet would read it.</summary>
        /// <returns> Text such as <c>1 in 8 -&gt; mythics</c>, followed by the pity rule if there
        /// is one, and by each further tier after <c>then</c>. </returns>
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
        /// Two <i>slots</i> may share a counter (§4.2). Two tiers of the <i>same</i> chain may not:
        /// when the lower tier fires it resets the counter, and the tier above then writes it again
        /// in the same slot, so it records neither tier's misses.
        /// <para>
        /// Checking this tier against the ones above it is enough, because each of those was
        /// checked when it was built.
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
                    other.CounterKey == pity.CounterKey)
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
