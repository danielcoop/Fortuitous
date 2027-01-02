using Fortuitous.Cards;
using Fortuitous.Json;

namespace Fortuitous.Tests.Json;

/// <summary>
/// The content manifest (ARCHITECTURE §7.2): which edits to a game's cards would damage collections
/// saved before them, and which are reported only so that somebody looks.
/// </summary>
public sealed class ContentManifestTests
{
    private static readonly Card Moth = new("moth", "Moth");
    private static readonly Card Newt = new("newt", "Newt");
    private static readonly Card Ignis = new("ignis", "Ignis");
    private static readonly Card Foil = new("ignis-foil", "Ignis", Variant: "foil");

    private static readonly ContentManifest Released = ContentManifest.Create(Content(Moth, Newt, Ignis, Foil));

    [Fact]
    public void Ordinary_edits_are_not_reported()
    {
        // Moved, added to, and with a different rarity.
        var next = Content(Foil, Ignis, new Card("vole", "Vole"), Newt, Moth with { Rarity = "rare" });

        Assert.Empty(Released.Compare(next));
    }

    [Fact]
    public void A_new_id_for_an_old_card_is_lost_and_the_new_one_is_suggested()
    {
        var problem = Assert.Single(Released.Compare(Content(Moth, Newt, Ignis with { Id = "ignis-2" }, Foil)));

        Assert.Equal((ManifestProblemKind.LostId, true, "ignis"), Summary(problem));
        Assert.Equal(new[] { Id("ignis-2") }, problem.LikelyMatches);
        Assert.Contains("add 'ignis' to that card's previous ids", problem.Message);
    }

    [Fact]
    public void A_new_id_that_lists_the_old_one_is_not_reported()
    {
        Assert.Empty(Released.Compare(Content(Moth, Newt, Ignis with { Id = "ignis-2", Previous = "ignis" }, Foil)));
    }

    [Fact]
    public void A_removed_card_is_lost_with_nothing_to_suggest()
    {
        var problem = Assert.Single(Released.Compare(Content(Moth, Ignis, Foil)));

        Assert.Equal((ManifestProblemKind.LostId, true, "newt"), Summary(problem));
        Assert.Empty(problem.LikelyMatches);
    }

    [Fact]
    public void A_corrected_name_is_reported_but_is_not_an_error()
    {
        var problem = Assert.Single(Released.Compare(Content(Moth, Newt with { Name = "Ash Newt" }, Ignis, Foil)));

        Assert.Equal((ManifestProblemKind.ChangedCard, false, "newt"), Summary(problem));
    }

    [Fact]
    public void An_id_given_to_a_card_that_differs_in_two_ways_is_an_error()
    {
        var problem = Assert.Single(Released.Compare(Content(Moth, new Card("newt", "Vole", Variant: "foil"), Ignis, Foil)));

        Assert.Equal((ManifestProblemKind.ChangedCard, true, "newt"), Summary(problem));
    }

    [Fact]
    public void Ids_that_moved_along_by_one_are_errors()
    {
        // A generator numbered these, and a card was added at the front.
        var before = ContentManifest.Create(Content(new Card("1", "Moth"), new Card("2", "Newt")));
        var after = Content(new Card("1", "Vole"), new Card("2", "Moth"), new Card("3", "Newt"));

        var problems = before.Compare(after);

        Assert.Equal(new[] { "1", "2" }, problems.Select(problem => problem.Id.Value));
        Assert.All(problems, problem => Assert.True(problem.IsError));
        Assert.Equal(new[] { Id("2") }, problems[0].LikelyMatches);
    }

    [Fact]
    public void A_second_printing_with_the_same_name_does_not_make_a_rename_an_error()
    {
        var before = ContentManifest.Create(Content(new Card("forest-a", "Forest"), new Card("forest-b", "Forest")));

        var problem = Assert.Single(before.Compare(Content(new Card("forest-a", "Snowy Forest"), new Card("forest-b", "Forest"))));

        Assert.False(problem.IsError);
    }

    [Fact]
    public void A_previous_id_that_is_dropped_is_lost()
    {
        var before = ContentManifest.Create(Content(Ignis with { Previous = "ember-1" }));

        var problem = Assert.Single(before.Compare(Content(Ignis)));

        Assert.Equal((ManifestProblemKind.LostId, true, "ember-1"), Summary(problem));
        Assert.Equal(new[] { Id("ignis") }, problem.LikelyMatches);
    }

    [Fact]
    public void A_change_to_a_card_with_previous_ids_is_reported_once()
    {
        var before = ContentManifest.Create(Content(Ignis with { Previous = "ember-1" }));

        var problem = Assert.Single(before.Compare(Content(Ignis with { Name = "Ignis, Unbound", Previous = "ember-1" })));

        Assert.Equal("ignis", problem.Id.Value);
    }

    [Fact]
    public void A_previous_id_given_to_a_new_card_is_reuse()
    {
        var before = ContentManifest.Create(Content(Ignis with { Previous = "ember-1" }));

        var problem = Assert.Single(before.Compare(Content(Ignis, new Card("ember-1", "Vole"))));

        Assert.Equal((ManifestProblemKind.ReusedRetiredId, true, "ember-1"), Summary(problem));
    }

    [Fact]
    public void A_retired_id_is_remembered_and_cannot_be_used_again()
    {
        // Long after the card went, when nobody remembers it.
        var manifest = Released.Update(Content(Moth, Ignis, Foil)).Update(Content(Moth, Ignis, Foil));
        manifest = ContentManifest.Read(manifest.Write());
        var reuse = Content(Moth, Ignis, Foil, new Card("newt", "Vole"));

        Assert.Equal((ManifestProblemKind.ReusedRetiredId, true, "newt"), Summary(Assert.Single(manifest.Compare(reuse))));
        Assert.Contains("'newt'", Assert.Throws<InvalidOperationException>(() => manifest.Update(reuse)).Message);
    }

