# Unity and Godot

Fortuitous targets `netstandard2.1` so that you can use it in Unity and Godot. Unity runs a .NET Standard 2.1 API
profile (Unity 6's CoreCLR work is still landing) and Godot 4.2+ targets .NET 8, so neither can use a `net10.0`
assembly. `Fortuitous.Storage` is the exception. It needs .NET 10, and is for servers and desktop apps.

Because of this target, the library cannot use some newer .NET features: `Guid.CreateVersion7()`,
`Random.Shared`, generic math and recent performance APIs.

## What CI checks

These checks are in `PlatformConsumptionTests` and `tests/Fortuitous.Consumer.NetStandard21`.

### The public API

`tests/Fortuitous.Consumer.NetStandard21` is a `netstandard2.1` library pinned to **`LangVersion
8.0`** with `ImplicitUsings` and `Nullable` disabled. It uses the whole public API: building a
catalogue, filtering pools on all four axes, opening a pack with a full context, loading and writing
JSON, implementing `ICardCollection`, and asserting through `Fortuitous.Scenarios`.

It has no tests of its own. **If it compiles, it passes.** The test suite targets `net10.0`, so it would
not notice an API that needs something newer, such as an `init`-only setter that a C# 8 caller cannot
set. C# 8 is what a `netstandard2.1` project gets by default, so callers need nothing newer. (*Building*
the library itself needs `LangVersion` 9 or higher.)

The test project references it, so it is compiled on every `dotnet test`, and
`The_netstandard21_consumer_is_built_alongside_the_tests` fails if that reference is removed.

### Dependencies

- Every runtime assembly except `Fortuitous.Storage` has the `TargetFrameworkAttribute`
  `.NETStandard,Version=v2.1`. Changing it to
  `net8.0` would pass the other tests and shut out Unity.
- None of them references anything outside `netstandard`, `System.Text.Json` (and its transitive
  `System.Text.Encodings.Web`), and its own siblings. With one more dependency, an assembly could still
  say `netstandard2.1` and fail to load on the device.

### Serialization

IL2CPP and Godot's AOT export remove the metadata that reflection needs. Serializing by reflection works in the
editor and throws on the device, so `Fortuitous.Json` must use source generation (ARCHITECTURE §9).

If an options object loses its generated resolver, `System.Text.Json` switches to reflection on first use without
saying so, and every desktop test still passes. To avoid that, every setting goes on
`[JsonSourceGenerationOptions]`, and each call names a generated `JsonTypeInfo`.

Three tests check this:

| Test | Checks |
|---|---|
| `Json_serialization_never_falls_back_to_reflection` | After a real read and write, the resolver in use is a `JsonSerializerContext` and not `DefaultJsonTypeInfoResolver`. The test checks **after** the work, because the switch happens on first use |
| `The_json_package_declares_its_serializer_settings_on_the_attribute` | Nothing in the source of `src/Fortuitous.Json` creates its own `JsonSerializerOptions` |
| `Every_schema_type_has_a_generated_type_info` | Every `*Document` type has generated type info |

## Manual checks

Neither engine runs in CI, because Unity needs a licensed editor and Godot needs its export templates. Problems
caused by IL2CPP stripping and AOT trimming only appear in a **device build**, so running in the editor is not
enough.

### Unity

> **Last checked 2026-12-31: Unity 6000.7.0f1, IL2CPP, managed stripping High, Windows x64 player,
> with the `1.0.0-rc.4` packages.** It used constants from `Fortuitous.Generators`, loaded content and
> prices from JSON, wrote the content and read it back, opened packs, numbered a copy with
> `Fortuitous.Minting`, and paid with `Fortuitous.Economy`. The same check passed in the editor.
>
> On 2026-12-14, packs for seeds 0–7 matched the desktop golden file card for card, on IL2CPP and Mono.
>
> **It has not been tested on a phone.** Android and iOS share the IL2CPP conversion from C# to C++, but not the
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
   closure. If you do it by hand, you need `System.Text.Encodings.Web` too.
3. Player Settings → **Scripting Backend: IL2CPP**, **Managed Stripping Level: High**. Low stripping
   hides the failures you are looking for.
4. Build and run **on the device**. The editor uses Mono, where reflection always works.
5. In the build, load a content document, open a pack, read where each card came from, and write the
   catalogue back out. If serialization has fallen back to reflection, the load throws here.

### Godot

**Nobody has tested Fortuitous in Godot.** It should work, because Godot's .NET 8 runtime can use `netstandard2.1`
and its AOT export needs a source-generated serializer. No test is planned, because we expect most users to be on
Unity.

### When to run these checks

Run them before tagging a release, and after any change to `Fortuitous.Json`'s serialization setup or to a
project's target framework. Record the engine version, scripting backend, stripping level and device
with the result, so that someone else can repeat them.

## Troubleshooting

- **`JsonException` or a missing-metadata error on load, only on the device.** Either the serializer has switched to
  reflection, as described above, or a schema type has no generated type info. Run the three tests above first. If
  they pass and the device still fails, the problem is your stripping configuration.
- **The assembly will not load at all.** Check its dependencies. `System.Text.Json` needs
  `System.Text.Encodings.Web` beside it, and Unity will not fetch it for you.
- **A compile error that mentions a language feature.** Please [report
  it](https://github.com/danielcoop/Fortuitous/issues/new/choose). You should be able to call the public API from
  C# 8. The missing case belongs in `tests/Fortuitous.Consumer.NetStandard21`.
