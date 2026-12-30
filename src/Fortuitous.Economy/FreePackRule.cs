using System;

namespace Fortuitous.Economy
{
    /// <summary>How a supply of free packs comes back.</summary>
    /// <remarks>
    /// Two kinds: <see cref="Every"/>, a timer that adds one at a time, and <see cref="Daily"/>, which
    /// refills all at once. A player seen for the first time has a full supply.
    /// </remarks>
    public sealed class FreePackRule
    {
        private readonly TimeSpan _interval;
        private readonly TimeSpan? _resetsAt;

        private FreePackRule(uint limit, TimeSpan interval, TimeSpan? resetsAt)
        {
            Limit = limit;
            _interval = interval;
            _resetsAt = resetsAt;
        }

        /// <summary>The most a player can gather.</summary>
        public uint Limit { get; }

        /// <summary>One more each time the interval passes, until the player holds the limit.</summary>
        /// <remarks>
        /// The timer runs only below the limit, and it is never restarted: spending one 11 hours into
        /// a 12-hour wait leaves one hour to go.
        /// </remarks>
        /// <param name="interval">How long each one takes. More than zero.</param>
        /// <param name="holdUpTo">The most a player can gather. At least 1.</param>
        /// <returns>The rule.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Either is too small.</exception>
        public static FreePackRule Every(TimeSpan interval, uint holdUpTo)
        {
            if (interval <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(interval), interval, "The interval must be more than zero.");
            }

            return new FreePackRule(AtLeastOne(holdUpTo, nameof(holdUpTo)), interval, null);
        }

        /// <summary>A full supply at the same moment every day. Unused ones do not add up.</summary>
        /// <param name="count">How many a day. At least 1.</param>
        /// <param name="resetsAtUtc">
        /// The time of day, in UTC, when the new day starts. Midnight by default. It is one moment for
        /// everybody, so a player gains nothing by changing time zone.
        /// </param>
        /// <returns>The rule.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// The count is zero, or the time is not within one day.
        /// </exception>
        public static FreePackRule Daily(uint count, TimeSpan resetsAtUtc = default)
        {
            if (resetsAtUtc < TimeSpan.Zero || resetsAtUtc >= TimeSpan.FromDays(1))
            {
                throw new ArgumentOutOfRangeException(nameof(resetsAtUtc), resetsAtUtc, "A time of day runs from 00:00 to just before 24:00.");
            }

            return new FreePackRule(AtLeastOne(count, nameof(count)), TimeSpan.FromDays(1), resetsAtUtc);
        }

        /// <summary>Describes the rule for diagnostics.</summary>
        /// <returns>Text such as <c>one every 12:00:00, up to 2</c> or <c>2 a day, from 04:00:00 UTC</c>.</returns>
        public override string ToString() =>
            _resetsAt is { } time ? $"{Limit} a day, from {time} UTC" : $"one every {_interval}, up to {Limit}";

        /// <summary>What a supply has become by now, and when it next grows.</summary>
        internal (FreePackSupply Supply, DateTimeOffset? NextAt) At(FreePackSupply supply, DateTimeOffset now)
        {
            // A clock that went backwards gives nothing and takes nothing.
            now = now > supply.AsOf ? now : supply.AsOf;

            if (supply.Count >= Limit)
            {
                // Full, or above a limit that was lowered since. Nothing is accruing, so the wait for
                // the next one starts when one is spent.
                return (new FreePackSupply(supply.Id, supply.Count, now), null);
            }

            if (_resetsAt is { } time)
            {
                return Day(now, time) > Day(supply.AsOf, time)
                    ? (new FreePackSupply(supply.Id, Limit, now), null)
                    : (new FreePackSupply(supply.Id, supply.Count, now), NextReset(now, time));
            }

            var gained = (now - supply.AsOf).Ticks / _interval.Ticks;

            if (gained >= Limit - supply.Count)
            {
                return (new FreePackSupply(supply.Id, Limit, now), null);
            }

            // Moved on by whole intervals only, which keeps the part already waited.
            var asOf = supply.AsOf.AddTicks(gained * _interval.Ticks);
            var next = _interval.Ticks <= DateTimeOffset.MaxValue.Ticks - asOf.Ticks ? asOf + _interval : DateTimeOffset.MaxValue;
            return (new FreePackSupply(supply.Id, supply.Count + (uint)gained, asOf), next);
        }

        /// <summary>A supply after its next free pack is brought closer. Null brings it here now.</summary>
        internal FreePackSupply Sooner(FreePackSupply supply, DateTimeOffset now, TimeSpan? by)
        {
            now = now > supply.AsOf ? now : supply.AsOf;
            var current = At(supply, now).Supply;

            if (current.Count >= Limit)
            {
                // Refused, so that a game which has just charged for this does not charge for nothing.
                throw new InvalidOperationException($"Free packs '{supply.Id}' are full, so there is no wait to shorten.");
            }

            if (by is null)
            {
                return new FreePackSupply(supply.Id, _resetsAt is null ? current.Count + 1 : Limit, now);
            }

            if (_resetsAt is { })
            {
                throw new InvalidOperationException($"Free packs '{supply.Id}' come back at a set time of day, which cannot be moved for one player. Use {nameof(Purse.SkipWait)}.");
            }

            var ticks = Math.Max(0, current.AsOf.UtcTicks - by.Value.Ticks);
            return At(new FreePackSupply(supply.Id, current.Count, new DateTimeOffset(ticks, TimeSpan.Zero)), now).Supply;
        }

        private static long Day(DateTimeOffset moment, TimeSpan resetsAt) =>
            FloorDivide(moment.UtcTicks - resetsAt.Ticks, TimeSpan.TicksPerDay);

        private static DateTimeOffset NextReset(DateTimeOffset now, TimeSpan resetsAt)
        {
            var ticks = ((Day(now, resetsAt) + 1) * TimeSpan.TicksPerDay) + resetsAt.Ticks;
            return ticks <= DateTimeOffset.MaxValue.Ticks ? new DateTimeOffset(ticks, TimeSpan.Zero) : DateTimeOffset.MaxValue;
        }

        // Only the first day of the year 1 is ever negative.
        private static long FloorDivide(long value, long by) => value >= 0 ? value / by : -1;

        private static uint AtLeastOne(uint count, string parameter) =>
            count > 0 ? count : throw new ArgumentOutOfRangeException(parameter, count, "There must be at least 1.");
    }
}
