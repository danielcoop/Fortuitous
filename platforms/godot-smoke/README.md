# Godot device smoke test

A Godot 4 C# project that runs the exercise in [docs/PLATFORMS.md](../../docs/PLATFORMS.md) inside
an exported, AOT-compiled build. It loads a content document, opens packs, reads provenance, writes
the content back out and checks `SeedSource`. The opened cards must match the desktop
**golden file** card for card, so a pass on a device means the device produced the desktop's exact
openings.

It is not part of `Fortuitous.slnx`, and CI cannot run it. `SmokeCheck.cs` is plain C# and is also
compiled into `Fortuitous.Tests` (`DeviceSmokeCheckTests`). That test runs it on every build and
checks its expected cards against `booster-fresh.golden.txt`.

## Run it

You need Godot 4.4+ (**.NET build**), its export templates, and, for a NativeAOT export on Windows,
Visual Studio's *Desktop development with C++* workload, which provides the native linker.

1. Edit the SDK version on the first line of `FortuitousSmoke.csproj` so it matches your editor
   (`Godot.NET.Sdk/4.4.1` as checked in).
2. Open `platforms/godot-smoke/project.godot` in the Godot editor and press **Play** once. The
   window should say `PASS` with six `[pass]` lines. This runs in the editor, which is not the real
   test, but it proves the project is set up.
3. **Project → Export → Windows Desktop → Export Project**. The output goes to
   `build/windows/FortuitousSmoke.exe`.
4. Run the exported build from a terminal:

   ```
   build/windows/FortuitousSmoke.exe --headless -- --quit
   echo $LASTEXITCODE    # 0 = every check passed
   ```

   It prints the same report it shows on screen.

For another target (Linux, macOS, Android, iOS), add a preset in the Export dialog. Keep
`content/*.json` in **Resources → Filters to export non-resource files**, or the load check fails
with a missing file rather than anything Fortuitous did.

## What makes it AOT

During export, `FortuitousSmoke.csproj` sets `PublishAot` for the `ExportDebug`/`ExportRelease`
configurations. Godot's own assemblies are rooted so the engine binding survives trimming. Fortuitous
is deliberately **not** rooted: trimming it the way IL2CPP strips is the point. If your Godot version
handles NativeAOT differently, this property group is the part to adjust. Check the export log for
`Generating native code`.

## Record the result

PLATFORMS.md asks for four facts, without which "it worked on Godot" can't be acted on later. The
report's second line gives the first three:

- Godot version
- OS and CPU architecture
- exported or editor (it must say *exported*)
- device

Write them into ROADMAP M10 along with the commit you ran.

## What has already been checked without Godot

On 2026-12-14, on Windows x64:

- The project compiles against `Godot.NET.Sdk` 4.4.1 from NuGet.
- `SmokeCheck.cs` was run in a fully trimmed, self-contained .NET 10 console publish, which
  switches reflection-based JSON off. All six checks passed with zero trim warnings.

This is the closest check possible without the engine. It is still not a device build.
