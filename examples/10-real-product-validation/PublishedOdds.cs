namespace Fortuitous.Examples.RealProduct;

/// <summary>
/// The figures this simulation is checked against, and where each came from.
/// </summary>
/// <remarks>
/// Every number here is published by somebody other than this repository. That is the whole
/// point of M5: a simulation compared against numbers the simulation's own author chose proves
/// only that the author is self-consistent.
/// <para>
/// Each entry records its source and how firm it is, because they are not equally firm — one is
/// from Wizards directly, one is widely reported but not official, and one is a stated
/// assumption standing in for something nobody publishes at all. Mixing those together without
/// saying so would make the whole comparison worthless.
/// </para>
/// </remarks>
internal static class PublishedOdds
{
    internal const string CollectingArticle =
        "https://magic.wizards.com/en/news/feature/collecting-bloomburrow";

    /// <summary>
    /// A Bloomburrow Play Booster replaces a common with a card from The List 1.5% of the time.
    /// </summary>
    /// <remarks>Official — "Collecting Bloomburrow", Wizards of the Coast.</remarks>
    internal const double ListSlotRate = 0.015;

    /// <summary>
    /// The rare slot is a mythic roughly one time in seven.
    /// </summary>
    /// <remarks>
    /// <b>Widely reported, not official.</b> The Collecting article does not state a mythic
    /// rate; the 1-in-7 figure comes from secondary coverage of Play Boosters. It is treated as
    /// a target here, but a mismatch would be evidence about the figure as much as about the
    /// model.
    /// </remarks>
    internal const double MythicRate = 1.0 / 7.0;

    /// <summary>
    /// Seasonal basic land distribution: the share of all packs whose land is from each season,
    /// and the share that are foil.
    /// </summary>
    /// <remarks>
    /// Official, and unusually precise — "Spring 40% (32% non-foil, 8% foil), Summer 30% (24%,
    /// 6%), Autumn 20% (16%, 4%), Winter 10% (8%, 2%)". Precise enough that a modelling error
    /// would show up immediately, which makes it the most valuable check available.
    /// </remarks>
    internal static readonly (string Season, double Total, double Foil)[] Seasons =
    {
        ("spring", 0.40, 0.08),
        ("summer", 0.30, 0.06),
        ("autumn", 0.20, 0.04),
        ("winter", 0.10, 0.02),
    };

    /// <summary>The foil wildcard slot always yields a traditional foil.</summary>
    /// <remarks>
    /// Official — "1 Traditional foil of any rarity". Note what the claim is <i>about</i>: the
    /// slot, not the pack. A pack also carries a foil basic land 20% of the time, so foil
    /// printings per pack averages about 1.2. Checking the pack total against this figure was
    /// the first thing this simulation got wrong, and the mistake was in the check rather than
    /// in the model.
    /// </remarks>
    internal const double FoilSlotRate = 1.0;

    /// <summary>
    /// The published spread of rares-or-better per pack: 58% one, 37% two, 4% three, under 1%
    /// four.
    /// </summary>
    /// <remarks>
    /// <b>Assumption-dependent, and the interesting one.</b> This is a real published figure,
    /// but reproducing it needs the rarity distribution of the two wildcard slots — which
    /// Wizards does not publish anywhere. The simulation therefore cannot validate against it;
    /// it can only report what the model predicts under a stated assumption, and how far that
    /// lands from the published spread. The gap measures the assumption, not the engine.
    /// </remarks>
    internal static readonly double[] RaresPerPack = { 0.58, 0.37, 0.04, 0.005 };

    /// <summary>The average implied by <see cref="RaresPerPack"/>.</summary>
    internal const double AverageRaresPerPack = 1.48;

    /// <summary>
    /// A real booster does not contain the same common twice.
    /// </summary>
    /// <remarks>
    /// Not a published percentage but a well-established property of MTG collation: commons come
    /// off a print sheet that cannot deal the same card twice into one pack. Duplicates occur
    /// only as manufacturing errors. Slots in Fortuitous are independent by design
    /// (ARCHITECTURE §4.1), so the simulation will produce them — and the rate at which it does
    /// is the size of the divergence.
    /// </remarks>
    internal const double DuplicateCommonRate = 0.0;
}
