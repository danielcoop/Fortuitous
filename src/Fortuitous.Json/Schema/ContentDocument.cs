using System.Collections.Generic;
using System.Text.Json.Serialization;
using Fortuitous.Cards;
using Fortuitous.Packs;

namespace Fortuitous.Json
{
    /// <summary>
    /// The root of a Fortuitous content document (ARCHITECTURE.md §7, ROADMAP M4).
    /// </summary>
    /// <remarks>
    /// <b>These types are internal.</b> The schema this package commits to is the JSON
    /// document, not a set of C# classes: <see cref="JsonContent"/> takes and returns text and
    /// domain types, and nothing in the public surface mentions a document. Exposing fifteen
    /// mutable DTOs would freeze the schema's C# shape alongside its JSON shape — two things to
    /// keep compatible where one was wanted (ARCHITECTURE.md §11.1).
    /// <para>
    /// These types are the <b>schema</b>, not the domain model. They are deliberately dumb:
    /// nullable strings and lists that mirror the document one-to-one, with every rule applied
    /// afterwards by <see cref="ContentReader"/> against the real types. A DTO that validated
    /// itself would duplicate the domain invariants in a second place, and the two would drift.
    /// </para>
    /// <para>
    /// <b>Array order is content.</b> Sets, cards, pool entries and slots are authoring order,
    /// and authoring order feeds selection (§5.3). Nothing in the reader or writer may sort them.
    /// </para>
    /// <para>
    /// <b>Unknown properties are rejected</b>, not ignored. A document with <c>"rarties"</c> in
    /// it would otherwise load with every rarity silently defaulted, which is precisely the kind
    /// of quiet wrongness §7.1 exists to prevent. The cost — a v1 loader cannot skip fields a
    /// later schema adds — is already paid by <see cref="SchemaVersion"/> gating anyway.
    /// </para>
    /// </remarks>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class ContentDocument
    {
        /// <summary>
        /// The schema version this document was written against. Required.
        /// </summary>
        /// <remarks>
        /// Present so that a document outlives the code that wrote it. A document with no
        /// version, or a version this build does not know, is refused rather than guessed at.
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

        /// <summary>Ids this printing was formerly known by, flat and without chains (§3.4).</summary>
        public List<string>? PreviousIds { get; set; }

        /// <summary>
        /// Says copies are told apart, and how many exist (§2.4). <b>Schema version 3.</b>
        /// </summary>
        public PrintRunDocument? PrintRun { get; set; }

        /// <summary>
        /// Variants to generate from this card — the authoring-time expansion of §2.2.
        /// </summary>
        /// <remarks>
        /// The runtime model has no Card × Variant axis, because the matrix is sparse. What it
        /// has is separate definitions, and this is how a document avoids writing each one out
        /// by hand. Expansion happens at load; nothing downstream knows a variant was generated
        /// rather than declared.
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
        /// An alias identifies one printing. Copying the base card's aliases onto every
        /// generated variant would have two printings claim the same retired id — an alias
        /// collision, and exactly the id-reuse §3.4 treats as the one failure mode that
        /// corrupts persisted collections.
        /// </remarks>
        public List<string>? PreviousIds { get; set; }

        /// <summary>
        /// This variant's own print run. <b>Never inherited</b>: a foil limited to 50 beside a base
        /// card limited to 500 is the ordinary case. <b>Schema version 3.</b>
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
    /// A pool, authored one of three ways: an explicit entry list, a filter at a flat weight, or
    /// exact odds with an optional remainder.
    /// </summary>
    /// <remarks>
    /// Exactly one of <see cref="Entries"/>, <see cref="Filter"/> and <see cref="Odds"/> may be
    /// present. The three mirror the code-first authoring of §4.4 rather than adding a fourth
    /// way to say the same thing.
    /// <para>
    /// <see cref="ContentWriter"/> always emits the <see cref="Entries"/> form, because a
    /// <c>CardPool</c> holds resolved entries and no longer knows which filter produced it.
    /// Writing is therefore normalising: faithful to behaviour, lossy for authoring shape.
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

        /// <summary>The flat weight used with <see cref="Filter"/>. Defaults to 1.</summary>
        public uint? Weight { get; set; }

        /// <summary>Exact shares, converted to integer weights losslessly at load (§4.4).</summary>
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
        /// What a physical booster does by construction (ARCHITECTURE.md §4.1). Opt-in, because
        /// turning it on changes results for every seed drawing from this pool. <c>false</c> is
        /// rejected rather than read as "with replacement" — that is already the default, and
        /// omitting the field says it.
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

        /// <summary>Rarity tiers by name — the only way to reach an unranked tier.</summary>
        public List<string>? Rarities { get; set; }

        /// <summary>"This tier or better", walking the ladder. Never matches an unranked tier.</summary>
        public string? RarityAtLeast { get; set; }

        /// <summary>An inclusive ladder range. Never matches an unranked tier.</summary>
        public RarityRangeDocument? RarityBetween { get; set; }

        /// <summary>Variant descriptors to include — <c>"foil"</c>, <c>"alt-art"</c>.</summary>
        /// <remarks>
        /// Base printings carry no descriptor and are <i>not</i> matched by this; ask for them
        /// with <see cref="WithoutVariant"/>. A generated variant inherits its base card's
        /// rarity, so a rarity-only filter reaches the foils too.
        /// </remarks>
        public List<string>? Variants { get; set; }

        /// <summary>
        /// Set to <c>true</c> to include base printings — those with no variant descriptor.
        /// </summary>
        /// <remarks>
        /// Combines with <see cref="Variants"/> as an alternative on the same axis: a document
        /// declaring both <c>"variants": ["foil"]</c> and <c>"withoutVariant": true</c> matches
        /// foils and base printings, but no other treatment. <c>false</c> is rejected rather
        /// than read as "exclude base printings" — that is the axis being left unconstrained,
        /// which is what omitting the field already says.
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
        /// Nested rather than listed on the slot, so each tier's odds read relative to the tier
        /// below — <c>1 in 25</c> means one in twenty-five mythics, which is how an odds sheet
        /// writes it and what a flat list could not disambiguate (ARCHITECTURE.md §4.1).
        /// <para>
        /// A document declaring <c>schemaVersion 1</c> may not use this field. The version
        /// number is a claim about what a reader needs to understand the document, and a
        /// version-1 reader silently ignoring a whole tier of a pack would be exactly the quiet
        /// wrongness the number exists to prevent.
        /// </para>
        /// </remarks>
        public UpgradeDocument? Upgrade { get; set; }
    }

    /// <summary>
    /// Bad-luck protection for an upgrade (§4.2).
    /// </summary>
    /// <remarks>
    /// The <see cref="CounterKey"/> is persisted content, and a key that does not match what a
    /// consumer's storage holds reads as zero misses forever — a guarantee that never arrives,
    /// indistinguishable from bad luck. <c>PackDefinition.PityCounterKeys</c> is what lets a
    /// consumer check the two against each other at load time.
    /// </remarks>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed class PityDocument
    {
        public string? CounterKey { get; set; }

        /// <summary>The consecutive attempt on which the upgrade is forced.</summary>
        public uint Threshold { get; set; }
    }
}
