using System.Reflection;
using Fortuitous.Cards;
using Fortuitous.Generators;
using Fortuitous.Json;
using Fortuitous.Packs;

namespace Fortuitous.Tests.Generators;

[FortuitousContent("alpha.json")]
internal static partial class AlphaContent
{
}

[FortuitousContent("10-real-product-validation/bloomburrow.json")]
internal static partial class BloomburrowContent
{
}

/// <summary>
/// The constants generated for the repository's own documents are exactly what loading those
/// documents produces.
/// </summary>
/// <remarks>
/// This is the check that keeps the generator and the loader together. They read the same file
/// separately, and one rule — how a generated variant's id is derived — exists in both. A constant
/// the catalogue has never heard of, or a card with no constant, fails here.
/// </remarks>
public class GeneratedConstantsTests
{
    public static TheoryData<string, string, string> Documents => new()
    {
        { nameof(AlphaContent), "tests", "Fortuitous.Tests/Generators/alpha.json" },
        { nameof(BloomburrowContent), "examples", "10-real-product-validation/bloomburrow.json" },
    };

    [Theory]
    [MemberData(nameof(Documents))]
    public void Every_name_the_loader_loads_has_a_constant_and_nothing_else_does(
        string className,
        string folder,
        string file)
    {
        var content = JsonContent.Read(File.ReadAllText(
            RepositoryPath.Of([folder, .. file.Split('/')])));
        var cards = content.Catalogue.Cards;
        var generated = typeof(GeneratedConstantsTests).Assembly.GetType(typeof(AlphaContent).Namespace + "." + className)!;

        Same(cards.Select(card => card.Id), "Cards");
        Same(content.Catalogue.Sets.Select(set => set.Id), "Sets");
        Same(cards.Select(card => card.Rarity).Concat(content.Catalogue.RarityLadder.Ranked), "Rarities");
        Same(cards.Where(card => card.Variant.HasValue).Select(card => card.Variant!.Value), "Variants");
        Same(cards.SelectMany(card => card.Tags), "Tags");
        Same(content.Packs.SelectMany(pack => pack.PityCounterKeys), "PityCounters");
        Same(content.Packs.Select(pack => pack.Name), "Packs");

        void Same<T>(IEnumerable<T> loaded, string group)
        {
            var constants = generated.GetNestedType(group)?
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => field.GetValue(null)!.ToString()!) ?? [];

            Assert.Equal(
                loaded.Select(value => value!.ToString()!).Distinct().Order(StringComparer.Ordinal),
                constants.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void A_pack_authored_with_generated_constants_builds()
    {
        var catalogue = JsonContent.Read(File.ReadAllText(RepositoryPath.Of("tests", "Fortuitous.Tests", "Generators", "alpha.json"))).Catalogue;
        var alpha = CardFilter.Any.FromSet(AlphaContent.Sets.Alpha);

        var chase = new CardPoolBuilder(catalogue, "chase")
            .Add(AlphaContent.Cards.AlphaM1, Odds.OneIn(4))
            .Rest(alpha.RarityAtLeast(AlphaContent.Rarities.Rare))
            .Build();

        Assert.Equal(3, chase.Entries.Count);
        Assert.Equal("Pyre, the Unspent", catalogue.GetCard(AlphaContent.Cards.AlphaM1).Name);
    }
}
