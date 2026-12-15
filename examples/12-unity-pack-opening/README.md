# 12 — Unity pack opening

A pack-opening game in Unity 6.7 (Universal Render Pipeline), on the same two sets and boosters as
[example 11](../11-blazor-pack-opening). Every texture, mesh, shader effect and particle is made in
code; the project has no art assets.

1. **Choose a booster.** Gloomwood (a moonlit forest) or Skyreach (open sky over cloud).
2. **Tear it.** Click and hold the foil pack. It shudders and glows as it charges, then bursts.
3. **Reveal.** The cards spin out face down. Rares glow before you turn them; mythics and secrets
   tremble, come forward, slow time and flash. Commons just flip.
4. **Play with the pack.** Drag cards around, right-drag to orbit, scroll to zoom, hover for how the
   engine produced each card. Space opens the next pack.

## Run it

Requirements:

- Unity **6000.7.0f1**.
- The .NET SDK (`dotnet` on the PATH): the editor uses it to build the library.
- Only for IL2CPP player builds: Unity's *Windows Build Support (IL2CPP)* module and Visual Studio's
  *Desktop development with C++* workload. [platforms/unity-smoke](../../platforms/unity-smoke/README.md)
  says how to add them.

In Unity Hub: *Add > Add project from disk*, pick this folder, open it, press Play.

The first open takes a few minutes. Unity imports its packages, then the editor builds the library
with `dotnet publish` and copies the DLLs into `Assets/Plugins/Fortuitous`. It does this again
whenever the library source is newer than the DLLs. Then it makes the render pipeline asset and the
scene, and opens the scene.

To build a player without opening the editor (PowerShell; Windows has it built in):

```powershell
./examples/12-unity-pack-opening/Build.ps1 -Run          # IL2CPP, Build/Windows-IL2CPP
./examples/12-unity-pack-opening/Build.ps1 -Run -Mono    # Mono: faster to build
./examples/12-unity-pack-opening/Build.ps1 -Demo         # play two openings unattended
```

`-Demo` opens a mythic from Gloomwood and a secret from Skyreach, saves a screenshot of each stage to
`Build/Screens`, and quits.

| Key | |
|---|---|
| Hold mouse on the pack, or hold Space | Charge and tear |
| Click a card · Space | Reveal it · reveal the rest, rarest last |
| Drag · right-drag · scroll | Move a card · orbit · zoom |
| 1 · 2 | Gloomwood · Skyreach (before tearing) |
| P | Duplicate protection on or off |
| Space · Enter | Next pack |

## Where the library is

All of it is in [`Assets/Example/Scripts/GameState.cs`](Assets/Example/Scripts/GameState.cs). The other
scripts are presentation and never call Fortuitous.

- **Plugin DLLs, not a package.** Unity does not read NuGet. The editor publishes
  `src/Fortuitous.Json` into `Assets/Plugins/Fortuitous`, which brings `Fortuitous.dll` and the
  `System.Text.Json` closure with it. They load beside URP's own Burst and Collections packages
  without conflict. The game's scripts compile only once `FORTUITOUS_PLUGINS` is defined. The
  editor defines it after the copy, so a fresh clone never shows compile errors for missing DLLs
  (`Assets/Example/Editor/PluginSync`).
- **Content is JSON.** `Resources/content.json` is example 11's catalogue and packs, written by
  `JsonContent.Write`. `JsonContent.Read` uses the source-generated serializer, which is what keeps
  loading safe under IL2CPP, where reflection-based serialization is stripped.
- **One `SeedSource`, one generator per opening.** Every opening gets a fresh
  `Xoshiro256StarStar` seeded from the source. The source is the shared thing; a generator never is.
- **The collection is an `ICardCollection`**, read once per pool by the engine. Pity counters come
  in on the `OpeningContext` and go out on `UpdatedPityCounters`. The context carries a content id,
  and the HUD shows it with the seed and algorithm from the replay record.
- **The pack is committed before the first card moves.** Reveal order, the build-up and the
  "rarest last" of *reveal all* are presentation; nothing the player does during the reveal can
  change what is in the pack.
- **Rarity is a label.** `GameState.Rank` orders tiers by the catalogue's ladder for drama, and
  decides for itself that the off-ladder `secret` tier is the most dramatic.
- **Consumer data in a side table.** Card paintings, type lines and flavour live in
  `CardDesigns.cs`, keyed by card id. Core never sees them.

## Project files

Only `Assets/Example`, `Packages/manifest.json` and `ProjectSettings/ProjectVersion.txt` are checked
in. Unity regenerates everything else. Because `ProjectSettings` is not checked in,
`Assets/Example/Editor/Example12Setup.cs` makes the URP asset, the scene and the player settings the
first time the editor opens the project (*Fortuitous > Rebuild example setup* runs it again; *Fortuitous > Update library DLLs* rebuilds
the library).
