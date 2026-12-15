# Unity device smoke test

A Unity project that runs the [shared smoke check](../README.md) in an **IL2CPP player with managed
stripping set to High**: the build PLATFORMS.md says must happen before `1.0.0`. The opened cards
must match the desktop golden file card for card.

## You need

- **Unity 6 LTS** (2021.2+ should work) installed through Unity Hub 3.x, signed in with a licence
  (Personal is fine).
- For the default Windows target:
  - the Hub module **Windows Build Support (IL2CPP)**;
  - Visual Studio's **Desktop development with C++** workload, which IL2CPP uses to compile its
    generated C++.
- For Android instead: the Hub module **Android Build Support**, with its SDK, NDK and OpenJDK, and
  a phone to install the APK on.
- The .NET SDK, to build the DLLs.

## Run it

```powershell
./platforms/unity-smoke/Run-UnitySmoke.ps1                 # Windows IL2CPP: builds, runs, exit code 0 = pass
./platforms/unity-smoke/Run-UnitySmoke.ps1 -Target Android # builds an APK to install yourself
./platforms/unity-smoke/Run-UnitySmoke.ps1 -Unity "D:/Unity/6000.0.30f1/Editor/Unity.exe"
./platforms/unity-smoke/Run-UnitySmoke.ps1 -Mono                    # diagnostic, see below
```

`-Mono` builds with the Mono backend, for a machine that lacks the IL2CPP module or the C++
workload. Managed stripping is still High and the DLLs still load in a real player, so it checks
the plugin setup and the dependency closure. It is **not** an IL2CPP build and does not satisfy
M10.

The script:

1. Publishes `platforms/shared` into `Assets/Plugins/Fortuitous`. That is this commit's
   `Fortuitous.dll`, `Fortuitous.Json.dll` and the `System.Text.Json` dependency closure, which
   Unity will not fetch for you.
2. Runs Unity in batch mode, calling `BuildSmoke.Windows` (or `.Android`). This applies IL2CPP,
   High stripping and the .NET Standard profile in code on every build, so a build can never
   quietly run on Mono or low stripping.
3. Windows only: runs the player headless with `-quit-when-done`, prints the report, and exits
   with the player's code.

The first run imports the project and compiles IL2CPP, so it takes several minutes. Logs go to
`Build/Logs/`. The editor also gets a **Fortuitous** menu with the same two builds.

## Record the result

The report's first line gives the facts PLATFORMS.md asks for: Unity version, platform, CPU, device
model, player vs editor, and backend (it must say **IL2CPP**). The `[smoke-build]` line gives the
stripping level. Write them into ROADMAP M10 along with the commit.

## If it fails

- **The build fails importing a plugin, with "multiple precompiled assemblies".** A package in
  the project already ships one of the `System.*` DLLs. Delete the duplicate from
  `Assets/Plugins/Fortuitous`. This project's manifest is deliberately minimal to avoid it.
- **"content loads" fails with a missing-metadata error.** This is the failure this test exists for:
  serialization fell back to reflection, or IL2CPP stripped generated metadata. Check
  PLATFORMS.md's three tests first.
- **The player exits before printing a report.** The assemblies failed to load. Look for a
  `FileNotFoundException` naming a `System.*` assembly in `Build/Logs/player-Windows-IL2CPP.log`.

## Checked so far (2026-12-14)

- **Unity 6.7 (6000.7.0f1), IL2CPP player, managed stripping High, Windows x64 (AMD Ryzen 9
  5900X): all six checks pass**, with exit code 0. This is the ROADMAP M10 build.
- The same with the Mono backend (`-Mono`): all six pass.
- The project imports and the scripts compile with no errors, and the 12 plugin DLLs load without
  duplicate-assembly conflicts.
- The shared check also passes in a fully trimmed, self-contained .NET 10 publish with
  reflection-based JSON switched off, with zero trim warnings.
- **Not run:** a phone. Android and iOS use the same IL2CPP conversion from C# to C++ that this
  build exercised, but they target a different CPU and OS.

Two things the first IL2CPP run found:

- Unity refuses to build IL2CPP into a folder that holds a Mono build, so each backend now has its
  own output folder (`Build/Windows-IL2CPP`, `Build/Windows-Mono`).
- Unity Hub 4 has no command-line module installer of its own. The Unity CLI it installs does,
  inside the Hub's Store-app storage:
  `%LOCALAPPDATA%\Packages\UnityTechnologies.UnityHub_*\LocalCache\Local\Unity\bin\unity.exe install-modules --editor-version 6000.7.0f1 -m windows-il2cpp`.

## Project files

Only the scripts, `Packages/manifest.json` and `ProjectSettings/ProjectVersion.txt` are committed.
Unity regenerates everything else. Both committed files matter:

- **Without `ProjectVersion.txt`, Unity 6.7 treats the folder as a new project** and replaces the
  manifest with its default template, about 30 packages. Some of those ship their own copies of
  the `System.*` DLLs.
- **The manifest needs a negation in the root `.gitignore`.** The root file ignores every
  `packages/` folder, NuGet's convention, and that pattern also matches Unity's `Packages/`.

Opening the project in a different Unity version upgrades it in place. Commit the new
`ProjectVersion.txt` only if you mean to move the check to that version.
