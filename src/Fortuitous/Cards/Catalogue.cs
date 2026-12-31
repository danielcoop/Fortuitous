using System;
using System.Collections.Generic;

namespace Fortuitous.Cards
{
    /// <summary>
    /// Validated, immutable content: sets, printings, and the rarity ladder.
    /// </summary>
    /// <remarks>
    /// Content is validated when the catalogue is built (ARCHITECTURE.md §7.1). Errors throw, and
    /// anything merely suspicious appears on <see cref="Diagnostics"/>.
    /// <para>
    /// Lookup follows aliases for retired ids silently (§3.4). Opening a pack never looks up an id,
    /// because pools hold direct references to cards.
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

            // Iterate sets and cards in authoring order. Never enumerate a dictionary here: its
            // order would reach content order and break determinism (§5.3).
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

            // Detects a reused id (§3.4). An alias that collides with a live id would silently
            // leave stored collections holding the wrong card.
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

        /// <summary>
        /// Things that look wrong but do not stop the content loading (ARCHITECTURE.md §7.1).
        /// </summary>
        public IReadOnlyList<CatalogueDiagnostic> Diagnostics => _diagnostics;

        /// <summary>
        /// Looks up a printing. A retired id silently finds the card that replaced it.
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
        /// Returns a printing that is expected to exist. A retired id silently finds the card that
        /// replaced it.
        /// </summary>
        /// <remarks>
        /// For ids you write in code, where a missing one is a mistake. Use
        /// <see cref="TryGetCard"/> for ids that come from storage.
        /// </remarks>
        /// <param name="id">The printing's id, live or retired.</param>
        /// <returns>The printing.</returns>
        /// <exception cref="KeyNotFoundException">No printing has, or ever had, this
        /// id.</exception>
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
        /// Looks up a printing and reports whether the id was a retired alias, so that you can move
        /// stored data to the new id.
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

            // Comparison is ordinal, so ids that differ only by case are different cards that look
            // identical to a person.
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
        /// Reports abstract card ids that differ only by case (ARCHITECTURE.md §2.3).
        /// </summary>
        /// <remarks>
        /// This is a diagnostic and not an error, because no collection is stored under an abstract
        /// card id. Reusing one merges two groups in a consumer's own UI, where it can be seen and
        /// fixed. <c>charizard</c> and <c>Charizard</c> are still worth reporting: the author
        /// almost certainly meant one group, and nothing about the content looks wrong.
        /// <para>
        /// An abstract id equal to a card id is not reported. Naming a group after its base
        /// printing is normal, and people learn to ignore a diagnostic that fires on correct
        /// content.
        /// </para>
        /// </remarks>
        private static void CollectAbstractCardDiagnostics(
            CardDefinition[] cards,
            List<CatalogueDiagnostic> diagnostics)
        {
            var byLowered = new Dictionary<string, AbstractCardId>(StringComparer.Ordinal);
            var reported = new Dictionary<string, bool>(StringComparer.Ordinal);

            // Walks cards in authoring order, so that the diagnostics always come out in the same
            // order (§5.3 rule 2).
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

                // Variants inherit their base card's abstract id, so many printings can share one.
                // Only a different spelling is suspicious, and each pair is reported once.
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
        /// Reports rarities that are not on the ladder (ARCHITECTURE.md §2.5, §7.1).
        /// </summary>
        /// <remarks>
        /// This is a diagnostic and not an error, because promos and basic lands are left off the
        /// ladder on purpose (§2.5).
        /// <para>
        /// It catches a typo that looks the same. A card authored as <c>"comon"</c> is accepted as
        /// an unranked tier, never matches a "common or better" filter, and is never drawn. Nothing
        /// throws and no pool is empty, because the real commons are still there.
        /// </para>
        /// <para>
        /// Each tier is reported once with a count, because fifty basic lands would otherwise give
        /// fifty diagnostics. The count is also a clue: a side tier has dozens of printings, and a
        /// typo usually has one.
        /// </para>
        /// <para>
        /// A tier that differs from a ladder entry <i>only by case</i> gets its own message,
        /// because that is never deliberate.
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
                // With an empty ladder every tier is unranked by design (RarityLadder.Empty), so
                // there is nothing to report.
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

            // Order of first appearance, so that the diagnostics follow the content (§5.3 rule 2).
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
