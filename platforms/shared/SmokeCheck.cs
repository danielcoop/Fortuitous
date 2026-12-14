using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fortuitous.Json;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

namespace FortuitousSmoke
{
    /// <summary>One check's outcome, printed on the device and asserted on the desktop.</summary>
    public sealed class SmokeResult
    {
        public SmokeResult(string name, bool passed, string detail)
        {
            Name = name;
            Passed = passed;
            Detail = detail;
        }

        public string Name { get; }

        public bool Passed { get; }

        public string Detail { get; }

        public override string ToString() => $"[{(Passed ? "pass" : "FAIL")}] {Name}: {Detail}";
    }

    /// <summary>
    /// The device-build exercise of docs/PLATFORMS.md: load content, open packs, read provenance,
    /// write the content back out. No engine API, so the same compiled check runs inside Unity
    /// and Godot on a device and in <c>Fortuitous.Tests</c> on the desktop.
    /// </summary>
    /// <remarks>
    /// The expected values are not invented here. <see cref="ExpectedCards"/> are the cards
    /// <c>booster-fresh.golden.txt</c> pins for seeds 0–7, and <see cref="ReferenceDraws"/> the
    /// independently computed xoshiro256** sequence <c>DeterminismTests</c> pins. The desktop
    /// test checks both against those files, so when this passes on a device, the device has
    /// produced the desktop's exact openings — the determinism contract, across platforms.
    /// <para>
    /// Every check catches its own exception and reports it. On an AOT build the failure worth
    /// finding is a missing-metadata exception from serialization, and it needs to be read, not
    /// to crash the app before the screen shows anything.
    /// </para>
    /// </remarks>
    public static class SmokeCheck
    {
        public const string PackName = "Alpha Booster";

        /// <summary>The first four raw draws of <c>new Xoshiro256StarStar(0)</c>.</summary>
        public static readonly ulong[] ReferenceDraws =
        {
            11091344671253066420UL, 13793997310169335082UL, 1900383378846508768UL, 7684712102626143532UL,
        };

        /// <summary>Cards per seed, 0 to 7, under an empty context — from booster-fresh.golden.txt.</summary>
        public static readonly string[][] ExpectedCards =
        {
            new[] { "alpha-c1", "alpha-c3", "alpha-c1", "alpha-u1", "alpha-r1" },
            new[] { "alpha-c2", "alpha-c3", "alpha-c1", "alpha-u2", "alpha-r1" },
            new[] { "alpha-c4", "alpha-c3", "alpha-c2", "alpha-u2", "alpha-r1" },
            new[] { "alpha-c1", "alpha-c3", "alpha-c2", "alpha-u1", "alpha-r2" },
            new[] { "alpha-c4", "alpha-c1", "alpha-c3", "alpha-u1", "alpha-r1" },
            new[] { "alpha-c2", "alpha-c1", "alpha-c3", "alpha-u2", "alpha-r2" },
            new[] { "alpha-c2", "alpha-c4", "alpha-c1", "alpha-u2", "alpha-r2" },
            new[] { "alpha-c3", "alpha-c3", "alpha-c3", "alpha-u1", "alpha-m1" },
        };

