namespace Fortuitous.Trading
{
    /// <summary>A player cannot give what the trade says, so nothing moved.</summary>
    /// <remarks>
    /// Ordinary when an offer has been waiting: the card may have gone in another trade. Drop the offer
    /// and say so.
    /// </remarks>
    public sealed class TradeRefusedException : Exception
    {
        /// <summary>Reports a trade that cannot go ahead.</summary>
        /// <param name="problems">What is wrong, from <see cref="Trade.FindProblems"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="problems"/> is null.</exception>
        public TradeRefusedException(IReadOnlyList<TradeProblem> problems)
            : base("The trade cannot go ahead: " + string.Join("; ", problems ?? throw new ArgumentNullException(nameof(problems))) + ".")
        {
            Problems = problems;
        }

        /// <summary>Everything that is wrong, for both players.</summary>
        public IReadOnlyList<TradeProblem> Problems { get; }
    }
}
