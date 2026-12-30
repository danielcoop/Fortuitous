# Unity and Godot

`netstandard2.1` is the single most expensive decision in this library. It costs
`Guid.CreateVersion7()`, `Random.Shared`, generic math, and every modern BCL performance feature,
permanently, in exchange for one thing: Unity and Godot developers can use it. This page is how
that stays true.

Unity runs a .NET Standard 2.1 API profile (Unity 6's CoreCLR work is still landing) and Godot 4.2+
targets .NET 8. Both consume `netstandard2.1` assemblies. Neither can consume `net10.0`.

---

## What CI verifies on every run

Three things, all in `PlatformConsumptionTests` and `tests/Fortuitous.Consumer.NetStandard21`.

### The API compiles from the profile, not merely against it

`tests/Fortuitous.Consumer.NetStandard21` is a `netstandard2.1` library pinned to **`LangVersion
8.0`** with `ImplicitUsings` and `Nullable` disabled, calling the whole public surface: building a
catalogue, filtering pools on all four axes, opening a pack with a full context, loading and writing
JSON, implementing `ICardCollection`, and asserting through `Fortuitous.Scenarios`.

It asserts nothing at runtime. **It exists to fail to build.** The test suite targets `net10.0` and
therefore cannot notice a public API that quietly requires something newer — a `record` in a
signature, a generic-math constraint, an `init`-only setter a C# 8 caller cannot set. C# 8 is the
version a `netstandard2.1` project gets when nothing overrides it, so that is the floor a consumer
is entitled to. (The library itself needs `LangVersion` 9+ to *build*; that is a different
question from what a caller needs.)

The test project references it, so it is compiled on every `dotnet test`, and
`The_netstandard21_consumer_is_built_alongside_the_tests` fails if that reference is removed.

### The assemblies stay inside the profile

- Every shipped assembly's `TargetFrameworkAttribute` is `.NETStandard,Version=v2.1`. A retarget to
  `net8.0` would look harmless in CI and exclude the primary audience.
- No shipped assembly references anything outside `netstandard`, `System.Text.Json` (and its
  transitive `System.Text.Encodings.Web`), and its own siblings. A dependency picked up by accident
  is how a package stops being consumable without anybody changing its target framework: the
  assembly still says `netstandard2.1`, and it fails to load on the device.

### Serialization never falls back to reflection

IL2CPP and Godot's AOT export strip the metadata that reflection-based serialization depends on. A
reflection path works in the editor and throws on device — the worst possible place to discover it,
which is why ARCHITECTURE §9 calls source generation a v1 design constraint rather than an
optimisation.

> **This regressed once, silently, and the test exists because of it.** `Fortuitous.Json` used to
> configure `JsonSerializerOptions` with `TypeInfoResolver = Default`, in a static initializer on
> the generated context itself. That initializer runs *before* the generator's lazy `Default` is
> populated, so the resolver was assigned `null` — and `System.Text.Json` substitutes the
> reflection-based `DefaultJsonTypeInfoResolver` on first use. Every test passed. Every round trip
> was byte-identical. The package would have failed on the first IL2CPP build. Fixed in M6 by
> putting every setting on `[JsonSourceGenerationOptions]` and naming the generated `JsonTypeInfo`
> at the call site, which has no resolver left to lose.

Three tests now hold that line:

| Test | Checks |
|---|---|
| `Json_serialization_never_falls_back_to_reflection` | After a real read and write, the resolver actually in use is a `JsonSerializerContext` and not `DefaultJsonTypeInfoResolver`. Checked **after** the work, because the substitution happens on first use, not at configuration |
| `The_json_package_declares_its_serializer_settings_on_the_attribute` | A source audit: nothing in `src/Fortuitous.Json` constructs its own `JsonSerializerOptions` |
| `Every_schema_type_has_a_generated_type_info` | Every `*Document` type has generated type info, so none falls through |

## What CI cannot verify

Neither engine runs in CI: Unity needs a licensed editor and Godot needs its export templates, and
the failures that matter — IL2CPP stripping, AOT trimming — only appear in a **device build**, not
in either editor. Everything above is a precondition check. The list below is the actual
verification, and it is manual.

### Unity

> **Verified 2026-12-14: Unity 6000.7.0f1, IL2CPP, managed stripping High, Windows x64 player
> (AMD Ryzen 9 5900X).** All six checks of `platforms/shared` pass. Content loads through the
> source-generated serializer, and packs for seeds 0–7 match the desktop golden file card for card.
> The Mono backend passes too. **A phone has not been run.** Android and iOS share the IL2CPP
> conversion from C# to C++ that this build exercised, but not its CPU or OS.

A ready-made project does all of this in one command:
[platforms/unity-smoke](../platforms/unity-smoke/README.md). It publishes this commit's DLLs and
their dependency closure into `Assets/Plugins`, builds an IL2CPP player with High stripping, runs
it, and checks the opened cards against the desktop golden file. Done by hand, it is:

1. Unity 2021.2+ (2022 LTS or newer recommended), any render pipeline.
2. Drop `Fortuitous.dll`, `Fortuitous.Economy.dll`, `Fortuitous.Json.dll`, and `System.Text.Json.dll` with its transitive
   dependencies into `Assets/Plugins/`. NuGetForUnity handles the dependency closure; by hand you
   will need `System.Text.Encodings.Web` too.
3. Player Settings → **Scripting Backend: IL2CPP**, **Managed Stripping Level: High**. Low stripping
   hides exactly the failures worth finding.
4. Build and run **on device** — not in the editor, which uses Mono and reflects freely.
5. Exercise: load a content document, open a pack, read provenance off the result, and write the
   catalogue back out. If serialization has regressed to reflection, the load throws here and
   nowhere earlier.

### Godot — not verified

**No Godot export is planned for `1.0.0`** (decided 2026-12-14: Unity is the engine users are
expected on). `netstandard2.1` and the source-generated serializer are exactly what Godot's .NET 8
runtime and its AOT export need, so it should work. But nobody has run it, and this page will not
claim more than that. The shared smoke check (`platforms/shared`) is engine-neutral: a Godot
project that references it and calls `SmokeCheck.Run()` is the whole verification, if a Godot user
needs one.

### When to run it

Before tagging a release, and after any change to `Fortuitous.Json`'s serialization setup or to a
project's target framework. Record the result — engine version, scripting backend, stripping level,
device — because "it worked on Unity" without those four facts is not a verification anybody can
act on later.

## If you are integrating and something fails

- **`JsonException` or a missing-metadata error on load, on device only.** The reflection fallback
  described above, or a schema type without generated type info. Check the three tests above
  against your build first — if they pass and the device fails, the problem is stripping
  configuration on your side, not the loader.
- **The assembly will not load at all.** Check the dependency closure: `System.Text.Json` needs
  `System.Text.Encodings.Web` alongside it, and Unity will not fetch it for you.
- **A compile error mentioning a language feature.** File it. The public API is meant to be callable
  from C# 8, and `tests/Fortuitous.Consumer.NetStandard21` is where the missing case belongs.