        /// <summary>The content document embedded in this assembly: the golden content, as JSON.</summary>
        public static string EmbeddedContent()
        {
            using var stream = typeof(SmokeCheck).Assembly.GetManifestResourceStream("FortuitousSmoke.alpha.json")
                ?? throw new InvalidOperationException("The embedded content document is missing.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <summary>Runs every check against the embedded content.</summary>
        public static IReadOnlyList<SmokeResult> Run() => Run(EmbeddedContent());

        /// <summary>Runs every check against <paramref name="contentJson"/>.</summary>
        public static IReadOnlyList<SmokeResult> Run(string contentJson)
        {
            var results = new List<SmokeResult>();
            LoadedContent? loaded = null;
            PackDefinition? pack = null;

            results.Add(Check("prng matches the reference sequence", () =>
            {
                var random = new Xoshiro256StarStar(0);
                var drawn = ReferenceDraws.Select(_ => random.Next()).ToArray();
                return (drawn.SequenceEqual(ReferenceDraws), string.Join(" ", drawn));
            }));

            results.Add(Check("content loads through the source-generated serializer", () =>
            {
                loaded = JsonContent.Read(contentJson);
                var found = loaded.TryGetPack(PackName, out var p);
                pack = p;
                return (found, $"{loaded.Catalogue.Cards.Count} cards, {loaded.Packs.Count} pack(s)");
            }));

            if (pack is null)
            {
                results.Add(new SmokeResult("remaining checks", false, "skipped: content did not load"));
                return results;
            }

            results.Add(Check("openings match the desktop golden file, seeds 0-7", () =>
            {
                var mismatches = Mismatches(pack);
                return (mismatches.Count == 0, mismatches.Count == 0 ? "8 of 8 identical" : string.Join("; ", mismatches));
            }));

            results.Add(Check("provenance reads back", () =>
            {
                var chase = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(7)).Cards[4];
                var ok = chase.SlotName == "rare" && chase.PoolName == "alpha:chase" && chase.UpgradeSource == UpgradeSource.Roll;
                return (ok, $"seed 7 card 4: {chase.Card.Id} slot={chase.SlotName} pool={chase.PoolName} upgrade={chase.UpgradeSource}");
            }));

            results.Add(Check("content writes out and reloads to the same openings", () =>
            {
                var written = JsonContent.Write(loaded!);
                var reloaded = JsonContent.Read(written);
                reloaded.TryGetPack(PackName, out var again);
                var mismatches = again is null ? new List<string> { "pack missing after reload" } : Mismatches(again);
                return (mismatches.Count == 0, $"{written.Length} chars written; {(mismatches.Count == 0 ? "8 of 8 identical" : string.Join("; ", mismatches))}");
            }));

            results.Add(Check("seed source hands out seeds that replay", () =>
            {
                var seeds = new SeedSource();
                var seed = seeds.Next();
                var context = OpeningContext.Empty.WithContentId("alpha-smoke");
                var first = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));
                var replay = PackOpener.Open(pack, context, new Xoshiro256StarStar(seed));
                var ok = seed != seeds.Next()
                         && Ids(first).SequenceEqual(Ids(replay))
                         && first.ReplayRecord?.ContentId == "alpha-smoke";
                return (ok, $"replayed {string.Join(" ", Ids(first))}; content id {first.ReplayRecord?.ContentId}");
            }));

            return results;
        }

        private static List<string> Mismatches(PackDefinition pack)
        {
            var mismatches = new List<string>();

            for (var seed = 0; seed < ExpectedCards.Length; seed++)
            {
                var actual = Ids(PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar((ulong)seed)));
                if (!actual.SequenceEqual(ExpectedCards[seed]))
                {
                    mismatches.Add($"seed {seed}: {string.Join(" ", actual)}");
                }
            }

            return mismatches;
        }

        private static string[] Ids(OpeningResult result) => result.Cards.Select(c => c.Card.Id.Value).ToArray();

        /// <summary>The whole run as text: a verdict line, then one line per check.</summary>
        public static string Report(IReadOnlyList<SmokeResult> results) =>
            $"Fortuitous smoke test: {(results.All(r => r.Passed) ? "PASS" : "FAIL")}\n" +
            string.Join("\n", results.Select(r => r.ToString()));

        private static SmokeResult Check(string name, Func<(bool Passed, string Detail)> check)
        {
            try
            {
                var (passed, detail) = check();
                return new SmokeResult(name, passed, detail);
            }
            catch (Exception error)
            {
                return new SmokeResult(name, false, $"{error.GetType().FullName}: {error.Message}");
            }
        }
    }
}
