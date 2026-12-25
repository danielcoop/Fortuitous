using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// A validated, immutable body of content: sets, printings, and the rarity ladder.
    /// </summary>
    /// <remarks>
    /// Construction performs the load-time validation of ARCHITECTURE.md §7.1 — errors throw,
    /// suspicions surface on <see cref="Diagnostics"/>.
    /// <para>
    /// Lookup resolves retired ids through aliases silently (§3.4). This is a cold path: pack
    /// opening never resolves ids, because pools hold direct references resolved once here.
    /// </para>
    /// </remarks>
    public sealed class Catalogue
    {
        private readonly Dictionary<CardId, CardDefinition> _byId;
        private readonly Dictionary<CardId, CardDefinition> _byAlias;
        private readonly CardDefinition[] _cards;
        private readonly SetDefinition[] _sets;
        private readonly Dictionary<SetId, SetDefinition> _setsById;
        private readonly CatalogueDiagnostic[] _diagnostics;

        internal Catalogue(
            IReadOnlyList<SetDefinition> sets,
            RarityLadder rarityLadder)
        {
            _sets = new SetDefinition[sets.Count];
            for (var i = 0; i < sets.Count; i++)
            {
                _sets[i] = sets[i];
            }

            RarityLadder = rarityLadder;

            var cards = new List<CardDefinition>();
            var seenSets = new Dictionary<SetId, SetDefinition>();

            // Iterate sets and cards in authoring order. Never enumerate a dictionary here:
            // unordered iteration leaking into content order would break determinism (§5.3).
            for (var i = 0; i < _sets.Length; i++)
            {
                var set = _sets[i];

                if (seenSets.ContainsKey(set.Id))
                {
                    throw new CatalogueValidationException($"Duplicate set id '{set.Id}'.");
                }

                seenSets.Add(set.Id, set);

                for (var j = 0; j < set.Cards.Count; j++)
                {
                    var card = set.Cards[j];

                    if (card.Set != set.Id)
                    {
                        throw new CatalogueValidationException(
                            $"Card '{card.Id}' declares set '{card.Set}' but was authored into set '{set.Id}'.");
                    }

                    cards.Add(card);
                }
            }

            _setsById = seenSets;
            _cards = cards.ToArray();
            _byId = new Dictionary<CardId, CardDefinition>(_cards.Length);
            _byAlias = new Dictionary<CardId, CardDefinition>();

            for (var i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];

                if (_byId.ContainsKey(card.Id))
                {
                    throw new CatalogueValidationException($"Duplicate card id '{card.Id}'.");
                }

                _byId.Add(card.Id, card);
            }

            // Alias validation. This is load-time id-reuse detection (§3.4): an alias colliding
            // with a live id is the silent failure that would otherwise leave persisted
            // collections holding the wrong card.
            for (var i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];

                for (var j = 0; j < card.PreviousIds.Count; j++)
                {
                    var alias = card.PreviousIds[j];

                    if (_byId.TryGetValue(alias, out var live))
                    {
                        throw new CatalogueValidationException(
                            $"Card '{card.Id}' lists previous id '{alias}', which is the live id of card " +
                            $"'{live.Id}'. A retired id must never be reused for a different card.");
                    }

                    if (_byAlias.TryGetValue(alias, out var other))
                    {
                        throw new CatalogueValidationException(
                            $"Previous id '{alias}' is claimed by both '{other.Id}' and '{card.Id}'.");
                    }

                    _byAlias.Add(alias, card);
                }
            }

            _diagnostics = CollectDiagnostics(_cards, RarityLadder);
        }

        /// <summary>Sets in authoring order.</summary>
        public IReadOnlyList<SetDefinition> Sets => _sets;

        /// <summary>Every printing across every set, in authoring order. Ordering is stable.</summary>
        public IReadOnlyList<CardDefinition> Cards => _cards;

        /// <summary>
        /// The declared rarity ordering. Tiers absent from it are unranked and never satisfy a
        /// comparison filter (ARCHITECTURE.md §2.5).
        /// </summary>
        public RarityLadder RarityLadder { get; }

        /// <summary>Non-fatal load-time suspicions (ARCHITECTURE.md §7.1).</summary>
        public IReadOnlyList<CatalogueDiagnostic> Diagnostics => _diagnostics;

        /// <summary>
        /// Looks up a printing, resolving retired ids through aliases silently.
        /// </summary>
        public bool TryGetCard(CardId id, out CardDefinition card)
        {
            if (_byId.TryGetValue(id, out card!))
            {
                return true;
            }

            return _byAlias.TryGetValue(id, out card!);
        }

        /// <summary>
        /// Returns a printing that is expected to exist, resolving retired ids through aliases
        /// silently.
        /// </summary>
        /// <remarks>
        /// For content the caller names in code, where an absent id is a mistake rather than a
        /// case to handle. Use <see cref="TryGetCard"/> for ids that arrive from storage.
        /// </remarks>
        /// <param name="id">The printing's id, live or retired.</param>
        /// <returns>The printing.</returns>
        /// <exception cref="KeyNotFoundException">No printing has, or ever had, this id.</exception>
        public CardDefinition GetCard(CardId id) =>
            TryGetCard(id, out var card)
                ? card
                : throw new KeyNotFoundException($"The catalogue has no card '{id}'.");

        /// <summary>Looks up a set by id.</summary>
        /// <param name="id">The set's id.</param>
        /// <param name="set">The set, when found.</param>
        /// <returns>True when the catalogue holds the set.</returns>
        public bool TryGetSet(SetId id, out SetDefinition set) => _setsById.TryGetValue(id, out set!);

        /// <summary>Returns a set that is expected to exist.</summary>
        /// <param name="id">The set's id.</param>
        /// <returns>The set.</returns>
        /// <exception cref="KeyNotFoundException">The catalogue holds no such set.</exception>
        public SetDefinition GetSet(SetId id) =>
            TryGetSet(id, out var set)
                ? set
                : throw new KeyNotFoundException($"The catalogue has no set '{id}'.");

        /// <summary>
        /// Looks up a printing and reports whether the id was a retired alias, so migration
        /// tooling can move stored data forward.
        /// </summary>
        public CardResolution Resolve(CardId id)
        {
            if (_byId.TryGetValue(id, out var card))
            {
                return CardResolution.Direct(card);
            }

            if (_byAlias.TryGetValue(id, out var aliased))
            {
                return CardResolution.Redirected(aliased);
            }

            return CardResolution.NotFound();
        }

        private static CatalogueDiagnostic[] CollectDiagnostics(CardDefinition[] cards, RarityLadder ladder)
        {
            var diagnostics = new List<CatalogueDiagnostic>();

            // Ids differing only by case are a genuine footgun given ordinal comparison plus a
            // global namespace: they are distinct cards that look identical to a human reader.
            var byLowered = new Dictionary<string, CardDefinition>(StringComparer.Ordinal);

            for (var i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                var lowered = card.Id.Value.ToLowerInvariant();

                if (byLowered.TryGetValue(lowered, out var other))
                {
                    diagnostics.Add(new CatalogueDiagnostic(
                        "CaseOnlyIdCollision",
                        $"Card ids '{other.Id}' and '{card.Id}' differ only by case. " +
                        "Ordinal comparison treats these as different cards."));
                }
                else
                {
                    byLowered.Add(lowered, card);
                }
            }

            CollectAbstractCardDiagnostics(cards, diagnostics);
            CollectRarityDiagnostics(cards, ladder, diagnostics);

            return diagnostics.ToArray();
        }

        /// <summary>
        /// The same case-collision footgun, applied to abstract card ids (ARCHITECTURE.md §12 Q1).
        /// </summary>
        /// <remarks>
        /// <b>A diagnostic and not an error, and no alias machinery — that is the whole of Q1's
        /// answer.</b> Aliases exist to protect <see cref="CardId"/> because a card id is the key
        /// a consumer's collection is stored under, so reuse silently changes what a player owns.
        /// An abstract card id is never such a key: core carries it, round-trips it, and never
        /// consults it — there is no resolution, no filter axis, and no index over it. Reuse
        /// therefore merges two grouping labels in a consumer's own UI, which is visible and
        /// fixable in content, rather than corrupting a stored count.
        /// <para>
        /// What survives that reasoning is the one hazard that is identical in kind: ordinal
        /// comparison over a human-written string means <c>charizard</c> and <c>Charizard</c> are
        /// two families where the author meant one, and nothing about the content looks wrong.
        /// That is worth reporting for the same reason the card-id version is.
        /// </para>
        /// <para>
        /// <b>An abstract id equal to a card id is deliberately not reported.</b> Naming the
        /// family after its base printing is a normal convention, so a diagnostic there would
        /// fire on correct content — and a diagnostic that fires on correct content is one people
        /// learn to ignore.
        /// </para>
        /// </remarks>
        private static void CollectAbstractCardDiagnostics(
            CardDefinition[] cards,
            List<CatalogueDiagnostic> diagnostics)
        {
            var byLowered = new Dictionary<string, AbstractCardId>(StringComparer.Ordinal);
            var reported = new Dictionary<string, bool>(StringComparer.Ordinal);

            // Walks cards in authoring order, so the diagnostics come out in a stable order
            // whatever the dictionaries do (§5.3 rule 2).
            for (var i = 0; i < cards.Length; i++)
            {
                var abstractCard = cards[i].AbstractCard;

                if (abstractCard is null)
                {
                    continue;
                }

                var value = abstractCard.Value.Value;
                var lowered = value.ToLowerInvariant();

                if (!byLowered.TryGetValue(lowered, out var other))
                {
                    byLowered.Add(lowered, abstractCard.Value);
                    continue;
                }

                // Variants inherit their base card's abstract id, so one family legitimately
                // spans many printings. Only a difference in spelling is a suspicion, and only
                // the first sighting of each pair is worth reporting.
                if (other.Value == value || reported.ContainsKey(lowered))
                {
                    continue;
                }

                reported.Add(lowered, true);

                diagnostics.Add(new CatalogueDiagnostic(
                    "CaseOnlyAbstractCardCollision",
                    $"Abstract card ids '{other}' and '{abstractCard}' differ only by case. " +
                    "Ordinal comparison treats these as different families."));
            }
        }

        /// <summary>
        /// Reports rarities that no ladder tier matches (ARCHITECTURE.md §2.5, §7.1).
        /// </summary>
        /// <remarks>
        /// <b>A diagnostic and not an error, because an unranked tier is legitimate content.</b>
        /// Promos and basic lands sit off the ladder on purpose, and §2.5 makes them unreachable
        /// by a comparison filter precisely so they cannot leak into a slot that did not name
        /// them. Rejecting them would break the feature.
        /// <para>
        /// <b>What this catches is the typo that looks exactly like one.</b> A card authored
        /// <c>"comon"</c> is accepted as an unranked tier, silently never satisfies
        /// <c>RarityAtLeast("common")</c>, and is simply never drawn — no exception, no empty
        /// pool, because the real commons are still there. That failure is invisible in the
        /// content and invisible at runtime, which is the definition of a load-time suspicion.
        /// </para>
        /// <para>
        /// <b>Reported once per distinct tier, with a count, rather than once per card.</b> Fifty
        /// basic lands would otherwise produce fifty diagnostics and teach the reader to ignore
        /// the list. One line per tier makes the count itself the signal: a side tier carries
        /// dozens of printings, a typo carries one.
        /// </para>
        /// <para>
        /// A tier differing from a ladder entry <i>only by case</i> is named as such, because
        /// that one is never deliberate — the same argument the card-id and abstract-card
        /// collision diagnostics make.
        /// </para>
        /// </remarks>
        private static void CollectRarityDiagnostics(
            CardDefinition[] cards,
            RarityLadder ladder,
            List<CatalogueDiagnostic> diagnostics)
        {
            var ranked = ladder.Ranked;

            if (ranked.Count == 0)
            {
                // An empty ladder means every tier is unranked by design (RarityLadder.Empty).
                // Reporting all of them would be reporting the configuration back to its author.
                return;
            }

            var loweredLadder = new Dictionary<string, Rarity>(StringComparer.Ordinal);

            for (var i = 0; i < ranked.Count; i++)
            {
                var lowered = ranked[i].Value.ToLowerInvariant();

                if (!loweredLadder.ContainsKey(lowered))
                {
                    loweredLadder.Add(lowered, ranked[i]);
                }
            }

            // First-appearance order, so the diagnostics are ordered by content rather than by
            // whatever the dictionaries do (§5.3 rule 2).
            var order = new List<Rarity>();
            var counts = new Dictionary<Rarity, int>();
            var firstCard = new Dictionary<Rarity, CardId>();

            for (var i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                var rarity = card.Rarity;

                if (ladder.IsRanked(rarity))
                {
                    continue;
                }

                if (counts.TryGetValue(rarity, out var seen))
                {
                    counts[rarity] = seen + 1;
                    continue;
                }

                order.Add(rarity);
                counts.Add(rarity, 1);
                firstCard.Add(rarity, card.Id);
            }

            for (var i = 0; i < order.Count; i++)
            {
                var rarity = order[i];
                var count = counts[rarity];
                var printings = count == 1 ? "1 printing" : count + " printings";

                var detail = loweredLadder.TryGetValue(rarity.Value.ToLowerInvariant(), out var nearMiss)
                    ? $" It differs from the ladder tier '{nearMiss}' only by case."
                    : string.Empty;

                diagnostics.Add(new CatalogueDiagnostic(
                    "RarityNotOnLadder",
                    $"Rarity '{rarity}' is not on the rarity ladder, and is used by {printings} " +
                    $"(first: '{firstCard[rarity]}'). Unranked tiers never satisfy a comparison " +
                    $"filter such as RarityAtLeast, so these printings are unreachable from one." +
                    detail));
            }
        }
    }
}