    [Fact]
    public void A_retired_card_can_come_back()
    {
        var manifest = Released.Update(Content(Moth, Ignis, Foil));
        var restored = Content(Moth, Newt, Ignis, Foil);

        Assert.Empty(manifest.Compare(restored));
        Assert.Equal(Released.Write(), manifest.Update(restored).Write());
    }

    [Fact]
    public void A_retired_id_can_be_handed_to_another_card_on_purpose()
    {
        var manifest = Released.Update(Content(Moth, Ignis, Foil));
        var merged = Content(Moth with { Previous = "newt" }, Ignis, Foil);

        Assert.Equal((ManifestProblemKind.ChangedCard, false, "newt"), Summary(Assert.Single(manifest.Compare(merged))));
        Assert.Empty(manifest.Update(merged).Compare(merged));
    }

    [Fact]
    public void Updating_accepts_what_was_reported_and_leaves_the_old_manifest_alone()
    {
        var before = Released.Write();
        var next = Content(Moth with { Name = "Ember Moth" }, Ignis, Foil);

        Assert.Equal(2, Released.Compare(next).Count);
        Assert.Empty(Released.Update(next).Compare(next));
        Assert.Equal(before, Released.Write());
    }

    [Fact]
    public void The_document_is_sorted_readable_and_the_same_everywhere()
    {
        var manifest = ContentManifest
            .Create(Content(new Card("gone", "Gone"), new Card("b", "Dragon's Égide", Variant: "foil"), new Card("a", "A", Previous: "z")))
            .Update(Content(new Card("b", "Dragon's Égide", Variant: "foil"), new Card("a", "A", Previous: "z")));

        const string expected = """
            {
              "schemaVersion": 1,
              "cards": [
                {
                  "id": "a",
                  "set": "base",
                  "name": "A",
                  "previousIds": [
                    "z"
                  ]
                },
                {
                  "id": "b",
                  "set": "base",
                  "name": "Dragon's Égide",
                  "variant": "foil"
                }
              ],
              "retired": [
                {
                  "id": "gone",
                  "set": "base",
                  "name": "Gone"
                }
              ]
            }

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), manifest.Write());
        Assert.Equal(manifest.Write(), ContentManifest.Read(manifest.Write()).Write());
        Assert.Equal("2 card(s), 1 retired id(s)", manifest.ToString());
    }

    [Theory]
    [InlineData("""{ "cards": [] }""", "has no 'schemaVersion'")]
    [InlineData("""{ "schemaVersion": 2, "cards": [] }""", "declares schema version 2")]
    [InlineData("""{ "schemaVersion": 1 }""", "cards is missing")]
    [InlineData("""{ "schemaVersion": 1, "cards": [null] }""", "cards[0] is missing")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "set": "s", "name": "A" }] }""", "cards[0].id is missing")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": " ", "set": "s", "name": "A" }] }""", "cards[0].id: ")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "a", "name": "A" }] }""", "cards[0].set is missing")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "a", "set": "s" }] }""", "cards[0].name is missing")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "a", "set": "s", "name": "A", "variant": "" }] }""", "cards[0].variant: ")]
    [InlineData("""{ "schemaVersion": 1, "cards": [{ "id": "a", "set": "s", "name": "A" }], "retired": [{ "id": "a", "set": "s", "name": "A" }] }""", "retired[0].id is 'a', which is already at cards[0].id")]
    [InlineData("""{ "schemaVersion": 1, "cards": [], "retired": [{ "id": "a", "set": "s", "name": "A", "previousIds": ["b"] }] }""", "retired[0] has 'previousIds'")]
    [InlineData("""{ "schemaVersion": 1, "crads": [] }""", "could not be parsed")]
    [InlineData("null", "empty or literal null")]
    public void A_mistake_in_the_document_says_where_it_is(string json, string expected)
    {
        Assert.Contains(expected, Assert.Throws<JsonContentException>(() => ContentManifest.Read(json)).Message);
    }

    [Fact]
    public void Null_arguments_are_refused()
    {
        Assert.Throws<ArgumentNullException>(() => ContentManifest.Create(null!));
        Assert.Throws<ArgumentNullException>(() => ContentManifest.Read(null!));
        Assert.Throws<ArgumentNullException>(() => Released.Compare(null!));
        Assert.Throws<ArgumentNullException>(() => Released.Update(null!));
    }

    private static (ManifestProblemKind, bool, string) Summary(ManifestProblem problem) =>
        (problem.Kind, problem.IsError, problem.Id.Value);

    private static CardId Id(string id) => new(id);

    private static Catalogue Content(params Card[] cards) => new CatalogueBuilder()
        .WithRarityLadder(new Rarity("common"), new Rarity("rare"))
        .AddSet(new SetId("base"), "Base", set =>
        {
            foreach (var card in cards)
            {
                set.AddCard(
                    new CardId(card.Id),
                    card.Name,
                    new Rarity(card.Rarity),
                    variant: card.Variant is null ? null : new VariantDescriptor(card.Variant),
                    previousIds: card.Previous is null ? null : new[] { new CardId(card.Previous) });
            }
        })
        .Build();

    private sealed record Card(string Id, string Name, string? Variant = null, string? Previous = null, string Rarity = "common");
}
