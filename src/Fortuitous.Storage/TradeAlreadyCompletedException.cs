namespace Fortuitous.Storage;

/// <summary>This trade id has been used before, so nothing moved this time.</summary>
/// <remarks>
/// Usually a request that was sent again after its answer was lost. The trade is done: tell the
/// players so.
/// </remarks>
public sealed class TradeAlreadyCompletedException : Exception
{
    internal TradeAlreadyCompletedException(string tradeId, Exception? innerException = null)
        : base($"Trade '{tradeId}' has already been carried out. Nothing moved this time.", innerException)
    {
        TradeId = tradeId;
    }

    /// <summary>The id that was used before.</summary>
    public string TradeId { get; }
}
