using Fortuitous.Economy;

namespace Fortuitous.Storage;

/// <summary>One change to a player's currency, or one free pack used.</summary>
public sealed class PurseHistoryEntry
{
    internal PurseHistoryEntry(StoredPurseChange row)
    {
        At = new DateTimeOffset(row.AtTicks, TimeSpan.Zero);
        Currency = row.IsFreePack ? null : new CurrencyId(row.ItemId);
        FreePack = row.IsFreePack ? new FreePackId(row.ItemId) : null;
        Change = row.Change;
        Balance = row.Balance;
        Reason = row.Reason;
        OpeningId = row.OpeningId;
    }

    /// <summary>When it was saved, in UTC.</summary>
    public DateTimeOffset At { get; }

    /// <summary>The currency that changed, or null when a free pack was used instead.</summary>
    public CurrencyId? Currency { get; }

    /// <summary>The supply a free pack came from, or null when a currency changed instead.</summary>
    public FreePackId? FreePack { get; }

    /// <summary>How much was added, or taken when negative.</summary>
    public long Change { get; }

    /// <summary>How much the player had afterwards.</summary>
    public long Balance { get; }

    /// <summary>
    /// What it was for: the pack's name after <see cref="PlayerSnapshot.Pay"/>, or your own text from
    /// <see cref="PlayerSnapshot.WithPurse"/>.
    /// </summary>
    public string? Reason { get; }

    /// <summary>The opening it was saved with, if the save was given one.</summary>
    public string? OpeningId { get; }

    /// <summary>Summarises the entry for diagnostics.</summary>
    /// <returns>Text such as <c>-100 coins, 400 left: Booster</c>.</returns>
    public override string ToString() =>
        $"{Change:+0;-0} {(Currency is { } currency ? currency.ToString() : $"free pack '{FreePack}'")}, {Balance} left" +
        (Reason is null ? string.Empty : $": {Reason}");
}
