namespace Fortuitous
{
    /// <summary>
    /// A source of deterministic randomness (ARCHITECTURE.md §5).
    /// </summary>
    /// <remarks>
    /// The pack engine only ever calls <see cref="NextBounded"/>. Exposing bounded generation as
    /// the primitive — rather than leaving callers to reduce raw bits themselves — keeps the
    /// unbiased reduction inside the determinism contract, and gives test doubles a seam where
    /// an outcome can be scripted directly instead of hunted for by seed.
    /// <para>
    /// Implement via <see cref="RandomSource"/> unless you have reason to supply your own
    /// bounded reduction.
    /// </para>
    /// </remarks>
    public interface IRandomSource
    {
        /// <summary>Returns the next raw 64 bits.</summary>
        ulong Next();

        /// <summary>
        /// Returns a uniformly distributed value in <c>[0, exclusiveUpperBound)</c>, without
        /// modulo bias.
        /// </summary>
        ulong NextBounded(ulong exclusiveUpperBound);
    }
}
