using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// Everything one content document produced.
    /// </summary>
    /// <remarks>
    /// Packs travel with the catalogue rather than being loaded separately, because a pack's
    /// pools are resolved against a catalogue and are meaningless without one. Keeping them in
    /// one document also means a pool referring to a card that does not exist is caught at load,
    /// not at the first opening.
    /// </remarks>
    public sealed class LoadedContent
    {
        private readonly PackDefinition[] _packs;

        internal LoadedContent(Catalogue catalogue, IReadOnlyList<PackDefinition> packs)
        {
            Catalogue = catalogue;

            _packs = new PackDefinition[packs.Count];
            for (var i = 0; i < packs.Count; i++)
            {
                _packs[i] = packs[i];
            }
        }

        /// <summary>The validated catalogue the document described.</summary>
        public Catalogue Catalogue { get; }

        /// <summary>Packs in document order.</summary>
        public IReadOnlyList<PackDefinition> Packs => _packs;

        /// <summary>
        /// Non-fatal suspicions raised while loading (ARCHITECTURE.md §7.1).
        /// </summary>
        /// <remarks>
        /// Errors throw; suspicions surface here. Nothing reads them automatically — a consumer
        /// that ignores them gets working content, which is the point of the distinction.
        /// </remarks>
        public IReadOnlyList<CatalogueDiagnostic> Diagnostics => Catalogue.Diagnostics;

        /// <summary>Finds a pack by name, using ordinal comparison.</summary>
        public bool TryGetPack(string name, out PackDefinition pack)
        {
            if (name is null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            for (var i = 0; i < _packs.Length; i++)
            {
                if (string.Equals(_packs[i].Name, name, StringComparison.Ordinal))
                {
                    pack = _packs[i];
                    return true;
                }
            }

            pack = null!;
            return false;
        }

        /// <summary>Summarises what was loaded.</summary>
        /// <returns>Text naming the card and pack counts.</returns>
        public override string ToString() =>
            $"{Catalogue.Cards.Count} printing(s), {_packs.Length} pack(s), {Diagnostics.Count} diagnostic(s)";
    }
}
