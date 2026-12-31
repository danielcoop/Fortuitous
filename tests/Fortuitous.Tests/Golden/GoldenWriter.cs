using System.Text;
using Fortuitous.Opening;

namespace Fortuitous.Tests.Golden;

/// <summary>
/// Renders openings as stable, reviewable text.
/// </summary>
/// <remarks>
/// Reviewers read this in a pull request, so everything a mechanic can change has a column: the
/// card, its slot and pool, whether an upgrade fired and why, and what duplicate protection did.
/// <para>
/// Nothing here may depend on a dictionary's order, the clock, the machine, or a file path. Two
/// machines must produce identical bytes.
/// </para>
/// <para>
/// It is in the test project and not in <c>Fortuitous.Scenarios</c>, so that the format can change
/// freely.
/// </para>
/// </remarks>
public sealed class GoldenWriter
{
    private readonly StringBuilder _text = new();

    public GoldenWriter(string scenario, string algorithmId, string description)
    {
        _text.Append("# Fortuitous golden file\n");
        _text.Append("# scenario:  ").Append(scenario).Append('\n');
        _text.Append("# algorithm: ").Append(algorithmId).Append('\n');
        _text.Append("#\n");

        foreach (var line in description.Split('\n'))
        {
            _text.Append("# ").Append(line).Append('\n');
        }

        _text.Append("#\n");
        _text.Append("# A diff here means an opening that already existed now produces something\n");
        _text.Append("# different. Unless the algorithm line above changed too, that is a determinism\n");
        _text.Append("# break: every seed a consumer persisted would replay to different cards.\n");
        _text.Append("#\n");
        _text.Append("# Content is frozen in GoldenContent.cs. Regenerate with\n");
        _text.Append("# FORTUITOUS_REGENERATE_GOLDEN=1 (the run then fails on purpose).\n");
    }

    public void Write(string label, OpeningResult result)
    {
        _text.Append('\n').Append(label).Append('\n');

        for (var i = 0; i < result.Cards.Count; i++)
        {
            var card = result.Cards[i];

            _text.Append("  [").Append(i).Append("] ")
                .Append(Pad("slot=" + card.SlotName, 20))
                .Append(Pad("pool=" + card.PoolName, 24))
                .Append(Pad("card=" + card.Card.Id.Value, 20))
                .Append(Pad("upgrade=" + card.UpgradeSource + Tier(card), 16))
                .Append("dup=").Append(card.DuplicateProtection)
                .Append('\n');
        }

        _text.Append("  counters-after: ").Append(Counters(result.UpdatedPityCounters)).Append('\n');

        var record = result.ReplayRecord!;
        _text.Append("  replay-algorithm: ").Append(record.AlgorithmId).Append('\n');
        _text.Append("  replay-counters:  ").Append(Counters(record.PityCountersRead)).Append('\n');
        _text.Append("  replay-ownership: ").Append(Ownership(record)).Append('\n');
    }

    public string ToText() => _text.ToString();

    /// <summary>
    /// The upgrade tier, as <c>@2</c>, written only from the second tier up.
    /// </summary>
    /// <remarks>
    /// Lines for slots with a single upgrade do not show a tier, so the files that have none of
    /// these are not cluttered by it.
    /// </remarks>
    private static string Tier(OpenedCard card) => card.UpgradeTier > 1 ? "@" + card.UpgradeTier : string.Empty;

    private static string Counters(PityCounters counters)
    {
        if (counters.Keys.Count == 0)
        {
            return "(none)";
        }

        var parts = new List<string>();

        // PityCounters.Keys is sorted ordinally, so this is the same on every machine.
        for (var i = 0; i < counters.Keys.Count; i++)
        {
            parts.Add($"{counters.Keys[i]}={counters.MissesFor(counters.Keys[i])}");
        }

        return string.Join(" ", parts);
    }

    private static string Ownership(OpeningReplayRecord record)
    {
        if (record.Ownership.Count == 0)
        {
            return "(no collection reads)";
        }

        var parts = new List<string>();

        for (var i = 0; i < record.Ownership.Count; i++)
        {
            var pool = record.Ownership[i];
            var owned = new List<string>();

            for (var j = 0; j < pool.Owned.Count; j++)
            {
                owned.Add($"{pool.Owned[j].Card.Value}x{pool.Owned[j].Count}");
            }

            parts.Add($"{pool.PoolName}{{{string.Join(",", owned)}}}");
        }

        return string.Join(" ", parts);
    }

    private static string Pad(string value, int width) =>
        value.Length >= width ? value + " " : value + new string(' ', width - value.Length);
}
