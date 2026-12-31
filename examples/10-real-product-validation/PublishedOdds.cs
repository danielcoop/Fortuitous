namespace Fortuitous.Examples.RealProduct;

/// <summary>
/// The figures this simulation is checked against, and where each came from.
/// </summary>
/// <remarks>
/// None of these numbers comes from this repository, so the comparison is independent.
/// <para>
/// Each entry gives its source and how reliable it is. Some come from Wizards directly, one is
/// widely reported but not official, and one depends on an assumption about something nobody
/// publishes.
/// </para>
/// </remarks>
internal static class PublishedOdds
{
    internal const string CollectingArticle =
        "https://magic.wizards.com/en/news/feature/collecting-bloomburrow";

    /// <summary>
    /// A Bloomburrow Play Booster replaces a common with a card from The List 1.5% of the time.
    /// </summary>
    /// <remarks>Official: "Collecting Bloomburrow", Wizards of the Coast.</remarks>
    internal const double ListSlotRate = 0.015;

    /// <summary>
    /// The rare slot is a mythic roughly one time in seven.
    /// </summary>
    /// <remarks>
    /// <b>Widely reported, not official.</b> The Collecting article does not state a mythic rate;
    /// the 1-in-7 figure comes from secondary coverage of Play Boosters. It is a target here, but
    /// if it did not match, the figure could be wrong as easily as the model.
    /// </remarks>
    internal const double MythicRate = 1.0 / 7.0;

    /// <summary>
    /// Seasonal basic land distribution: the share of all packs whose land is from each season, and
    /// the share that are foil.
    /// </summary>
    /// <remarks>
    /// Official: "Spring 40% (32% non-foil, 8% foil), Summer 30% (24%, 6%), Autumn 20% (16%, 4%),
    /// Winter 10% (8%, 2%)". These figures are precise enough to show a modelling error at once,
    /// which makes this the most useful check here.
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
    /// Official: "1 Traditional foil of any rarity". The claim is about the <i>slot</i>, not the
    /// pack. A pack also has a foil basic land 20% of the time, so it averages about 1.2 foils, and
    /// the pack total must not be checked against this figure.
    /// </remarks>
    internal const double FoilSlotRate = 1.0;

    /// <summary>
    /// The published spread of rares-or-better per pack: 58% one, 37% two, 4% three, under 1% four.
    /// </summary>
    /// <remarks>
    /// <b>Depends on an assumption.</b> The figure is published, but reproducing it needs the
    /// rarity distribution of the two wildcard slots, which Wizards does not publish. The
    /// simulation can only report what the model predicts under a stated assumption. The gap
    /// measures the assumption, not the engine.
    /// </remarks>
    internal static readonly double[] RaresPerPack = { 0.58, 0.37, 0.04, 0.005 };

    /// <summary>The average implied by <see cref="RaresPerPack"/>.</summary>
    internal const double AverageRaresPerPack = 1.48;

    /// <summary>
    /// A real booster does not contain the same common twice.
    /// </summary>
    /// <remarks>
    /// This is not a published percentage, but a well-known property of how boosters are printed:
    /// commons come off a print sheet that cannot deal the same card twice into one pack, except
    /// through a manufacturing error. The common pool here draws without replacement (ARCHITECTURE
    /// §4.1), so the simulation should produce none.
    /// </remarks>
    internal const double DuplicateCommonRate = 0.0;
}
