using System;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Groups printings of the same abstract card, whether they are reprints in other sets or
    /// different finishes (ARCHITECTURE.md §2.3).
    /// </summary>
    /// <remarks>
    /// This is only a grouping key. There is no abstract-card definition behind it, so it can never
    /// point at something missing. It is optional.
    /// <para>
    /// <b>Its stability is not guaranteed (ARCHITECTURE.md §2.3).</b> A <see cref="CardId"/> is
    /// protected by <c>previousIds</c> because collections are stored under it, so reusing one
    /// silently changes what a player owns. Collections are never stored under an abstract card id.
    /// Core carries it and round-trips it through <c>Fortuitous.Json</c>, but never reads it: no
    /// <see cref="Fortuitous.Packs.CardFilter"/> axis selects on it, and <see cref="Catalogue"/>
    /// has no index over it. Reusing one merges two groups in your own UI, where you can see it and
    /// fix the content.
    /// </para>
    /// <para>
    /// <b>If you store abstract card ids</b>, for example to track set completion, treat them as
    /// your own data and migrate them when content changes. Fortuitous does not redirect a retired
    /// one or tell you that it changed. It does report a <c>CaseOnlyAbstractCardCollision</c>
    /// diagnostic for two that differ only by case, because <c>charizard</c> and <c>Charizard</c>
    /// are different groups that look like one.
    /// </para>
    /// </remarks>
    public readonly struct AbstractCardId : IEquatable<AbstractCardId>, IComparable<AbstractCardId>
    {
        private readonly string? _value;

        /// <summary>Wraps validated text as an abstract card id.</summary>
        /// <param name="value">
        /// The identifying text. Trimmed of surrounding whitespace; null, empty, or
        /// whitespace-only text is rejected.
        /// </param>
        /// <exception cref="ArgumentException"><paramref name="value"/> is null or blank.</exception>
        public AbstractCardId(string value)
        {
            _value = IdText.Validate(value, nameof(value), "Abstract card id");
        }

        /// <summary>The underlying text, or an empty string for a default-constructed value.</summary>
        public string Value => _value ?? string.Empty;

        /// <summary>False for a default-constructed value, which is never valid content.</summary>
        public bool HasValue => _value is not null;

        /// <summary>
        /// Ordinal equality, never culture-sensitive (ARCHITECTURE.md §3.1, §5.3).
        /// </summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns>True when both hold the same text.</returns>
        public bool Equals(AbstractCardId other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is AbstractCardId other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        /// <summary>Ordinal ordering, which keeps content order stable across locales.</summary>
        /// <param name="other">The value to compare against.</param>
        /// <returns> A negative number, zero, or a positive number, as
        /// <see cref="string.CompareOrdinal(string, string)"/> would return. </returns>
        public int CompareTo(AbstractCardId other) => string.CompareOrdinal(Value, other.Value);

        /// <summary>Returns <see cref="Value"/> unchanged.</summary>
        /// <returns>The underlying text.</returns>
        public override string ToString() => Value;

        /// <summary>Ordinal equality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when both hold the same text.</returns>
        public static bool operator ==(AbstractCardId left, AbstractCardId right) => left.Equals(right);

        /// <summary>Ordinal inequality.</summary>
        /// <param name="left">The left value.</param>
        /// <param name="right">The right value.</param>
        /// <returns>True when the two hold different text.</returns>
        public static bool operator !=(AbstractCardId left, AbstractCardId right) => !left.Equals(right);
    }
}
