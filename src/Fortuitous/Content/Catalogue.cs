using System;
using System.Collections.Generic;

namespace Fortuitous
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

            _diagnostics = CollectDiagnostics(_cards);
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

        private static CatalogueDiagnostic[] CollectDiagnostics(CardDefinition[] cards)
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

            return diagnostics.ToArray();
        }
    }
}
