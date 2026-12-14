using Fortuitous.Cards;

namespace Fortuitous.Tests.Cards;

/// <summary>
/// The catalogue-declared rarity ladder and its treatment of off-ladder tiers
/// (ARCHITECTURE §2.5).
/// </summary>
public class RarityLadderTests
{
    private static readonly RarityLadder Ladder = new RarityLadder(new[]
    {
        new Rarity("common"),
        new Rarity("uncommon"),
        new Rarity("rare"),
        new Rarity("mythic"),
    });

    [Fact]
    public void Ranked_tiers_compare_along_the_ladder()
    {
        Assert.True(Ladder.IsAtLeast(new Rarity("mythic"), new Rarity("rare")));
        Assert.True(Ladder.IsAtLeast(new Rarity("rare"), new Rarity("rare")));
        Assert.False(Ladder.IsAtLeast(new Rarity("uncommon"), new Rarity("rare")));
    }

    [Fact]
    public void Ranks_follow_declaration_order()
    {
        Assert.True(Ladder.TryGetRank(new Rarity("common"), out var common));
        Assert.True(Ladder.TryGetRank(new Rarity("mythic"), out var mythic));
        Assert.Equal(0, common);
        Assert.Equal(3, mythic);
    }

    [Fact]
    public void An_off_ladder_tier_is_unranked()
    {
        Assert.False(Ladder.IsRanked(new Rarity("promo")));
        Assert.False(Ladder.TryGetRank(new Rarity("promo"), out _));
    }

    [Fact]
    public void An_unranked_tier_never_satisfies_a_comparison_filter()
    {
        // The deliberately conservative rule: a promo can never leak into a slot that did not
        // name it explicitly. The accepted cost is that "anything good" silently excludes it.
        Assert.False(Ladder.IsAtLeast(new Rarity("promo"), new Rarity("common")));
        Assert.False(Ladder.IsAtLeast(new Rarity("promo"), new Rarity("mythic")));

        // ...and it is equally excluded when used as the floor.
        Assert.False(Ladder.IsAtLeast(new Rarity("mythic"), new Rarity("promo")));
    }

    [Fact]
    public void An_empty_ladder_leaves_every_tier_unranked()
    {
        Assert.False(RarityLadder.Empty.IsRanked(new Rarity("common")));
        Assert.False(RarityLadder.Empty.IsAtLeast(new Rarity("mythic"), new Rarity("common")));
    }

    [Fact]
    public void A_duplicated_tier_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new RarityLadder(new[]
        {
            new Rarity("common"),
            new Rarity("common"),
        }));
    }

    [Fact]
    public void The_catalogue_exposes_its_declared_ladder()
    {
        var catalogue = TestContent.Catalogue();

        Assert.Equal(
            new[] { "common", "uncommon", "rare", "mythic" },
            catalogue.RarityLadder.Ranked.Select(r => r.Value));
    }
}
