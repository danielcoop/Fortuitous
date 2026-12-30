using System;
using System.Collections.Generic;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// Reads one pool, in whichever of the three authoring forms the document used.
    /// </summary>
    /// <remarks>
    /// The forms mirror the code-first authoring of §4.4 rather than adding a fourth way to say
    /// the same thing: explicit entries, a filter at a flat weight, or exact odds with an
    /// optional remainder. Exactly one may be present — a pool that declared two would have to
    /// pick a winner silently, and the loser would be a rule the author wrote and never got.
    /// </remarks>
    internal static class PoolReader
    {
        internal static CardPool Read(PoolDocument document, Catalogue catalogue, string path)
        {
            var name = ContentReader.Require(document.Name, $"{path}.name");

            var forms = 0;
            forms += document.Entries is not null ? 1 : 0;
            forms += document.Filter is not null ? 1 : 0;
            forms += document.Odds is not null ? 1 : 0;

            if (forms == 0)
            {
                throw new JsonContentException(
                    $"{path} ('{name}') declares no contents. Give it 'entries', a 'filter', or 'odds'.");
            }

            if (forms > 1)
            {
                throw new JsonContentException(
                    $"{path} ('{name}') declares more than one of 'entries', 'filter' and 'odds'. " +
                    "A pool is authored one way; two would mean one of them was silently discarded.");
            }

            if (document.Rest is not null && document.Odds is null)
            {
                throw new JsonContentException(
                    $"{path} ('{name}') declares 'rest' without 'odds'. A remainder only means something " +
                    "against exact shares — with weights there is nothing left over to divide.");
            }

            if (document.Weight is not null && document.Filter is null)
            {
                throw new JsonContentException(
                    $"{path} ('{name}') declares 'weight' without 'filter'. The flat weight applies to a " +
                    "filter's matches; per-card weights belong on each entry.");
            }

            if (document.WithoutReplacement is { } withoutReplacement && !withoutReplacement)
            {
                // Reads as "draw with replacement", which is not a thing this field turns on —
                // it is the default, and omitting the field already selects it. Refuse the form
                // that means something different from how it reads, as the filter axis does.
                throw new JsonContentException(
                    $"{path} ('{name}') sets 'withoutReplacement' to false. It is opt-in: omit it to draw " +
                    "with replacement, which is the default.");
            }

            var builder = new CardPoolBuilder(catalogue, name);

            if (document.WithoutReplacement is true)
            {
                builder.WithoutReplacement();
            }

            try
            {
                if (document.Entries is { } entries)
                {
                    ReadEntries(builder, entries, name, path);
                }
                else if (document.Filter is { } filter)
                {
                    builder.AddAll(FilterReader.Read(filter, $"{path}.filter"), document.Weight ?? 1);
                }
                else
                {
                    ReadOdds(builder, document, path);
                }

                return builder.Build();
            }
            catch (ArgumentException error)
            {
                // The builder already rejects unknown cards, empty filters and zero weights with
                // good messages. What the document layer adds is where in the file to look.
                throw new JsonContentException($"{path}: {error.Message}", error);
            }
            catch (InvalidOperationException error)
            {
                // Odds that do not total one, a remainder with nothing to divide, denominators
                // with no representable common multiple — all raised by the builder.
                throw new JsonContentException($"{path}: {error.Message}", error);
            }
        }

        private static void ReadEntries(CardPoolBuilder builder, List<PoolEntryDocument> entries, string name, string path)
        {
            if (entries.Count == 0)
            {
                throw new JsonContentException($"{path} ('{name}') declares an empty 'entries' list.");
            }

            // Document order is pool order, and pool order feeds selection (§5.3).
            for (var i = 0; i < entries.Count; i++)
            {
                builder.Add(
                    ContentReader.ReadCardId(entries[i].Card, $"{path}.entries[{i}].card"),
                    entries[i].Weight ?? 1);
            }
        }

        private static void ReadOdds(CardPoolBuilder builder, PoolDocument document, string path)
        {
            var odds = document.Odds!;

            if (odds.Count == 0 && document.Rest is null)
            {
                throw new JsonContentException($"{path} declares an empty 'odds' list.");
            }

            for (var i = 0; i < odds.Count; i++)
            {
                var line = odds[i];
                var linePath = $"{path}.odds[{i}]";
                var share = ReadShare(line, linePath);

                if (line.Card is not null && line.Filter is not null)
                {
                    throw new JsonContentException(
                        $"{linePath} names both a 'card' and a 'filter'. A share belongs to one or the other.");
                }

                if (line.Card is not null)
                {
                    builder.Add(ContentReader.ReadCardId(line.Card, $"{linePath}.card"), share);
                }
                else if (line.Filter is not null)
                {
                    builder.AddAll(FilterReader.Read(line.Filter, $"{linePath}.filter"), share);
                }
                else
                {
                    throw new JsonContentException(
                        $"{linePath} names neither a 'card' nor a 'filter', so there is nothing for its share " +
                        "to belong to.");
                }
            }

            if (document.Rest is { } rest)
            {
                builder.Rest(FilterReader.Read(rest, $"{path}.rest"));
            }
        }

        private static Odds ReadShare(PoolOddsDocument line, string path)
        {
            if (line.OneIn is not null && line.Ratio is not null)
            {
                throw new JsonContentException(
                    $"{path} declares both 'oneIn' and 'ratio'. They are two spellings of one share.");
            }

            try
            {
                if (line.OneIn is { } oneIn)
                {
                    return Odds.OneIn(oneIn);
                }

                if (line.Ratio is { } ratio)
                {
                    return Odds.Ratio(ratio.Numerator, ratio.Denominator);
                }
            }
            catch (ArgumentOutOfRangeException error)
            {
                throw new JsonContentException($"{path}: {error.Message}", error);
            }

            throw new JsonContentException(
                $"{path} declares no share. Give it 'oneIn' or 'ratio', or move it to 'rest' to take the remainder.");
        }
    }
}
