using Fortuitous.Cards;
using Fortuitous.Json;

namespace Fortuitous.Tests.Json;

/// <summary>
/// Print runs in a document. Schema version 3 added them as one optional field and changed nothing
/// else.
/// </summary>
public class JsonPrintRunTests
{
    private const string Document = """
    {
      "schemaVersion": 3,
      "rarityLadder": ["common", "mythic"],
      "sets": [ { "id": "alpha", "name": "Alpha", "cards": [
          { "id": "moth", "name": "Moth", "rarity": "common" },
          { "id": "pyre", "name": "Pyre", "rarity": "mythic", "printRun": { "size": 500 },
            "variants": [
              { "variant": "foil", "printRun": { "size": 50 } },
              { "variant": "alt-art" } ] },
          { "id": "herald", "name": "Herald", "rarity": "mythic", "printRun": { "unlimited": true } } ] } ]
    }
    """;

    [Fact]
    public void Every_kind_of_run_is_read_and_a_variant_inherits_none()
    {
        AssertRuns(JsonContent.Read(Document).Catalogue);
    }

    [Fact]
    public void Runs_survive_the_writer_and_writing_again_changes_nothing()
    {
        var once = JsonContent.Write(JsonContent.Read(Document));
        var again = JsonContent.Read(once);

        AssertRuns(again.Catalogue);
        Assert.Equal(once, JsonContent.Write(again));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_older_document_may_not_use_one(int version)
    {
        var json = Document.Replace("\"schemaVersion\": 3", $"\"schemaVersion\": {version}", StringComparison.Ordinal);

        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        Assert.Contains("sets[0].cards[1].printRun", error.Message, StringComparison.Ordinal);
        Assert.Contains("Raise 'schemaVersion' to 3", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "size": 0 }""", "printRun.size", "can never exist")]
    [InlineData("{ }", "printRun", "exactly one of")]
    [InlineData("""{ "size": 5, "unlimited": true }""", "printRun", "exactly one of")]
    [InlineData("""{ "unlimited": false }""", "printRun.unlimited", "does not say how many")]
    public void A_run_that_makes_no_sense_names_its_path(string run, string path, string reason)
    {
        var onCard = Document.Replace("""{ "size": 500 }""", run, StringComparison.Ordinal);
        var onVariant = Document.Replace("""{ "size": 50 }""", run, StringComparison.Ordinal);

        AssertRefused(onCard, "sets[0].cards[1]." + path, reason);
        AssertRefused(onVariant, "sets[0].cards[1].variants[0]." + path, reason);
    }

    [Theory]
    [InlineData("""{ "size": -1 }""")]
    [InlineData("""{ "size": 2.5 }""")]
    [InlineData("""{ "limit": 5 }""")]
    [InlineData("500")]
    public void A_malformed_run_is_a_document_error(string run)
    {
        Assert.Throws<JsonContentException>(
            () => JsonContent.Read(Document.Replace("""{ "size": 500 }""", run, StringComparison.Ordinal)));
    }

    private static void AssertRefused(string json, string path, string reason)
    {
        var error = Assert.Throws<JsonContentException>(() => JsonContent.Read(json));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    private static void AssertRuns(Catalogue catalogue)
    {
        Assert.Null(catalogue.GetCard(Id("moth")).PrintRun);
        Assert.Equal(PrintRun.Limited(500), catalogue.GetCard(Id("pyre")).PrintRun);
        Assert.Equal(PrintRun.Limited(50), catalogue.GetCard(Id("pyre-foil")).PrintRun);
        Assert.Null(catalogue.GetCard(Id("pyre-alt-art")).PrintRun);
        Assert.Equal(PrintRun.Unlimited, catalogue.GetCard(Id("herald")).PrintRun);
    }
}
