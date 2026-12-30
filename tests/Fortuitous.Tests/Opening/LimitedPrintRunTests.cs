using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// Duplicate protection and print runs (ARCHITECTURE §4.2): owning #47 does not make #48 a repeat.
/// </summary>
public class LimitedPrintRunTests
{
    /// <summary>One slot over three cards in this order: two ordinary, then the one under test.</summary>
    private static PackDefinition Pack(PrintRun? run)
    {
        var tier = new Rarity("rare");
        var catalogue = new CatalogueBuilder()
            .WithRarityLadder(tier)
            .AddSet(new SetId("alpha"), "Alpha", set =>
            {
                set.AddCard(Id("moth"), "Moth", tier).AddCard(Id("vole"), "Vole", tier);

                if (run is { } value)
                {
                    set.AddCard(Id("pyre"), "Pyre", tier, value);
                }
                else
                {
                    set.AddCard(Id("pyre"), "Pyre", tier);
                }
            })
            .Build();

        var builder = new PackDefinitionBuilder(catalogue, "Pack");
        return builder.AddSlot("rare", builder.Pool("rares", CardFilter.Any)).Build();
    }

    public static TheoryData<PrintRun?> OrdinaryDuplicates => new() { null, PrintRun.Unlimited };

    [Theory]
    [MemberData(nameof(OrdinaryDuplicates))]
    public void Without_a_limit_an_owned_card_is_a_duplicate(PrintRun? run)
    {
        var result = Open(Pack(run), DuplicateProtection.ExcludeOwned, RandomSources.AlwaysHighest, "pyre");

        Assert.Equal("vole", result.Card.Id.Value);
        Assert.Equal(DuplicateProtectionOutcome.Applied, result.DuplicateProtection);
    }

    [Fact]
    public void An_owned_limited_card_stays_in_the_pool()
    {
        var pack = Pack(PrintRun.Limited(500));

        // The owned moth leaves; the owned pyre stays beside the new vole, so two rolls, not one.
        Assert.Equal("vole", Open(pack, DuplicateProtection.ExcludeOwned, new ScriptedRandomSource(0), "moth", "pyre").Card.Id.Value);
        Assert.Equal("pyre", Open(pack, DuplicateProtection.ExcludeOwned, new ScriptedRandomSource(1), "moth", "pyre").Card.Id.Value);
    }

    [Fact]
    public void Preferring_new_cards_counts_an_owned_limited_card_as_new()
    {
        var pack = Pack(PrintRun.Limited(500));
        var policy = DuplicateProtection.PreferNew(4);

        // Weights 1 + 4 + 4: the roll of 5 is the first that reaches the pyre, 8 the last.
        Assert.Equal("vole", Open(pack, policy, new ScriptedRandomSource(4), "moth", "pyre").Card.Id.Value);
        Assert.Equal("pyre", Open(pack, policy, new ScriptedRandomSource(5), "moth", "pyre").Card.Id.Value);
        Assert.Equal("pyre", Open(pack, policy, new ScriptedRandomSource(8), "moth", "pyre").Card.Id.Value);
    }

    [Fact]
    public void Owning_only_the_limited_card_leaves_nothing_to_protect_against()
    {
        var result = Open(Pack(PrintRun.Limited(500)), DuplicateProtection.ExcludeOwned, RandomSources.AlwaysHighest, "pyre");

        Assert.Equal("pyre", result.Card.Id.Value);
        Assert.Equal(DuplicateProtectionOutcome.NotApplied, result.DuplicateProtection);
    }

    /// <remarks>
    /// The case that matters to a real product. If the limited card alone survived, finishing the
    /// ordinary cards would turn every later pack into a guaranteed one-of-500.
    /// </remarks>
    [Fact]
    public void Finishing_the_collection_does_not_hand_out_the_limited_card_every_time()
    {
        var pack = Pack(PrintRun.Limited(500));

        foreach (var policy in new[] { DuplicateProtection.ExcludeOwned, DuplicateProtection.PreferNew(4) })
        {
            for (ulong roll = 0; roll < 3; roll++)
            {
                var result = Open(pack, policy, new ScriptedRandomSource(roll), "moth", "vole", "pyre");

                Assert.Equal(new[] { "moth", "vole", "pyre" }[roll], result.Card.Id.Value);
                Assert.Equal(DuplicateProtectionOutcome.Exhausted, result.DuplicateProtection);
            }
        }
    }

    [Fact]
    public void Declaring_a_run_changes_nothing_for_a_player_who_owns_nothing()
    {
        for (ulong seed = 0; seed < 50; seed++)
        {
            Assert.Equal(
                Open(Pack(null), DuplicateProtection.ExcludeOwned, new Xoshiro256StarStar(seed)).Card.Id,
                Open(Pack(PrintRun.Limited(1)), DuplicateProtection.ExcludeOwned, new Xoshiro256StarStar(seed)).Card.Id);
        }
    }

    private static OpenedCard Open(PackDefinition pack, DuplicateProtection policy, IRandomSource random, params string[] owned)
    {
        var collection = CardCollections.Owning(Array.ConvertAll(owned, Id));
        return PackOpener.Open(pack, new OpeningContext(collection, duplicateProtection: policy), random).Cards[0];
    }
}
