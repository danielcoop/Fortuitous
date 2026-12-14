using Fortuitous.Opening;

namespace Fortuitous.Randomness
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
    /// bounded reduction. That base class exposes the raw 64-bit <see cref="RandomSource.Next"/>
    /// it reduces from; the interface deliberately does not, because raw bits are one way to
    /// build a bounded draw rather than something every source can answer. A scripted double
    /// has bounded values and no bits behind them, and an interface member such a double must
    /// throw on is a member waiting to be called.
    /// </para>
    /// </remarks>
    public interface IRandomSource
    {
        /// <summary>
        /// Identifies the algorithm and its version, e.g. <c>xoshiro256**/1</c>.
        /// </summary>
        /// <remarks>
        /// Stamped onto every <see cref="OpeningResult"/> so a persisted opening records what
        /// produced it (ARCHITECTURE.md §5.4). Without it, §5.1's promise that the algorithm
        /// version travels with persisted seeds is unenforceable: a replay against a changed
        /// generator would silently produce different cards instead of refusing.
        /// <para>
        /// It lives on the source rather than on one implementation because the engine is handed
        /// an <see cref="IRandomSource"/> and never sees a seed or a concrete type. Test doubles
        /// report their own id, which is the point — a result stamped <c>scripted/1</c> is
        /// visibly not something that can be replayed from a seed.
        /// </para>
        /// <para>
        /// Changing a generator's output without changing this string is the one mistake this
        /// property exists to prevent.
        /// </para>
        /// </remarks>
        string AlgorithmId { get; }

        /// <summary>
        /// Returns a uniformly distributed value in <c>[0, exclusiveUpperBound)</c>, without
        /// modulo bias.
        /// </summary>
        /// <param name="exclusiveUpperBound">
        /// The bound, exclusive. Must be greater than zero; the engine never asks for a bound
        /// of zero, because a pool with no total weight cannot exist.
        /// </param>
        /// <returns>A value in <c>[0, <paramref name="exclusiveUpperBound"/>)</c>.</returns>
        ulong NextBounded(ulong exclusiveUpperBound);
    }
}
