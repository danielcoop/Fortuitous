using System.Collections.Generic;
using System.Text.Json.Serialization;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// The root of a Fortuitous content document (ARCHITECTURE.md §7).
    /// </summary>
    /// <remarks>
    /// <b>These types are internal.</b> The promise this package makes is about the JSON. Public
    /// classes would be a second thing to keep compatible (ARCHITECTURE.md §11.1).
    /// <para>
    /// They mirror the document one-to-one with nullable strings and lists, and check nothing.
    /// <see cref="ContentReader"/> applies the rules afterwards, using the real types.
    /// </para>
    /// <para>
    /// <b>Array order is content.</b> Authoring order feeds selection (§5.3), so the reader and
    /// writer must never sort sets, cards, pool entries or slots.
    /// </para>
    /// <para>
    /// <b>Unknown properties are rejected.</b> Otherwise a document with <c>"rarties"</c> in it
    /// would load with every rarity silently missing (§7.1).
    /// </para>
    /// </remarks>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class ContentDocument
    {
        /// <summary>
        /// The schema version this document was written against. Required.
        /// </summary>
        /// <remarks>
        /// A document with no version, or with one this build does not know, is refused.
        /// </remarks>
        public int SchemaVersion { get; set; }

        /// <summary>Rarity tiers from least to most rare. Tiers omitted here are unranked (§2.5).</summary>
        public List<string>? RarityLadder { get; set; }

        public List<SetDocument>? Sets { get; set; }

        /// <summary>Pack definitions. Optional: a document may carry content alone.</summary>
        public List<PackDocument>? Packs { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class SetDocument
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public List<CardDocument>? Cards { get; set; }
    }

    /// <summary>One printing, plus any variants to be generated from it.</summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class CardDocument
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Rarity { get; set; }

        /// <summary>The finish or treatment. Variants are separate printings (§2.2).</summary>
        public string? Variant { get; set; }

        /// <summary>Optional grouping key shared with other printings of the same card (§2.3).</summary>
        public string? AbstractCard { get; set; }

        public List<string>? Tags { get; set; }

        /// <summary>Ids this printing was formerly known by (§3.4).</summary>
        public List<string>? PreviousIds { get; set; }

        /// <summary>
        /// Says copies are told apart, and how many exist (§2.4). <b>Schema version 3.</b>
        /// </summary>
        public PrintRunDocument? PrintRun { get; set; }

        /// <summary>
        /// Variants to generate from this card (§2.2).
        /// </summary>
        /// <remarks>
        /// This saves writing each variant out by hand. Each becomes a separate printing when the
        /// document is loaded, and nothing afterwards knows that it was generated.
        /// </remarks>
        public List<VariantDocument>? Variants { get; set; }
    }

    /// <summary>A variant to generate from the card that declares it.</summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class VariantDocument
    {
        /// <summary>The finish or treatment, e.g. <c>foil</c>. Required.</summary>
        public string? Variant { get; set; }

        /// <summary>
        /// Appended to the base card's id to form the variant's id. Defaults to
        /// <c>"-" + variant</c>.
        /// </summary>
        public string? IdSuffix { get; set; }

        /// <summary>Overrides the base card's rarity. Omit to inherit it.</summary>
        public string? Rarity { get; set; }

        /// <summary>Overrides the base card's name. Omit to inherit it.</summary>
        public string? Name { get; set; }

        /// <summary>Overrides the base card's tags. Omit to inherit them.</summary>
        public List<string>? Tags { get; set; }

        /// <summary>
        /// Ids this variant was formerly known by. <b>Never inherited</b> from the base card.
        /// </summary>
        /// <remarks>
        /// If a variant copied the base card's old ids, two printings would claim the same one, and
        /// saved collections could end up with the wrong card (§3.4).
        /// </remarks>
        public List<string>? PreviousIds { get; set; }

        /// <summary>
        /// This variant's own print run. <b>Never inherited</b>, because a foil is usually limited
        /// to a different number from its base card. <b>Schema version 3.</b>
        /// </summary>
        public PrintRunDocument? PrintRun { get; set; }
    }

    /// <summary>
    /// A print run: exactly one of <c>{ "size": 500 }</c> and <c>{ "unlimited": true }</c>.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PrintRunDocument
    {
        /// <summary>How many copies exist.</summary>
        public uint? Size { get; set; }

        /// <summary>
        /// <c>true</c> when copies are told apart with no fixed number of them. <c>false</c> is
        /// rejected, because it says nothing about how many there are.
        /// </summary>
        public bool? Unlimited { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PackDocument
    {
        public string? Name { get; set; }

        /// <summary>Pools this pack's slots draw from, addressed by name.</summary>
        public List<PoolDocument>? Pools { get; set; }

        public List<SlotDocument>? Slots { get; set; }
    }

    /// <summary>
    /// A pool, authored in one of three ways: a list of entries, a filter with one weight, or exact
    /// odds with an optional remainder.
    /// </summary>
    /// <remarks>
    /// Exactly one of <see cref="Entries"/>, <see cref="Filter"/> and <see cref="Odds"/> may be
    /// present. They are the same three ways as in C# (§4.4).
    /// <para>
    /// <see cref="ContentWriter"/> always writes <see cref="Entries"/>, because a <c>CardPool</c>
    /// does not remember which filter produced it.
    /// </para>
    /// </remarks>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PoolDocument
    {
        public string? Name { get; set; }

        /// <summary>Explicit printings and integer weights.</summary>
        public List<PoolEntryDocument>? Entries { get; set; }

        /// <summary>Every matching printing, each at <see cref="Weight"/>.</summary>
        public CardFilterDocument? Filter { get; set; }

        /// <summary>
        /// The weight each match gets, used with <see cref="Filter"/>. Defaults to 1.
        /// </summary>
        public uint? Weight { get; set; }

        /// <summary>Exact shares, converted to integer weights without rounding (§4.4).</summary>
        public List<PoolOddsDocument>? Odds { get; set; }

        /// <summary>
        /// Takes whatever share the odds left over, split between the matching printings that
        /// were not given a share of their own.
        /// </summary>
        public CardFilterDocument? Rest { get; set; }

        /// <summary>
        /// When true, one pack never draws the same printing from this pool twice.
        /// </summary>
        /// <remarks>
        /// A physical booster works this way (ARCHITECTURE.md §4.1). It is off by default, because
        /// turning it on changes results for every seed that draws from this pool. <c>false</c> is
        /// rejected: leave the field out instead.
        /// </remarks>
        public bool? WithoutReplacement { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PoolEntryDocument
    {
        public string? Card { get; set; }

        /// <summary>Relative integer weight. Defaults to 1.</summary>
        public uint? Weight { get; set; }
    }

    /// <summary>One share of an odds-authored pool, given to a card or to a filter's matches.</summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PoolOddsDocument
    {
        /// <summary>The printing this share belongs to. Mutually exclusive with <see cref="Filter"/>.</summary>
        public string? Card { get; set; }

        /// <summary>Matching printings share this line equally. Mutually exclusive with <see cref="Card"/>.</summary>
        public CardFilterDocument? Filter { get; set; }

        /// <summary>The <c>1 in N</c> form. Mutually exclusive with <see cref="Ratio"/>.</summary>
        public uint? OneIn { get; set; }

        /// <summary>An exact ratio, for shares that are not unit fractions.</summary>
        public RatioDocument? Ratio { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class RatioDocument
    {
        public uint Numerator { get; set; }

        public uint Denominator { get; set; }
    }

    /// <summary>
    /// Selects printings by set, rarity, variant, and tag. Each field adds an alternative within
    /// its own axis; the axes are combined with AND (§2.5, §4.1).
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class CardFilterDocument
    {
        /// <summary>Sets to draw from. Omit to span every set the catalogue holds.</summary>
        public List<string>? Sets { get; set; }

        /// <summary>Rarity tiers by name. This is the only way to reach an unranked tier.</summary>
        public List<string>? Rarities { get; set; }

        /// <summary>"This tier or better", walking the ladder. Never matches an unranked tier.</summary>
        public string? RarityAtLeast { get; set; }

        /// <summary>An inclusive ladder range. Never matches an unranked tier.</summary>
        public RarityRangeDocument? RarityBetween { get; set; }

        /// <summary>Variants to include, such as <c>"foil"</c> or <c>"alt-art"</c>.</summary>
        /// <remarks>
        /// This does <i>not</i> match base printings; ask for those with
        /// <see cref="WithoutVariant"/>. A generated variant inherits its base card's rarity, so a
        /// rarity-only filter reaches the foils too.
        /// </remarks>
        public List<string>? Variants { get; set; }

        /// <summary>
        /// Set to <c>true</c> to include base printings, which have no variant descriptor.
        /// </summary>
        /// <remarks>
        /// Combines with <see cref="Variants"/> as an alternative on the same axis: a document
        /// declaring both <c>"variants": ["foil"]</c> and <c>"withoutVariant": true</c> matches
        /// foils and base printings, but no other treatment. <c>false</c> is rejected, because it
        /// reads as "exclude base printings" but would do nothing.
        /// </remarks>
        public bool? WithoutVariant { get; set; }

        /// <summary>Tags to match. A printing qualifies if it carries any one of them.</summary>
        public List<string>? Tags { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class RarityRangeDocument
    {
        public string? Minimum { get; set; }

        public string? Maximum { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class SlotDocument
    {
        public string? Name { get; set; }

        /// <summary>The pool drawn from when no upgrade fires, by name.</summary>
        public string? Pool { get; set; }

        /// <summary>How many identical slots to add. Defaults to 1.</summary>
        public int? Count { get; set; }

        public UpgradeDocument? Upgrade { get; set; }
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class UpgradeDocument
    {
        public uint Numerator { get; set; }

        public uint Denominator { get; set; }

        /// <summary>The pool drawn from when the upgrade fires, by name.</summary>
        public string? Pool { get; set; }

        public PityDocument? Pity { get; set; }

        /// <summary>
        /// The next tier up, attempted only when this one fires. <b>Schema version 2.</b>
        /// </summary>
        /// <remarks>
        /// Each tier's odds are relative to the tier below, so <c>1 in 25</c> means one in
        /// twenty-five mythics, as on an odds sheet (ARCHITECTURE.md §4.1).
        /// <para>
        /// A document declaring <c>schemaVersion 1</c> may not use this field. A build that reads
        /// only version 1 does not understand it.
        /// </para>
        /// </remarks>
        public UpgradeDocument? Upgrade { get; set; }
    }

    /// <summary>
    /// Bad-luck protection for an upgrade (§4.2).
    /// </summary>
    /// <remarks>
    /// Players' progress is stored under the <see cref="CounterKey"/>. A key that does not match
    /// the storage always reads as zero misses, so the guarantee never arrives. Check it at load
    /// time with <c>PackDefinition.PityCounterKeys</c>.
    /// </remarks>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PityDocument
    {
        public string? CounterKey { get; set; }

        /// <summary>The consecutive attempt on which the upgrade is forced.</summary>
        public uint Threshold { get; set; }
    }
}
