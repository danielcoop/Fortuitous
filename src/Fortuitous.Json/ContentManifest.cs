using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Fortuitous.Cards;

namespace Fortuitous.Json
{
    /// <summary>
    /// A record of every card id a game has released, to compare with its next version
    /// (ARCHITECTURE.md §7.2).
    /// </summary>
    /// <remarks>
    /// Players' collections are saved under card ids, and a catalogue cannot tell that an id it used
    /// to hold is missing. Check a manifest in beside your content, and compare the two in a test.
    /// Nothing else in the library reads one.
    /// </remarks>
    public sealed class ContentManifest
    {
        private readonly ManifestEntry[] _cards;
        private readonly ManifestEntry[] _retired;

        private ContentManifest(IEnumerable<ManifestEntry> cards, IEnumerable<ManifestEntry> retired)
        {
            _cards = cards.OrderBy(entry => entry.Id).ToArray();
            _retired = retired.OrderBy(entry => entry.Id).ToArray();
        }

        /// <summary>The schema version of the manifests this build reads and writes.</summary>
        public static int SchemaVersion => 1;

        /// <summary>Makes the first manifest for a game. Later ones come from <see cref="Update"/>.</summary>
        /// <param name="catalogue">The content being released.</param>
        /// <returns>A manifest of every card, with no retired ids.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="catalogue"/> is null.</exception>
        public static ContentManifest Create(Catalogue catalogue)
        {
            if (catalogue is null)
            {
                throw new ArgumentNullException(nameof(catalogue));
            }

            return new ContentManifest(EntriesOf(catalogue), Array.Empty<ManifestEntry>());
        }

