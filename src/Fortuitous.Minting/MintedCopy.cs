using System.Globalization;
using Fortuitous.Cards;

namespace Fortuitous.Minting;

/// <summary>One numbered copy of a card, such as <c>#47 of 500</c>.</summary>
public sealed class MintedCopy
{
    internal MintedCopy(CardId card, uint number, uint? runSize, string playerId, string openingId, int position)
    {
        Card = card;
        Number = number;
        RunSize = runSize;
        PlayerId = playerId;
        OpeningId = openingId;
        Position = position;
    }

    /// <summary>The printing this is a copy of, by its current id.</summary>
    public CardId Card { get; }

    /// <summary>The copy's number, from 1. No other copy of this printing has it.</summary>
    public uint Number { get; }

    /// <summary>How many copies can ever exist, or null for <see cref="PrintRun.Unlimited"/>.</summary>
    public uint? RunSize { get; }

    /// <summary>The player it was issued to.</summary>
    public string PlayerId { get; }

    /// <summary>The opening it came from.</summary>
    public string OpeningId { get; }

    /// <summary>Which card of that opening it was, as an index into <see cref="Opening.OpeningResult.Cards"/>.</summary>
    public int Position { get; }

    /// <summary>Renders the copy for people.</summary>
    /// <returns>Text such as <c>gold-001 #47 of 500</c>, or <c>gold-001 #47</c> for an unlimited run.</returns>
    public override string ToString() => RunSize is { } size
        ? string.Create(CultureInfo.InvariantCulture, $"{Card} #{Number} of {size}")
        : string.Create(CultureInfo.InvariantCulture, $"{Card} #{Number}");
}
