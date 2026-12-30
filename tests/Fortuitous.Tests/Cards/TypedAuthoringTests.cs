using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Cards;

/// <summary>
/// The typed authoring surface (ARCHITECTURE §13, 2026-12-25): a default-constructed value is
/// refused everywhere rather than read as "none", and a checked lookup names what is missing.
/// </summary>
public class TypedAuthoringTests
{
    private static readonly SetId Alpha = new("alpha");
    private static readonly VariantDescriptor Foil = new("foil");
    private static readonly Tag Chase = new("chase");

    private static class Tiers
    {
        public static readonly Rarity Common = new("common");
        public static readonly Rarity Rare = new("rare");
        public static readonly Rarity Mythic = new("mythic");
        public static readonly Rarity Promo = new("promo");
    }

    private static Catalogue Catalogue() => new CatalogueBuilder()
        .WithRarityLadder(Tiers.Common, Tiers.Rare, Tiers.Mythic)
        .AddSet(Alpha, "Alpha", set => set
            .AddCard(new CardId("a-common"), "Common", Tiers.Common)
            .AddCard(new CardId("a-common-foil"), "Common", Tiers.Common, Foil)
            .AddCard(new CardId("a-rare"), "Rare", Tiers.Rare, tags: new[] { Chase })
            .AddCard(new CardId("a-mythic"), "Mythic", Tiers.Mythic, previousIds: new[] { new CardId("a-old") })
            .AddCard(new CardId("a-promo"), "Promo", Tiers.Promo))
        .Build();

    [Fact]
    public void Every_axis_selects_by_typed_value()
    {
        var catalogue = Catalogue();
        var alpha = CardFilter.Any.FromSet(Alpha);

        Assert.Equal(new[] { "a-rare", "a-promo" }, Select(alpha.Rarity(Tiers.Rare, Tiers.Promo)));
        Assert.Equal(new[] { "a-rare", "a-mythic" }, Select(alpha.RarityAtLeast(Tiers.Rare)));
        Assert.Equal(new[] { "a-common", "a-common-foil", "a-rare" }, Select(alpha.RarityBetween(Tiers.Common, Tiers.Rare)));
        Assert.Equal(new[] { "a-common-foil" }, Select(alpha.Variant(Foil)));
        Assert.Equal(new[] { "a-rare" }, Select(alpha.Tagged(Chase)));

        string[] Select(CardFilter filter) => filter.SelectFrom(catalogue).Select(c => c.Id.Value).ToArray();
    }

    [Fact]
    public void A_default_value_is_refused_everywhere()
    {
        // A default struct is no value at all. Accepting one as RarityBetween's maximum would
        // widen "common to rare" into "common or better", and as a variant would silently mean
        // "base printings" — the opposite of naming one.
        Assert.Throws<ArgumentException>(() => new CatalogueBuilder().WithRarityLadder(Tiers.Common, default));
        Assert.Throws<ArgumentException>(() => new CatalogueBuilder().AddSet(default(SetId), "None", _ => { }));
        Assert.Throws<ArgumentException>(() => Author(set => set.AddCard(default(CardId), "One", Tiers.Common)));
        Assert.Throws<ArgumentException>(() => Author(set => set.AddCard(new CardId("a"), "One", default(Rarity))));
        Assert.Throws<ArgumentException>(() =>
            Author(set => set.AddCard(new CardId("a"), "One", Tiers.Common, tags: new[] { Chase, default })));
        Assert.Throws<ArgumentException>(() =>
            Author(set => set.AddCard(new CardId("a"), "One", Tiers.Common, variant: default(VariantDescriptor))));
        Assert.Throws<ArgumentException>(() =>
            Author(set => set.AddCard(new CardId("a"), "One", Tiers.Common, abstractCard: default(AbstractCardId))));
        Assert.Throws<ArgumentException>(() =>
            Author(set => set.AddCard(new CardId("a"), "One", Tiers.Common, previousIds: new[] { new CardId("b"), default })));

        Assert.Throws<ArgumentException>(() => CardFilter.Any.FromSet(default(SetId)));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Rarity(Tiers.Common, default));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Rarity(Array.Empty<Rarity>()));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.RarityAtLeast(default(Rarity)));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.RarityBetween(default, Tiers.Rare));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.RarityBetween(Tiers.Common, default));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Variant(default(VariantDescriptor)));
        Assert.Throws<ArgumentException>(() => CardFilter.Any.Tagged(default(Tag)));

        Assert.Throws<ArgumentException>(() => new PityRule(default, threshold: 8));
        Assert.Throws<ArgumentException>(() => PityCounters.From((default(PityCounterKey), 1u)));
        Assert.Throws<ArgumentException>(() => PityCounters.None.MissesFor(default));

        Assert.Throws<ArgumentException>(() => CardCollections.Owning(new CardId("a"), default));
        Assert.Throws<ArgumentException>(() =>
            CardCollections.FromCounts(new[] { new KeyValuePair<CardId, int>(default, 1) }));
        Assert.Throws<ArgumentException>(() => new RecordingCardCollection(default(CardId)));
        Assert.Throws<ArgumentException>(() => new RecordingCardCollection().Add(default));

        static CatalogueBuilder Author(Action<SetBuilder> configure) =>
            new CatalogueBuilder().AddSet(Alpha, "Alpha", configure);
    }

    [Fact]
    public void The_ladder_does_not_alias_the_callers_array()
    {
        var ascending = new[] { Tiers.Common, Tiers.Rare };
        var builder = new CatalogueBuilder().WithRarityLadder(ascending);

        ascending[1] = Tiers.Mythic;

        Assert.Equal(new[] { Tiers.Common, Tiers.Rare }, builder.Build().RarityLadder.Ranked);
    }

    [Fact]
    public void A_checked_lookup_returns_the_definition_and_follows_aliases()
    {
        var catalogue = Catalogue();

        Assert.Equal("Alpha", catalogue.GetSet(Alpha).Name);
        Assert.Equal("Rare", catalogue.GetCard(new CardId("a-rare")).Name);
        Assert.Equal("Mythic", catalogue.GetCard(new CardId("a-old")).Name);
        Assert.True(catalogue.TryGetSet(Alpha, out _));
        Assert.False(catalogue.TryGetSet(new SetId("beta"), out _));
    }

    [Fact]
    public void A_checked_lookup_names_what_is_missing()
    {
        var catalogue = Catalogue();

        Assert.Contains("'beta'", Assert.Throws<KeyNotFoundException>(() => { catalogue.GetSet(new SetId("beta")); }).Message);
        Assert.Contains("'a-rrae'", Assert.Throws<KeyNotFoundException>(() => { catalogue.GetCard(new CardId("a-rrae")); }).Message);
    }

    [Fact]
    public void Counter_keys_and_tags_compare_ordinally_and_reject_malformed_text()
    {
        Assert.Equal(new PityCounterKey("mythic"), new PityCounterKey("mythic"));
        Assert.NotEqual(new PityCounterKey("mythic"), new PityCounterKey("Mythic"));
        Assert.NotEqual(new Tag("chase"), new Tag("Chase"));

        Assert.Throws<ArgumentException>(() => { _ = new PityCounterKey(" mythic"); });
        Assert.Throws<ArgumentException>(() => { _ = new Tag(string.Empty); });
        Assert.Throws<ArgumentNullException>(() => { _ = new Tag(null!); });
    }

    [Fact]
    public void Owning_counts_a_repeated_id()
    {
        var rare = new CardId("a-rare");

        Assert.Equal(2, CardCollections.Owning(rare, rare).GetOwned(new[] { rare }).CountOf(rare));
    }
}
