namespace Fortuitous.Storage;

/// <summary>One trade that has been carried out, so that a request sent twice is noticed.</summary>
internal sealed class StoredTrade
{
    public required string TradeId { get; init; }

    public required string FirstPlayerId { get; init; }

    public required string SecondPlayerId { get; init; }
}
