using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Duplicate protection (ARCHITECTURE §4.2) and the bulk collection read it depends on (§6).
/// </summary>
public class DuplicateProtectionTests
{
    [Fact]
    public void Excluding_owned_cards_yields_something_new()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"), Id("charmander"));

        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        // AlwaysLowest would take the first entry, bulbasaur, from the authored pool. With the
        // two owned commons removed, squirtle is the only candidate left.
        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        Assert.Equal("squirtle", result.Cards[0].Card.Id.Value);
        OpeningResultAssert.DuplicateProtection(result, 0, DuplicateProtectionOutcome.Applied);
        OpeningResultAssert.NoDuplicatesOf(result, Id("bulbasaur"), Id("charmander"));
    }

    [Fact]
    public void Owning_nothing_leaves_the_authored_pool_alone()
    {
        var pack = SingleCommonSlot();
        var context = new OpeningContext(CardCollections.Empty, duplicateProtection: DuplicateProtection.ExcludeOwned);

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        Assert.Equal("bulbasaur", result.Cards[0].Card.Id.Value);
        OpeningResultAssert.DuplicateProtection(result, 0, DuplicateProtectionOutcome.NotApplied);
    }

    [Fact]
    public void Owning_everything_is_reported_rather_than_thrown()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"), Id("charmander"), Id("squirtle"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        // Nothing new exists to give, so the slot draws normally and says so. Failing here
        // would make a complete collection unable to open a pack.
        Assert.Equal("bulbasaur", result.Cards[0].Card.Id.Value);
        OpeningResultAssert.DuplicateProtection(result, 0, DuplicateProtectionOutcome.Exhausted);
    }

    [Fact]
    public void Preferring_new_cards_reweights_without_excluding()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.PreferNew(4));

        // Weights become 1 (owned) + 4 + 4 = 9. Roll 0 still reaches the owned card, so a
        // duplicate remains possible — a nudge, not a guarantee.
        var owned = PackOpener.Open(pack, context, new ScriptedRandomSource(0));
        Assert.Equal("bulbasaur", owned.Cards[0].Card.Id.Value);
        OpeningResultAssert.DuplicateProtection(owned, 0, DuplicateProtectionOutcome.Applied);

        var newCard = PackOpener.Open(pack, context, new ScriptedRandomSource(1));
        Assert.Equal("charmander", newCard.Cards[0].Card.Id.Value);
    }

    [Fact]
    public void Preferring_new_cards_shifts_the_distribution_the_authored_amount()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.PreferNew(4));

        var counts = OpeningResultAssert.CountByCardId(
            Enumerable.Range(0, 9000).Select(seed =>
                PackOpener.Open(pack, context, new Xoshiro256StarStar((ulong)seed))));

        // 1 : 4 : 4 out of 9, so roughly 1000 owned against 4000 each for the unowned pair.
        Assert.InRange(counts[Id("bulbasaur")], 800, 1200);
        Assert.InRange(counts[Id("charmander")], 3700, 4300);
        Assert.InRange(counts[Id("squirtle")], 3700, 4300);
    }

    [Fact]
    public void A_factor_that_changes_nothing_is_rejected()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => DuplicateProtection.PreferNew(1));

        Assert.Contains("DuplicateProtection.None", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Protection_applies_to_the_upgrade_pool_too()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Chase");
        var scope = CardFilter.Any.FromSet(TestContent.SetId);
        var rares = builder.Pool("rare", scope.Rarity("rare"));
        var mythics = builder.Pool("mythic", scope.Rarity("rare", "mythic"));

        var pack = builder.AddSlot("rare", rares, new SlotUpgrade(1, 8, mythics)).Build();

        var collection = new RecordingCardCollection(Id("charizard"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        // AlwaysLowest fires the upgrade and would take the upgrade pool's first entry, which
        // is the owned charizard.
        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        OpeningResultAssert.Upgraded(result, 0);
        Assert.Equal("blastoise", result.Cards[0].Card.Id.Value);
    }

    [Fact]
    public void Provenance_names_the_authored_pool_not_the_reshaped_one()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        var result = PackOpener.Open(pack, context, RandomSources.AlwaysLowest);

        OpeningResultAssert.Provenance(result, 0, slotName: "common", poolName: "common");
    }

    [Fact]
    public void The_collection_is_asked_once_per_pool_not_once_per_card()
    {
        var catalogue = TestContent.Catalogue();
        var pack = TestContent.Booster(catalogue);
        var collection = new RecordingCardCollection(Id("bulbasaur"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

        // Five slots over three distinct pools — commons (used three times), uncommons, rares.
        // The bulk shape of §6 is what keeps this from being an N+1 inside the selection loop.
        Assert.Equal(3, collection.Calls);
        Assert.Equal(new[] { 3, 2, 2 }, collection.BatchSizes);
    }

    [Fact]
    public void An_unused_upgrade_pool_is_never_asked_about()
    {
        var pack = TestContent.Booster(TestContent.Catalogue());
        var collection = new RecordingCardCollection(Id("mewtwo"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        // AlwaysHighest never fires the 1-in-8 upgrade, so the mythic pool is never drawn from.
        PackOpener.Open(pack, context, RandomSources.AlwaysHighest);

        Assert.Equal(3, collection.Calls);
    }

    [Fact]
    public void No_policy_means_the_collection_is_never_read()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"));

        PackOpener.Open(pack, new OpeningContext(collection), RandomSources.AlwaysLowest);

        Assert.Equal(0, collection.Calls);
    }

    [Fact]
    public void A_policy_without_a_collection_is_rejected_rather_than_silently_inert()
    {
        var error = Assert.Throws<ArgumentException>(
            () => new OpeningContext(duplicateProtection: DuplicateProtection.ExcludeOwned));

        Assert.Contains("CardCollections.Empty", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Protection_consumes_no_extra_draws()
    {
        var pack = SingleCommonSlot();
        var collection = new RecordingCardCollection(Id("bulbasaur"));
        var context = new OpeningContext(collection, duplicateProtection: DuplicateProtection.ExcludeOwned);

        // The pool is reshaped before the single selection roll; there is no reject-and-redraw.
        var script = new ScriptedRandomSource(1);
        var result = PackOpener.Open(pack, context, script);

        Assert.Equal(1, script.Consumed);
        Assert.Equal("squirtle", result.Cards[0].Card.Id.Value);
    }

    [Fact]
    public void The_same_seed_under_a_different_collection_is_a_different_opening()
    {
        var pack = SingleCommonSlot();
        var protection = DuplicateProtection.ExcludeOwned;

        var fresh = PackOpener.Open(
            pack,
            new OpeningContext(CardCollections.Empty, duplicateProtection: protection),
            new Xoshiro256StarStar(seed: 5));

        var partial = PackOpener.Open(
            pack,
            new OpeningContext(CardCollections.Owning(Id("bulbasaur")), duplicateProtection: protection),
            new Xoshiro256StarStar(seed: 5));

        // The context is an input to the pure function, so replaying an opening means replaying
        // the collection alongside the seed.
        Assert.NotEqual("bulbasaur", partial.Cards[0].Card.Id.Value);
        Assert.Equal(3, fresh.Pack.Slots[0].Pool.Entries.Count);
    }

    private static PackDefinition SingleCommonSlot()
    {
        var catalogue = TestContent.Catalogue();
        var builder = new PackDefinitionBuilder(catalogue, "Commons");
        var commons = builder.Pool("common", CardFilter.Any.FromSet(TestContent.SetId).Rarity("common"));

        return builder.AddSlot("common", commons).Build();
    }
}
