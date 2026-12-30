using Fortuitous.Cards;
using Fortuitous.Collections;
using Fortuitous.Opening;
using Fortuitous.Packs;
using Fortuitous.Randomness;

// ---------------------------------------------------------------------------------------------
// 04 — Slots, upgrades and bad-luck protection
//
// Covers: slots and their pools, single and MULTI-TIER upgrades, a pity rule per tier, the
// counters a pack declares, and how provenance reports which tier produced a card.
// ---------------------------------------------------------------------------------------------

var catalogue = new CatalogueBuilder()
    .WithRarityLadder(Tiers.Common, Tiers.Uncommon, Tiers.Rare, Tiers.Mythic)
    .AddSet(Sets.Emberfall, "Emberfall", set => set
        .AddCard(new("ember-001"), "Ember Moth", Tiers.Common)
        .AddCard(new("ember-002"), "Cinder Vole", Tiers.Common)
        .AddCard(new("ember-003"), "Ash Newt", Tiers.Common)
        .AddCard(new("ember-010"), "Kiln Warden", Tiers.Uncommon)
        .AddCard(new("ember-011"), "Flue Serpent", Tiers.Uncommon)
        .AddCard(new("ember-020"), "Forge Herald", Tiers.Rare)
        .AddCard(new("ember-021"), "Slag Colossus", Tiers.Rare)
        .AddCard(new("ember-030"), "Ignis, the First Flame", Tiers.Mythic)
        .AddCard(new("ember-031"), "Vaultwarden", Tiers.Mythic)

        // A "secret" tier, deliberately off the rarity ladder: in real products it is a
        // marketing tier rather than a rank, and nothing should reach it by comparison.
        .AddCard(new("ember-090"), "Ignis, Unbound", Tiers.Secret)
        .AddCard(new("ember-091"), "Vaultwarden, Unsealed", Tiers.Secret))
    .Build();

var builder = new PackDefinitionBuilder(catalogue, "Emberfall Booster");
var emberfall = CardFilter.Any.FromSet(Sets.Emberfall);

var commons = builder.Pool("commons", emberfall.Rarity(Tiers.Common));
var uncommons = builder.Pool("uncommons", emberfall.Rarity(Tiers.Uncommon));
var rares = builder.Pool("rares", emberfall.Rarity(Tiers.Rare));
var mythics = builder.Pool("mythics", emberfall.Rarity(Tiers.Mythic));
var secrets = builder.Pool("secrets", emberfall.Rarity(Tiers.Secret));

Section("One slot, one upgrade: the two-way branch");

// "The rare slot becomes a mythic 1 in 4" — an exact integer ratio, never a float.
var simple = new SlotUpgrade(1, 4, mythics);
Console.WriteLine($"  {simple}");
Console.WriteLine($"    numerator {simple.Numerator}, denominator {simple.Denominator}, " +
                  $"pool '{simple.Pool.Name}'");

Section("Bad-luck protection, on the upgrade that needs guaranteeing");

// The RULE is authored on the pack, because it is part of what the product promises. The
// COUNTER is not: it lives in your storage, arrives on the context, and leaves on the result.
var guaranteed = new SlotUpgrade(1, 4, mythics, new PityRule(Pity.Mythic, threshold: 5));
Console.WriteLine($"  {guaranteed}");
Console.WriteLine("    A threshold of 5 means at most four consecutive misses; the fifth attempt");
Console.WriteLine("    is forced. Thresholds count ATTEMPTS at the rule, not packs.");

Section("Upgrades chain: rare -> mythic -> secret, a guarantee on each tier");

// Each tier's odds are stated RELATIVE TO THE TIER BELOW, which is how a published odds sheet
// reads: "1 in 3" here means one in three mythics, not one in three packs. That relativity is
// exactly what a flat list of tiers could not express unambiguously.
var secretTier = new SlotUpgrade(1, 3, secrets, new PityRule(Pity.Secret, threshold: 4), null);
var mythicTier = new SlotUpgrade(1, 4, mythics, new PityRule(Pity.Mythic, threshold: 5), secretTier);

