using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace Fortuitous.Examples.RealProduct;

/// <summary>
/// Opens a great many packs and counts what came out.
/// </summary>
/// <remarks>
/// Deliberately dumb: it opens packs through the ordinary public API and tallies the results,
/// with no special access to the engine's internals. A simulation that reached inside would be
/// measuring the implementation rather than the product.
/// <para>
/// Everything it counts is read off provenance — which slot produced a card, whether an upgrade
/// fired — rather than inferred from rarities. That is the difference between "a mythic showed
/// up" and "the rare slot upgraded", and only the second is the published claim.
/// </para>
/// </remarks>
internal sealed class Simulation
{
    private readonly Dictionary<string, int> _landsBySeason = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _foilLandsBySeason = new(StringComparer.Ordinal);
    private readonly int[] _raresPerPack = new int[8];

    internal int Packs { get; private set; }

    internal int MythicSlotUpgrades { get; private set; }

    internal int ListSlotUpgrades { get; private set; }

    /// <summary>Packs whose dedicated foil slot produced a foil printing.</summary>
    internal int FoilSlotFoils { get; private set; }

    /// <summary>Every foil printing, from any slot — including the foil basic land.</summary>
    internal int TotalFoils { get; private set; }

    internal int PacksWithDuplicateCommons { get; private set; }

    internal int TotalRares { get; private set; }

    internal IReadOnlyDictionary<string, int> LandsBySeason => _landsBySeason;

    internal IReadOnlyDictionary<string, int> FoilLandsBySeason => _foilLandsBySeason;

    internal IReadOnlyList<int> RaresPerPackHistogram => _raresPerPack;

    internal void Run(PackDefinition pack, ulong seed, int packs)
    {
        // One generator across the whole run, as a real session consumes it — not a fresh seed
        // per pack, which would sample the seed space rather than the sequence.
        var random = new Xoshiro256StarStar(seed);
        var commons = new List<string>();

        for (var i = 0; i < packs; i++)
        {
            var result = PackOpener.Open(pack, OpeningContext.Empty, random);

            Packs++;
            commons.Clear();

            var rares = 0;

            foreach (var opened in result.Cards)
            {
                var card = opened.Card;

                if (card.Variant is not null)
                {
                    TotalFoils++;

                    if (opened.SlotName == "foil")
                    {
                        FoilSlotFoils++;
                    }
                }

                if (card.Rarity.Value is "rare" or "mythic")
                {
                    rares++;
                }

                switch (opened.SlotName)
                {
                    case "rare" when opened.WasUpgraded:
                        MythicSlotUpgrades++;
                        break;

                    case "common-or-list" when opened.WasUpgraded:
                        ListSlotUpgrades++;
                        break;

                    case "common" or "common-or-list":
                        commons.Add(card.Id.Value);
                        break;

                    case "land":
                        RecordLand(card);
                        break;
                }
            }

            TotalRares += rares;
            _raresPerPack[Math.Min(rares, _raresPerPack.Length - 1)]++;

            if (HasDuplicate(commons))
            {
                PacksWithDuplicateCommons++;
            }
        }
    }

    private void RecordLand(CardDefinition card)
    {
        // The season is a tag on the printing. CardFilter has no tag axis, so the pack could not
        // select on it — but a consumer reading results back certainly can.
        var season = card.Tags.Count > 0 ? card.Tags[0].Value : "unknown";

        _landsBySeason.TryGetValue(season, out var count);
        _landsBySeason[season] = count + 1;

        if (card.Variant is not null)
        {
            _foilLandsBySeason.TryGetValue(season, out var foils);
            _foilLandsBySeason[season] = foils + 1;
        }
    }

    private static bool HasDuplicate(List<string> ids)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            for (var j = i + 1; j < ids.Count; j++)
            {
                if (string.Equals(ids[i], ids[j], StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
