# Typed constants from a content document

`Fortuitous.Generators` reads your JSON content document at compile time and turns every name in it
into a typed constant. You stop writing ids by hand, autocomplete lists your cards, and removing a
card from the document breaks the build at every line that still mentions it.

The value types on their own stop you passing a set id where a rarity belongs. They cannot stop you
misspelling one: `new Rarity("mythc")` is a perfectly valid rarity. This is the part that does.

## Setting it up

```
dotnet add package Fortuitous.Generators --prerelease
```

```xml
<ItemGroup>
  <AdditionalFiles Include="content.json" />
</ItemGroup>
```

```csharp
using Fortuitous.Generators;

[FortuitousContent("content.json")]
internal static partial class Content { }
```

The class is yours: its name, namespace and accessibility are whatever you declare. It must be
`partial`, top-level and not generic. If two files share a name, give more of the path:
`[FortuitousContent("sets/content.json")]`.

The package is an analyzer. It adds nothing to your build output, and the generated code is plain
fields with no reflection, so AOT builds need nothing extra.

## What you get

| Class | Holds | From |
|---|---|---|
| `Content.Sets` | `SetId` | `sets[].id` |
| `Content.Cards` | `CardId` | `cards[].id`, and every generated variant |
| `Content.Rarities` | `Rarity` | the ladder in order, then any other tier a card uses |
| `Content.Variants` | `VariantDescriptor` | card and generated variants |
| `Content.Tags` | `Tag` | `tags` |
| `Content.PityCounters` | `PityCounterKey` | every tier of every upgrade chain |
| `Content.Packs` | `string` | `packs[].name`, for `LoadedContent.TryGetPack` |

A class with nothing to hold is not generated.

## How names are made

From the **id**, never the display name: ids never change, and several printings share one display
name. The display name is in the documentation comment, so it still shows in autocomplete.

| Id | Constant | Why |
|---|---|---|
| `ember-001-foil` | `Ember001Foil` | anything that is not a letter or digit starts a new word |
| `set1-11`, `set11-1` | `Set1_11`, `Set11_1` | an underscore keeps two numbers apart |
| `0192f5c3` | `_0192f5c3` | a C# name cannot start with a digit |
| `cards` | `Cards_` | a member cannot share its class's name |

**Two ids that would get the same name get none**, and a warning names both. Choosing one would mean
that adding a card could silently point an existing constant at a different one.

These rules are part of the package's contract: changing how a name is made breaks every consumer's
build, so it is a major version ([VERSIONING.md](VERSIONING.md)).

## What it reports

| Id | Severity | Meaning |
|---|---|---|
| `FORT001` | Error | The document is not an additional file, or more than one matches |
| `FORT002` | Error | The document is not readable JSON; points at the line |
| `FORT003` | Warning | A name has no constant, and why |
| `FORT004` | Error | The marked class cannot hold constants |

It reads names and judges nothing else. Whether the content is *good* is still the loader's question,
answered when the document loads.

## Unity

> **Not yet run in Unity.** What follows is from Unity's documentation. The generator is built
> against the compiler version Unity 6 asks for and emits C# 8, but no editor has loaded it yet.

Unity reads neither NuGet packages nor `AdditionalFiles`, so both halves are done by hand:

1. Put `FortuitousGenerators.dll` (from the package's `analyzers/dotnet/cs` folder) under `Assets`.
   In its import settings, untick **Any Platform**, **Editor** and **Standalone**, and give it the
   asset label `RoslynAnalyzer`, spelt exactly so.
2. Unity passes a file to a generator by its name. Call the document
   `content.FortuitousGenerators.additionalfile`, and use that full name in the attribute. The part
   before the first dot must not contain one.

The assembly is `FortuitousGenerators`, without the package's dot, because of that naming rule.
