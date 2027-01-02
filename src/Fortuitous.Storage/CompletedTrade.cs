namespace Fortuitous.Storage;

/// <summary>Both players as they stand after a trade, from <see cref="TradeStore.CompleteAsync"/>.</summary>
/// <remarks>
/// As saved, so you can show them, or carry on with either in <see cref="PlayerStore"/>, without loading
/// them again. Inside a transaction of your own, this is only true once you commit.
/// </remarks>
public sealed class CompletedTrade
{
    internal CompletedTrade(PlayerSnapshot firstPlayer, PlayerSnapshot secondPlayer)
    {
        FirstPlayer = firstPlayer;
        SecondPlayer = secondPlayer;
    }

    /// <summary>The player in <see cref="Trading.Trade.FirstPlayerId"/>.</summary>
    public PlayerSnapshot FirstPlayer { get; }

    /// <summary>The player in <see cref="Trading.Trade.SecondPlayerId"/>.</summary>
    public PlayerSnapshot SecondPlayer { get; }
}
