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
./platforms/unity-smoke/Run-UnitySmoke.ps1                 # Windows: builds, runs, exit code 0 = pass
./platforms/unity-smoke/Run-UnitySmoke.ps1 -Target Android # builds an APK to install yourself
./platforms/unity-smoke/Run-UnitySmoke.ps1 -Unity "D:/Unity/6000.0.30f1/Editor/Unity.exe"
```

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
  `FileNotFoundException` naming a `System.*` assembly in `Build/Logs/player-Windows.log`.

## Checked without Unity (2026-12-14)

The plugin set publishes cleanly (12 DLLs), and the script parses under Windows PowerShell 5.1. The
shared check passes in a fully trimmed, self-contained .NET 10 publish with reflection-based JSON
switched off, with zero trim warnings. The Unity scripts themselves have **not** been compiled: there
was no editor to compile them against.
