# GaiaGames Diagnostics (`com.gaiagames.diagnostics`)

An in-game debug HUD for URP projects. It shows how long each frame takes (CPU, GPU, 99th percentile, worst frame), the managed memory allocated in the frame, and the GPU time of URP's passes. Values over the targets of the current quality level are shown in red. The same values can be recorded to a CSV file, one row per frame.

Other systems add their own values: a **HUD section** is a small class that adds one group to the HUD and its columns to the CSV. The GPU Scatter package (`com.gaiagames.scatter`) uses one for its timings.

> **Status: version 0.1.0, prototype.** Developed in the `grass-rendering` prototype.

## Requirements

| | |
|---|---|
| Unity | 6000.6 or later |
| Render pipeline | URP 17.6 (the pass timings read URP's profiler markers) |
| Dependencies | `com.unity.render-pipelines.universal` 17.6.0, `com.unity.modules.uielements` |
| Optional | `com.unity.inputsystem`: when installed, the HUD keys use the Input System; otherwise the legacy Input Manager |
| Player Settings | **Frame Timing Stats** enabled, so the HUD can read CPU and GPU times in players |

## Installation

1. Copy the `com.gaiagames.diagnostics` folder into the `Packages` folder of the project (embedded package), or use **Window > Package Manager > + > Install package from disk** and select `package.json`.
2. Enable **Player Settings > Frame Timing Stats**.

## Quick start

1. **GameObject > GaiaGames > Debug HUD** adds the HUD to the open scene.
2. Optional: create one **Diagnostics Targets** asset per class of hardware and fill **Targets Per Quality Level** of the **Debug Hud** component ([Debug HUD: targets](Documentation~/Manual/DebugHud.md#targets)).
3. Press Play: **F1** shows or hides the HUD, **F2** starts or stops CSV recording.

## Documentation

- **[API reference](Documentation~/Api/README.md)**: every public type and member, generated from the code comments.
- **Manual**, by task:

| To... | Read |
|---|---|
| Show frame timings in game, set the targets, record a CSV, read the values | [Debug HUD](Documentation~/Manual/DebugHud.md) |
| Add your own values to the HUD and the CSV | [Debug HUD: add your own section](Documentation~/Manual/DebugHud.md#add-your-own-section) |

## What the package guarantees

- No managed allocation per frame while sampling and recording. Building the text allocates a little, at the HUD refresh rate, only while the HUD is visible.
- A hidden HUD that does not record costs nothing: it only checks its keys (panel off, recorders released, sections deactivated).
- No GPU readback: the GPU times come from Unity's profiler, a few frames late.

---

Maintaining or extending the package? Start at [Documentation~/Internals/README.md](Documentation~/Internals/README.md).
