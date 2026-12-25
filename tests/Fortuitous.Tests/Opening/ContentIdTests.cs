using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Randomness;

namespace Fortuitous.Tests.Opening;

/// <summary>
/// The content term of the determinism contract (ARCHITECTURE §5.1), recorded: a caller-supplied
/// id carried from <see cref="OpeningContext"/> onto <see cref="OpeningReplayRecord"/>.
/// </summary>
public class ContentIdTests
{
    private const ulong Seed = 42;

    [Fact]
    public void Without_an_id_the_record_says_nothing_about_content()
    {
        var result = PackOpener.Open(TestContent.Booster(TestContent.Catalogue()), OpeningContext.Empty, new Xoshiro256StarStar(Seed));

        Assert.Null(result.ReplayRecord!.ContentId);
    }

    [Fact]
    public void A_supplied_id_is_recorded_on_the_opening()
    {
        var context = OpeningContext.Empty.WithContentId("content-2026.12");

        var result = PackOpener.Open(TestContent.Booster(TestContent.Catalogue()), context, new Xoshiro256StarStar(Seed));

        Assert.Equal("content-2026.12", result.ReplayRecord!.ContentId);
        Assert.Contains("content-2026.12", result.ReplayRecord.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_id_is_recorded_but_never_read_by_selection()
    {
        // The id names the content; it is not content. Under the same content, the same seed must
        // give the same cards whatever the id says, or the id would itself become a fifth term.
        var pack = TestContent.Booster(TestContent.Catalogue());

        var without = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(Seed));
        var with = PackOpener.Open(pack, OpeningContext.Empty.WithContentId("v1"), new Xoshiro256StarStar(Seed));
        var other = PackOpener.Open(pack, OpeningContext.Empty.WithContentId("v2"), new Xoshiro256StarStar(Seed));

        Assert.Equal(Cards(without), Cards(with));
        Assert.Equal(Cards(without), Cards(other));
    }

    [Fact]
    public void Adding_an_id_keeps_the_rest_of_the_context_and_leaves_the_original_alone()
    {
        var collection = CardCollections.Owning(Id("charizard"));
        var counters = PityCounters.From((Key("mythic"), 3u));
        var original = new OpeningContext(collection, counters, DuplicateProtection.ExcludeOwned);

        var withId = original.WithContentId("v1");

        Assert.Same(collection, withId.Collection);
        Assert.Same(counters, withId.PityCounters);
        Assert.Same(original.DuplicateProtection, withId.DuplicateProtection);
        Assert.Equal("v1", withId.ContentId);
        Assert.Null(original.ContentId);
        Assert.Equal("v2", withId.WithContentId("v2").ContentId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_id_is_refused(string? contentId)
    {
        // A blank id would record a match that proves nothing. Omit the call instead.
        Assert.Throws<ArgumentException>(() => OpeningContext.Empty.WithContentId(contentId!));
    }

    private static string[] Cards(OpeningResult result) => result.Cards.Select(c => c.Card.Id.Value).ToArray();
}
