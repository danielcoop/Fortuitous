using Fortuitous.Cards;
using Fortuitous.Packs;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests;

/// <summary>
/// Lets a test name a card in a word: <c>.AddCard("mewtwo", "Mewtwo", "mythic")</c>.
/// </summary>
/// <remarks>
/// <b>Test shorthand, and deliberately not something the library offers.</b> The shipped authoring
/// API takes typed values only (ARCHITECTURE §13, 2026-12-25), because in a game a repeated string
/// is a typo waiting to happen. A test is the opposite case: its three-card catalogue is used
/// once, a few lines away, and wrapping every name would bury what is being tested.
/// <para>
/// These are extension methods, so they can only fill a gap: the compiler prefers the library's own
/// method whenever one accepts the arguments. Each one constructs the typed value and calls the
/// real method, so no test exercises a path a consumer cannot reach.
/// </para>
/// </remarks>
internal static class StringAuthoring
{
    internal static CatalogueBuilder WithRarityLadder(this CatalogueBuilder builder, params string[] ascending) =>
        builder.WithRarityLadder(Array.ConvertAll(ascending, tier => new Rarity(tier)));

    internal static CatalogueBuilder AddSet(
        this CatalogueBuilder builder,
        string id,
        string name,
        Action<SetBuilder> configure) =>
        builder.AddSet(new SetId(id), name, configure);

    internal static SetBuilder AddCard(
        this SetBuilder builder,
        string id,
        string name,
        string rarity,
        string? variant = null,
        string? abstractCard = null,
        string[]? tags = null,
        string[]? previousIds = null) =>
        builder.AddCard(
            new CardId(id),
            name,
            new Rarity(rarity),
            variant is null ? null : new VariantDescriptor(variant),
            abstractCard is null ? null : new AbstractCardId(abstractCard),
            tags is null ? null : Array.ConvertAll(tags, tag => new Tag(tag)),
            previousIds is null ? null : Array.ConvertAll(previousIds, Id));

    internal static CardFilter FromSet(this CardFilter filter, string set) => filter.FromSet(new SetId(set));

    internal static CardFilter Rarity(this CardFilter filter, params string[] rarities) =>
        filter.Rarity(Array.ConvertAll(rarities, tier => new Rarity(tier)));

    internal static CardFilter RarityAtLeast(this CardFilter filter, string minimum) =>
        filter.RarityAtLeast(new Rarity(minimum));

    internal static CardFilter RarityBetween(this CardFilter filter, string minimum, string maximum) =>
        filter.RarityBetween(new Rarity(minimum), new Rarity(maximum));

    internal static CardFilter Variant(this CardFilter filter, params string[] variants) =>
        filter.Variant(Array.ConvertAll(variants, variant => new VariantDescriptor(variant)));

    internal static CardFilter Tagged(this CardFilter filter, params string[] tags) =>
        filter.Tagged(Array.ConvertAll(tags, tag => new Tag(tag)));

    internal static CardPoolBuilder Add(this CardPoolBuilder builder, string cardId, uint weight = 1) =>
        builder.Add(new CardId(cardId), weight);

    internal static CardPoolBuilder Add(this CardPoolBuilder builder, string cardId, Odds odds) =>
        builder.Add(new CardId(cardId), odds);

    internal static CardPool Pool(
        this PackDefinitionBuilder builder,
        string name,
        params (string CardId, uint Weight)[] entries) =>
        builder.Pool(name, Array.ConvertAll(entries, entry => (new CardId(entry.CardId), entry.Weight)));

    internal static RecordingCardCollection Add(
        this RecordingCardCollection collection,
        string cardId,
        int count = 1) =>
        collection.Add(new CardId(cardId), count);

    /// <summary>A card id from its text.</summary>
    internal static CardId Id(string id) => new(id);

    /// <summary>A pity counter key from its text.</summary>
    internal static PityCounterKey Key(string key) => new(key);
}