Console.WriteLine($"  {mythicTier}");
Console.WriteLine();

var pack = builder
    .AddSlots(3, "common", commons)
    .AddSlot("uncommon", uncommons)
    .AddSlot("rare", rares, mythicTier)
    .Build();

Console.WriteLine($"  {pack}");

for (var i = 0; i < pack.Slots.Count; i++)
{
    PackSlot slot = pack.Slots[i];
    var chain = slot.Upgrade is null ? "no upgrade" : slot.Upgrade.ToString();

    Console.WriteLine($"    [{i}] {slot.Name,-9} pool '{slot.Pool.Name}'  {chain}");
}

Section("A pack declares the counter keys it advances");

// Validate these against your storage at load time. A key that does not match what you
// persisted reads as zero misses forever — a guarantee that never arrives, which is
// indistinguishable from bad luck. Core cannot catch it for you: an absent counter is exactly
// what a new player looks like, so it can never be treated as an error.
Console.WriteLine($"  PityCounterKeys: {string.Join(", ", pack.PityCounterKeys)}");
Console.WriteLine();
Console.WriteLine("  Both tiers are listed. A chain-blind consumer check would validate half the");
Console.WriteLine("  keys and pass, while the deeper guarantee silently never fired.");

Section("Opening a box, carrying the counters forward");

// The engine keeps NOTHING between openings. Each result hands back the updated counters and
// the next opening passes them in; ignore them and the guarantee is frozen at its first attempt.
var counters = PityCounters.None;
var random = new Xoshiro256StarStar(seed: 20260831);

Console.WriteLine($"  {"pack",-6}{"rare slot drew",-26}{"tier",-6}{"how",-8}counters after");

for (var i = 1; i <= 24; i++)
{
    var result = PackOpener.Open(
        pack,
        new OpeningContext(CardCollections.Empty, counters),
        random);

    counters = result.UpdatedPityCounters;

    var rare = result.Cards[4];
    var how = rare.UpgradeSource switch
    {
        UpgradeSource.Roll => "roll",
        UpgradeSource.Pity => "PITY",
        _ => "-",
    };

    Console.WriteLine(
        $"  {i,-6}{rare.Card.Name,-26}{rare.UpgradeTier,-6}{how,-8}{Counters(counters)}");
}

Console.WriteLine();
Console.WriteLine("  Read the two counters against each other. 'mythic' moves every pack, because");
Console.WriteLine("  every pack attempts that tier. 'secret' moves only when the mythic tier fires,");
Console.WriteLine("  because a tier is ATTEMPTED only when the tier below it succeeds — so its");
Console.WriteLine("  threshold of 4 counts mythics, not packs.");

Section("What provenance says about a card");

var sample = PackOpener.Open(pack, OpeningContext.Empty, new Xoshiro256StarStar(seed: 7));

// The first slot (nothing fired) and the rare slot (something did) are the contrast; the
// middle three say the same thing as the first.
foreach (OpenedCard opened in new[] { sample.Cards[0], sample.Cards[4] })
{
    Console.WriteLine($"  slot {opened.SlotIndex} '{opened.SlotName}' -> pool '{opened.PoolName}'");
    Console.WriteLine($"      card          {opened.Card.Id} ({opened.Card.Rarity})");
    Console.WriteLine($"      WasUpgraded   {opened.WasUpgraded}");
    Console.WriteLine($"      UpgradeTier   {opened.UpgradeTier}   " +
                      "(0 none, 1 the slot's own upgrade, 2 the tier nested in it)");
    Console.WriteLine($"      UpgradeSource {opened.UpgradeSource}   (of the tier that produced it)");
    Console.WriteLine($"      ToString()    {opened}");
    Console.WriteLine();
}

Console.WriteLine("  The slot keeps its own name; the POOL is the one actually drawn from. That is");
Console.WriteLine("  what lets a product tell a mythic pull from a secret one in its own analytics.");

