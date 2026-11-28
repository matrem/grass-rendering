# GaiaGames GPU Scatter (`com.gaiagames.scatter`)

GPU-driven procedural scatter (grass, flowers, moss, small rocks, bushes) for URP Forward+. Blades are generated and culled on the GPU and drawn with BatchRendererGroup indirect draws; the CPU only manages chunks and submits a fixed number of draws.

The package has **no dependency on any terrain code**: a terrain connects through a small adapter. It is developed in the `grass-rendering` prototype and is meant to be imported as is into the production project.

> **Status: version 0.1.0, prototype.** What a project can use today: the **debug HUD** with CSV recording, the **quality tier** settings, and the GPU timing tools. The scatter itself (chunks, generation, layers, terrain adapter) comes with the next phases of the prototype. The package also holds the Phase 1 test code (`Runtime/Rendering/Spike`, `Shaders/Spike`), which will be removed: do not build on it.

## Requirements

| | |
|---|---|
| Unity | 6000.6 or later |
| Render pipeline | URP 17.6, **Forward+** renderer (the scatter shaders use the Forward+ light path) |
| Graphics API | Compute shaders required: Direct3D 12 or Vulkan |
| Dependencies | `com.unity.render-pipelines.universal` 17.6.0, `com.unity.modules.uielements` |
| Optional | `com.unity.inputsystem`: when installed, the HUD keys use the Input System; otherwise the legacy Input Manager |
| Graphics Settings | **BatchRendererGroup Variants = Keep All**. The default removes the shader variants BRG draws with when Entities Graphics is not installed: players then draw nothing correct |
| Player Settings | **Frame Timing Stats** enabled, so the HUD can read CPU and GPU times in players. "Strict shader variant matching" recommended: a missing shader variant then shows as the error shader instead of a silent fallback |

## Installation

1. Copy the `com.gaiagames.scatter` folder into the `Packages` folder of the project (embedded package), or use **Window > Package Manager > + > Install package from disk** and select `package.json`.
2. Set the Graphics Settings and Player Settings of the table above.
3. Create the quality tiers of your target GPUs ([Quality tiers](Documentation~/Manual/QualityTiers.md)).

## Quick start

1. **GameObject > Scatter > Debug HUD** adds the HUD to the open scene.
2. In its **Scatter Debug Hud** component, fill **Quality Per Level** with your quality tier assets.
3. Press Play: **F1** shows or hides the HUD, **F2** starts or stops CSV recording.

## Manual

| To... | Read |
|---|---|
| Show frame timings in game, record them to CSV, read the values | [Debug HUD](Documentation~/Manual/DebugHud.md) |
| Set the targets and limits of each GPU class | [Quality tiers](Documentation~/Manual/QualityTiers.md) |

## What the package guarantees

- No managed allocation per frame in its per-frame code.
- No GPU readback that waits in the frame; only non-blocking debug statistics.
- No reference to terrain code or to anything outside the package.

---

Maintaining or extending the package? Start at [Documentation~/Internals/README.md](Documentation~/Internals/README.md).