        /// <summary>Reads a manifest document.</summary>
        /// <param name="json">The document.</param>
        /// <returns>The manifest.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
        /// <exception cref="JsonContentException">The document cannot be read. The message says where.</exception>
        public static ContentManifest Read(string json)
        {
            if (json is null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            var (cards, retired) = ManifestReader.Read(json);
            return new ContentManifest(cards, retired);
        }

        /// <summary>Writes the manifest as a document.</summary>
        /// <remarks>
        /// Cards are in ordinal order of id, so moving a card within your content changes nothing here.
        /// </remarks>
        /// <returns>The document, identical on every platform.</returns>
        public string Write()
        {
            var document = new ManifestDocument
            {
                SchemaVersion = SchemaVersion,
                Cards = _cards.Select(ToDocument).ToList(),
                Retired = _retired.Length == 0 ? null : _retired.Select(ToDocument).ToList(),
            };

            // People read the difference between two of these, so an apostrophe stays an apostrophe.
            // These are the writer's settings. The contract is still the generated one.
            var options = new JsonWriterOptions
            {
                Indented = true,
                NewLine = "\n",
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            };

            using var stream = new MemoryStream();

            using (var writer = new Utf8JsonWriter(stream, options))
            {
                JsonSerializer.Serialize(writer, document, ContentSerializerContext.Manifest);
            }

            return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
        }

        /// <summary>Finds changes that could damage collections saved under this manifest's ids.</summary>
        /// <remarks>New cards are never reported, and neither is a card that only moved.</remarks>
        /// <param name="catalogue">The new content.</param>
        /// <returns>What was found, in ordinal order of id. Empty when nothing was.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="catalogue"/> is null.</exception>
        public IReadOnlyList<ManifestProblem> Compare(Catalogue catalogue)
        {
            if (catalogue is null)
            {
                throw new ArgumentNullException(nameof(catalogue));
            }

            var problems = new List<ManifestProblem>();

            foreach (var card in _cards)
            {
                var now = catalogue.Resolve(card.Id);
                Add(now.Found ? CompareFound(card.Id, card.Look, now, catalogue) : Lost(card.Id, card.Look, catalogue));

                foreach (var previousId in card.PreviousIds)
                {
                    Add(ComparePreviousId(previousId, card.Look, now, catalogue));
                }
            }

            foreach (var retired in _retired)
            {
                var now = catalogue.Resolve(retired.Id);
                Add(now.Found ? CompareRetired(retired.Id, retired.Look, now, catalogue) : null);
            }

            return problems.OrderBy(problem => problem.Id).ToArray();

            void Add(ManifestProblem? problem)
            {
                if (problem is not null)
                {
                    problems.Add(problem);
                }
            }
        }

        /// <summary>Accepts new content, and returns the manifest to check in for it.</summary>
        /// <remarks>
        /// An id the content no longer holds is kept as retired, so that using it for another card is
        /// still caught. Read the difference before you check it in: this accepts everything else that
        /// <see cref="Compare"/> reports.
        /// </remarks>
        /// <param name="catalogue">The new content.</param>
        /// <returns>The new manifest. This one is unchanged.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="catalogue"/> is null.</exception>
        /// <exception cref="InvalidOperationException">
        /// The content uses a retired id for a different card.
        /// </exception>
        public ContentManifest Update(Catalogue catalogue)
        {
            var reused = Compare(catalogue).FirstOrDefault(problem => problem.Kind == ManifestProblemKind.ReusedRetiredId);

            if (reused is not null)
            {
                throw new InvalidOperationException(reused.Message);
            }

            var retired = _cards
                .SelectMany(card => card.PreviousIds.Prepend(card.Id).Select(id => Retire(id, card.Look)))
                .Concat(_retired)
                .Where(entry => !catalogue.Resolve(entry.Id).Found);

            return new ContentManifest(EntriesOf(catalogue), retired);
        }

        /// <summary>Summarises the manifest for diagnostics.</summary>
        /// <returns>Text such as <c>23 card(s), 1 retired id(s)</c>.</returns>
        public override string ToString() => $"{_cards.Length} card(s), {_retired.Length} retired id(s)";

        private static IEnumerable<ManifestEntry> EntriesOf(Catalogue catalogue) =>
            catalogue.Cards.Select(card => new ManifestEntry(
                card.Id,
                CardLook.Of(card),
                card.PreviousIds.OrderBy(id => id).ToArray()));

        private static ManifestEntry Retire(CardId id, CardLook look) => new ManifestEntry(id, look, Array.Empty<CardId>());

        private static ManifestCardDocument ToDocument(ManifestEntry entry) => new ManifestCardDocument
        {
            Id = entry.Id.Value,
            Set = entry.Look.Set.Value,
            Name = entry.Look.Name,
            Variant = entry.Look.Variant?.Value,
            PreviousIds = entry.PreviousIds.Count == 0 ? null : entry.PreviousIds.Select(id => id.Value).ToList(),
        };

        private ManifestProblem? ComparePreviousId(CardId id, CardLook look, CardResolution owner, Catalogue catalogue)
        {
            var now = catalogue.Resolve(id);

            if (!now.Found)
            {
                return Lost(id, look, catalogue);
            }

            // Still the same card as the id that replaced it. Whatever changed is reported there, once.
            return now.Card == owner.Card ? null : CompareRetired(id, look, now, catalogue);
        }

        /// <summary>An id that was given up, and finds a card again.</summary>
        private ManifestProblem? CompareRetired(CardId id, CardLook look, CardResolution now, Catalogue catalogue)
        {
            // Listed in previousIds: the author says which card it means, as for any other id.
            if (now.WasRedirected)
            {
                return CompareFound(id, look, now, catalogue);
            }

            var current = CardLook.Of(now.Card!);

            return current.DifferencesFrom(look) == 0
                ? null
                : new ManifestProblem(
                    ManifestProblemKind.ReusedRetiredId,
                    isError: true,
                    id,
                    LikelyMatches(id, look, catalogue),
                    $"'{id}' used to be {look}, and is now {current}. Players who still hold the old card would " +
                    "own the new one. Give the new card an id that has never been used.");
        }

        private ManifestProblem? CompareFound(CardId id, CardLook look, CardResolution now, Catalogue catalogue)
        {
            var current = CardLook.Of(now.Card!);
            var differences = current.DifferencesFrom(look);

            if (differences == 0)
            {
                return null;
            }

            var matches = LikelyMatches(id, look, catalogue);

            // A redirect was written by hand, so it is taken at its word. Otherwise one difference alone
            // is most likely a correction, unless the old card has turned up under another id.
            var isError = !now.WasRedirected && (differences > 1 || matches.Any(match => !AlreadyLooked(match, look)));

            return new ManifestProblem(
                ManifestProblemKind.ChangedCard,
                isError,
                id,
                matches,
                $"'{id}' was {look}, and is now {current}. " + (isError
                    ? "It looks like a different card, which players who own the old one would get instead. " +
                      "Put the old card back under this id, and give the new one an id of its own."
                    : "If it is still the same card, update the manifest."));
        }

        private static ManifestProblem Lost(CardId id, CardLook look, Catalogue catalogue)
        {
            var matches = LikelyMatches(id, look, catalogue);

            return new ManifestProblem(
                ManifestProblemKind.LostId,
                isError: true,
                id,
                matches,
                $"'{id}' was {look}, and now finds no card, so players who own it would lose it. " + (matches.Count == 0
                    ? "Put it back, or add the id to the previous ids of the card that replaces it."
                    : $"If it is now '{string.Join("' or '", matches)}', add '{id}' to that card's previous ids."));
        }

        private static IReadOnlyList<CardId> LikelyMatches(CardId id, CardLook look, Catalogue catalogue) =>
            catalogue.Cards
                .Where(card => card.Id != id && CardLook.Of(card).DifferencesFrom(look) == 0)
                .Select(card => card.Id)
                .OrderBy(match => match)
                .ToArray();

        /// <summary>
        /// True for a card that looked like this when the manifest was made, such as a second printing
        /// with the same name. It is not the old card under a new id.
        /// </summary>
        private bool AlreadyLooked(CardId id, CardLook look) =>
            _cards.Any(card => card.Id == id && card.Look.DifferencesFrom(look) == 0);
    }
}
