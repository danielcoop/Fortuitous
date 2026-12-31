# Unity and Godot

Fortuitous targets `netstandard2.1` so that Unity and Godot developers can use it. The cost is newer .NET
features: `Guid.CreateVersion7()`, `Random.Shared`, generic math and recent performance APIs. This page
says what is tested and what is not. `Fortuitous.Storage` is the exception: it needs .NET 10, and is for
servers and desktop apps.

Unity runs a .NET Standard 2.1 API profile (Unity 6's CoreCLR work is still landing) and Godot 4.2+
targets .NET 8. Both consume `netstandard2.1` assemblies. Neither can consume `net10.0`.

---

## What CI verifies on every run

Three things, all in `PlatformConsumptionTests` and `tests/Fortuitous.Consumer.NetStandard21`.

### The API compiles in a `netstandard2.1` project

`tests/Fortuitous.Consumer.NetStandard21` is a `netstandard2.1` library pinned to **`LangVersion
8.0`** with `ImplicitUsings` and `Nullable` disabled. It uses the whole public API: building a
catalogue, filtering pools on all four axes, opening a pack with a full context, loading and writing
JSON, implementing `ICardCollection`, and asserting through `Fortuitous.Scenarios`.

It has no tests of its own: **if it compiles, it passes.** The test suite targets `net10.0`, so it would
not notice an API that needs something newer, such as an `init`-only setter that a C# 8 caller cannot
set. C# 8 is what a `netstandard2.1` project gets by default, so callers need nothing newer. (*Building*
the library itself needs `LangVersion` 9 or higher.)

The test project references it, so it is compiled on every `dotnet test`, and
`The_netstandard21_consumer_is_built_alongside_the_tests` fails if that reference is removed.

### The assemblies stay inside the profile

- Every runtime assembly except `Fortuitous.Storage` has the `TargetFrameworkAttribute`
  `.NETStandard,Version=v2.1`. A retarget to
  `net8.0` would look harmless in CI and exclude the primary audience.
- None of them references anything outside `netstandard`, `System.Text.Json` (and its transitive
  `System.Text.Encodings.Web`), and its own siblings. With one more dependency, an assembly could still
  say `netstandard2.1` and fail to load on the device.

### Serialization never falls back to reflection

IL2CPP and Godot's AOT export strip the metadata that reflection-based serialization depends on. A
reflection path works in the editor and throws on the device, which is why ARCHITECTURE §9 makes source
generation a design constraint.

The fallback is silent. If an options object loses its generated resolver, `System.Text.Json` substitutes
the reflection-based one on first use, and every desktop test still passes. So every setting goes on
`[JsonSourceGenerationOptions]`, and each call names a generated `JsonTypeInfo`.

Three tests check this:

| Test | Checks |
|---|---|
| `Json_serialization_never_falls_back_to_reflection` | After a real read and write, the resolver actually in use is a `JsonSerializerContext` and not `DefaultJsonTypeInfoResolver`. Checked **after** the work, because the substitution happens on first use, not at configuration |
| `The_json_package_declares_its_serializer_settings_on_the_attribute` | A source audit: nothing in `src/Fortuitous.Json` constructs its own `JsonSerializerOptions` |
| `Every_schema_type_has_a_generated_type_info` | Every `*Document` type has generated type info, so none falls through |

## What CI cannot verify

Neither engine runs in CI: Unity needs a licensed editor and Godot needs its export templates, and the
failures that matter, from IL2CPP stripping and AOT trimming, appear only in a **device build**, not in
either editor. The checks below are manual.

### Unity

> **Last checked 2026-12-31: Unity 6000.7.0f1, IL2CPP, managed stripping High, Windows x64 player,
> with the `1.0.0-rc.4` packages.** It used constants from `Fortuitous.Generators`, loaded content and
> prices from JSON, wrote the content and read it back, opened packs, numbered a copy with
> `Fortuitous.Minting`, and paid with `Fortuitous.Economy`. The same check passed in the editor.
>
> On 2026-12-14, packs for seeds 0–7 matched the desktop golden file card for card, on IL2CPP and Mono.
>
> **A phone has not been run.** Android and iOS share the IL2CPP conversion from C# to C++, but not the
> CPU or OS.

[Example 12](https://github.com/danielcoop/Fortuitous/tree/main/examples/12-unity-pack-opening) is the quickest check: it builds an IL2CPP player
that opens packs with this commit's DLLs.

```powershell
./examples/12-unity-pack-opening/Build.ps1 -Run
```

**It does not load JSON or compare its packs with expected ones.** If your game loads content from JSON,
check that in a project of your own:

1. Unity 2021.2+ (2022 LTS or newer recommended), any render pipeline.
2. Drop `Fortuitous.dll`, `Fortuitous.Economy.dll`, `Fortuitous.Json.dll`, and `System.Text.Json.dll`
   with its transitive dependencies into `Assets/Plugins/`. NuGetForUnity handles the dependency
   closure; by hand you will need `System.Text.Encodings.Web` too.
3. Player Settings → **Scripting Backend: IL2CPP**, **Managed Stripping Level: High**. Low stripping
   hides the failures you are looking for.
4. Build and run **on the device**. The editor uses Mono, where reflection always works.
5. Exercise: load a content document, open a pack, read provenance off the result, and write the
   catalogue back out. If serialization has fallen back to reflection, the load throws here.

### Godot — not verified

**No Godot export is planned for `1.0.0`**, because Unity is the engine users are expected on.
`netstandard2.1` and the source-generated serializer are exactly what Godot's .NET 8 runtime and its AOT
export need, so it should work. But nobody has run it.

### When to run it

Before tagging a release, and after any change to `Fortuitous.Json`'s serialization setup or to a
project's target framework. Record the engine version, scripting backend, stripping level and device
with the result, so that someone else can repeat it.

## If you are integrating and something fails

- **`JsonException` or a missing-metadata error on load, on device only.** The reflection fallback
  described above, or a schema type without generated type info. Run the three tests above first. If
  they pass and the device fails, the problem is your stripping configuration, not the loader.
- **The assembly will not load at all.** Check the dependency closure: `System.Text.Json` needs
  `System.Text.Encodings.Web` alongside it, and Unity will not fetch it for you.
- **A compile error mentioning a language feature.** File it. The public API is meant to be callable
  from C# 8, and `tests/Fortuitous.Consumer.NetStandard21` is where the missing case belongs.
