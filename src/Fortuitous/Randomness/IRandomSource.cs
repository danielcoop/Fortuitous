
namespace Fortuitous.Randomness
{
    /// <summary>
    /// A source of deterministic randomness (ARCHITECTURE.md §5).
    /// </summary>
    /// <remarks>
    /// The pack engine only ever calls <see cref="NextBounded"/>. The way raw bits are reduced to a
    /// bounded value without bias is therefore part of the determinism contract, and a test can
    /// script the values directly.
    /// <para>
    /// To write your own generator, derive from <see cref="RandomSource"/>, which does the
    /// reduction for you. Implement this interface directly only if you need a different one. It
    /// has no member for raw bits, because a scripted source has none.
    /// </para>
    /// </remarks>
    public interface IRandomSource
    {
        /// <summary>
        /// Identifies the algorithm and its version, e.g. <c>xoshiro256**/1</c>.
        /// </summary>
        /// <remarks>
        /// Recorded on every <see cref="Fortuitous.Opening.OpeningResult"/>, so that a replay can
        /// refuse to run on a different generator (ARCHITECTURE.md §5.4). Without it, the replay
        /// would silently give different cards.
        /// <para>
        /// Sources made for tests have ids of their own. A result marked <c>scripted/1</c> cannot
        /// be replayed from a seed.
        /// </para>
        /// <para>
        /// Always change this string when the generator's output changes.
        /// </para>
        /// </remarks>
        string AlgorithmId { get; }

        /// <summary>
        /// Returns a uniformly distributed value in <c>[0, exclusiveUpperBound)</c>, without modulo
        /// bias.
        /// </summary>
        /// <param name="exclusiveUpperBound"> The bound, exclusive. Must be greater than zero; the
        /// engine never asks for zero, because every pool has some weight. </param>
        /// <returns>A value in <c>[0, <paramref name="exclusiveUpperBound"/>)</c>.</returns>
        ulong NextBounded(ulong exclusiveUpperBound);
    }
}
