using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;

namespace Fortuitous.Examples.BlazorPackOpening.Game;

// What crosses into the browser. The 3D stage never sees a Fortuitous type: it gets flat
// records, serialised by Blazor's JS interop, and the opening itself never leaves the server.

/// <summary>A pack as the 3D stage draws it.</summary>
/// <param name="Slots">Slot names in slot order; the playmat draws a zone for each.</param>
/// <param name="Contents">The odds sheet printed on the back of the wrapper.</param>
public sealed record PackView(
    string SetId,
    string SetName,
    string PackName,
    IReadOnlyList<string> Slots,
    IReadOnlyList<string> Contents);

/// <summary>One printing, with everything needed to draw its face.</summary>
public sealed record CardFace(
    string Id,
    string Name,
    string TypeLine,
    string Flavour,
    string Art,
    string Rarity,
    int Rank,
    string? Variant,
    string SetId,
    string SetName,
    string Number);

/// <summary>One card out of an opening: its face, and how the engine produced it.</summary>
/// <param name="Index">The card's slot index — results arrive in slot order.</param>
/// <param name="IsNew">Whether the player owned no copy before this pack.</param>
/// <param name="UpgradeTier">0 when the slot did not upgrade; 1 for the first tier, 2 for the nested one.</param>
/// <param name="UpgradeSource">"None", "Roll" or "Pity".</param>
public sealed record RevealedCard(
    int Index,
    CardFace Face,
    bool IsNew,
    string SlotName,
    string PoolName,
    int UpgradeTier,
    string UpgradeSource,
    string DuplicateProtection);

/// <summary>An opening, ready to be revealed.</summary>
/// <param name="Seed">A string: a <c>ulong</c> does not survive a JavaScript number.</param>
public sealed record OpeningView(string Seed, string SetId, IReadOnlyList<RevealedCard> Cards);

/// <summary>One bad-luck counter, as the odds panel draws it.</summary>
public sealed record PityMeter(string Key, string Tier, string Odds, uint Misses, uint Threshold);

/// <summary>One line of the opening history.</summary>
public sealed record HistoryEntry(
    int Number,
    ulong Seed,
    string SetName,
    string BestCard,
    string BestRarity,
    bool Protected,
    string AlgorithmId,
    IReadOnlyList<string> PityRead);
