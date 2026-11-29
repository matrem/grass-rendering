# GaiaGames GPU Scatter (`com.gaiagames.scatter`)

GPU-driven procedural scatter (grass, flowers, moss, small rocks, bushes) for URP Forward+. Blades are generated and culled on the GPU and drawn with BatchRendererGroup indirect draws; the CPU only manages chunks and submits a fixed number of draws.

The package has **no dependency on any terrain code**: a terrain connects through a small adapter. It is developed in the `grass-rendering` prototype and is meant to be imported as is into the production project.

> **Status: version 0.3.0, prototype.** Code: assemblies `GaiaGames.Scatter.*`, namespace `GaiaGames.Scatter`. What a project can use today: the **quality tier** settings and the scatter rows of the debug HUD (the HUD itself is the `com.gaiagames.diagnostics` package). The scatter itself (chunks, generation, layers, terrain adapter) comes with the next phases of the prototype. The package also holds the Phase 1 test code (`Runtime/Rendering/Spike`, `Shaders/Spike`), which will be removed: do not build on it.

## Requirements

| | |
|---|---|
| Unity | 6000.6 or later |
| Render pipeline | URP 17.6, **Forward+** renderer (the scatter shaders use the Forward+ light path) |
| Graphics API | Compute shaders required: Direct3D 12 or Vulkan |
| Dependencies | `com.gaiagames.diagnostics` 0.1.0 (debug HUD, timings), `com.unity.render-pipelines.universal` 17.6.0, `com.unity.modules.uielements` |
| Optional | `com.unity.inputsystem`: when installed, the keys of the test code use the Input System |
| Graphics Settings | **BatchRendererGroup Variants = Keep All**. The default removes the shader variants BRG draws with when Entities Graphics is not installed: players then draw nothing correct |
| Player Settings | **Frame Timing Stats** enabled (debug HUD). "Strict shader variant matching" recommended: a missing shader variant then shows as the error shader instead of a silent fallback |

## Installation

1. Copy the `com.gaiagames.diagnostics` and `com.gaiagames.scatter` folders into the `Packages` folder of the project (embedded packages), or use **Window > Package Manager > + > Install package from disk** and select the `package.json` of each, diagnostics first.
2. Set the Graphics Settings and Player Settings of the table above.
3. Create the quality tiers of your target GPUs ([Quality tiers](Documentation~/Manual/QualityTiers.md)).

## Quick start

1. **GameObject > GaiaGames > Debug HUD** adds the debug HUD to the open scene ([Diagnostics package](../com.gaiagames.diagnostics/README.md)).
2. Give that HUD and your quality tier assets to the scatter driver (today only the test code of the spike scene): the scatter adds its own group to the HUD ([Scatter in the debug HUD](Documentation~/Manual/DebugHud.md)).
3. Press Play: **F1** shows or hides the HUD, **F2** starts or stops CSV recording.

## Documentation

- **[API reference](Documentation~/Api/README.md)**: every public type and member, generated from the code comments.
- **Manual**, by task:

| To... | Read |
|---|---|
| See the scatter timings in the debug HUD and its CSV | [Scatter in the debug HUD](Documentation~/Manual/DebugHud.md) |
| Set the content settings and the budgets of each GPU class | [Quality tiers](Documentation~/Manual/QualityTiers.md) |

## What the package guarantees

- No managed allocation per frame in its per-frame code.
- No GPU readback that waits in the frame; only non-blocking debug statistics.
- No reference to terrain code or to anything outside the package.

---

Maintaining or extending the package? Start at [Documentation~/Internals/README.md](Documentation~/Internals/README.md).
