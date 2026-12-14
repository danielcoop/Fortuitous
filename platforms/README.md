# Device smoke tests

Unity and Godot are primary targets (ARCHITECTURE §9), and the failures that matter there only
show up in a device build. IL2CPP and AOT strip the metadata that reflection relies on, and nothing
in CI can run an engine. These projects are the manual check that ROADMAP M10 requires before
`1.0.0`.

| Folder | What it is |
|---|---|
| [`shared/`](shared) | The check itself: a `netstandard2.1` library that loads the golden content (embedded), opens packs for seeds 0–7, and compares them card for card with `booster-fresh.golden.txt`. Also reads provenance, writes the content back out, and checks `SeedSource` |
| [`unity-smoke/`](unity-smoke/README.md) | Unity IL2CPP, managed stripping High. **The one M10 needs.** One script builds and runs it |
| [`godot-smoke/`](godot-smoke/README.md) | Godot 4 NativeAOT export. Ready, but not currently expected to be used |

Every engine runs the same compiled check. `Fortuitous.Tests` references it too, and
`DeviceSmokeCheckTests` runs it on every build and checks its expected cards against the golden
file. So a device pass means the device reproduced the desktop's openings, and the expectations
cannot have been edited to match.

None of these are in `Fortuitous.slnx`.