Section("Rules an upgrade chain refuses to break");

// Two tiers of one chain cannot share a counter: the lower tier firing zeroes it, and the tier
// above writes it again inside the same slot resolution, so it would record neither tier's
// misses. Knowable when the pack is built, therefore reported when the pack is built.
try
{
    _ = new SlotUpgrade(
        1,
        3,
        mythics,
        new PityRule(Pity.Shared, threshold: 4),
        new SlotUpgrade(1, 3, secrets, new PityRule(Pity.Shared, threshold: 4), null));
}
catch (ArgumentException error)
{
    Console.WriteLine($"  two tiers sharing one counter key:");
    Console.WriteLine($"    {Wrap(error.Message.Split(" (Parameter")[0])}");
}

Console.WriteLine();

// Sharing a key between separate SLOTS is deliberate and stays legal: several slots may
// advance one guarantee.
var shared = new PityRule(Pity.AnyMythic, threshold: 6);
var twoSlots = new PackDefinitionBuilder(catalogue, "Two chances")
    .AddSlot("rare a", rares, new SlotUpgrade(1, 4, mythics, shared))
    .AddSlot("rare b", rares, new SlotUpgrade(1, 4, mythics, shared))
    .Build();

Console.WriteLine($"  two SLOTS sharing one counter key: legal, and declared once -> " +
                  $"[{string.Join(", ", twoSlots.PityCounterKeys)}]");
Console.WriteLine("  That pack advances the counter twice per opening, which is what");
Console.WriteLine("  \"attempts, not packs\" means.");

Console.WriteLine();

try
{
    _ = new SlotUpgrade(5, 4, mythics);
}
catch (ArgumentOutOfRangeException error)
{
    Console.WriteLine($"  a numerator above its denominator:");
    Console.WriteLine($"    {Wrap(error.Message.Split(" (Parameter")[0])}");
}

Console.WriteLine();

try
{
    _ = new PityRule(Pity.Mythic, threshold: 1);
}
catch (ArgumentOutOfRangeException error)
{
    Console.WriteLine($"  a threshold of 1:");
    Console.WriteLine($"    {Wrap(error.Message.Split(" (Parameter")[0])}");
}

Console.WriteLine();
Console.WriteLine("Next: 05-collections-and-duplicates.");

static string Counters(PityCounters counters)
{
    if (counters.Keys.Count == 0)
    {
        return "(none)";
    }

    // Keys come back ordinally sorted, so this line is stable across machines.
    return string.Join("  ", counters.Keys.Select(k => $"{k}={counters.MissesFor(k)}"));
}

static void Section(string title)
{
    Console.WriteLine();
    Console.WriteLine($"== {title} ".PadRight(95, '='));
    Console.WriteLine();
}

// Keeps a long message readable in a terminal without depending on its width.
static string Wrap(string text)
{
    var lines = new List<string>();
    var line = string.Empty;

    foreach (var word in text.Split(' '))
    {
        if (line.Length + word.Length > 84)
        {
            lines.Add(line);
            line = string.Empty;
        }

        line = line.Length == 0 ? word : $"{line} {word}";
    }

    lines.Add(line);
    return string.Join("\n    ", lines);
}

/// <summary>Every set, named once.</summary>
static class Sets
{
    public static readonly SetId Emberfall = new("emberfall");
}

/// <summary>Every rarity tier, named once.</summary>
static class Tiers
{
    public static readonly Rarity Common = new("common");
    public static readonly Rarity Uncommon = new("uncommon");
    public static readonly Rarity Rare = new("rare");
    public static readonly Rarity Mythic = new("mythic");
    public static readonly Rarity Secret = new("secret");
}

/// <summary>Persisted counter keys: rename a field freely, never its text.</summary>
static class Pity
{
    public static readonly PityCounterKey Mythic = new("mythic");
    public static readonly PityCounterKey Secret = new("secret");
    public static readonly PityCounterKey Shared = new("shared");
    public static readonly PityCounterKey AnyMythic = new("any-mythic");
}
