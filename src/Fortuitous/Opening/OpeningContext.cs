namespace Fortuitous
{
    /// <summary>
    /// Caller-supplied state an opening may read (ARCHITECTURE.md §4.2).
    /// </summary>
    /// <remarks>
    /// Opening is a pure function of <c>(pack, context, rng)</c>. State that would otherwise
    /// hide inside a stateful opener — pity counters, bad-luck protection, the player's owned
    /// collection — arrives here as an explicit input, which is what preserves replayability
    /// and parallelism.
    /// <para>
    /// Intentionally empty at M1. The parameter exists because the signature is part of the
    /// architecture; the policies that read it arrive with M2.
    /// </para>
    /// </remarks>
    public sealed class OpeningContext
    {
        /// <summary>A context carrying no state.</summary>
        public static OpeningContext Empty { get; } = new OpeningContext();
    }
}
