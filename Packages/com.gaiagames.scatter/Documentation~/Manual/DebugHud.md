# Scatter in the debug HUD

Part of the [GPU Scatter manual](../../README.md#documentation).

The debug HUD comes from the **Diagnostics** package (`com.gaiagames.diagnostics`): frame times, GC allocation, URP pass times and CSV recording are described in its [Debug HUD manual](../../../com.gaiagames.diagnostics/Documentation~/Manual/DebugHud.md). The scatter adds one group, **Scatter**, to that HUD, and its columns to the CSV.

## Connect the scatter to the HUD

1. Add the HUD: **GameObject > GaiaGames > Debug HUD**.
2. On the scatter driver, assign:
   - **Hud**: the Debug Hud of the scene. Empty: the scatter shows nothing;
   - **Tiers Per Quality Level**: one quality tier asset per Unity quality level, in the order of **Project Settings > Quality** ([Quality tiers](QualityTiers.md)). The budgets of the current tier are shown in red. Levels past the end of the list use the last asset.

Today the only scatter driver is the test code of the spike scene (`ScatterSpike`); the scatter pipeline of the next phases connects the same way.

The whole-frame target (frame time, 99th percentile, CPU and GPU) is not a scatter setting: it is in the HUD's **Diagnostics Targets** assets.

## What the Scatter group shows

| Value | Meaning | Red when over |
|---|---|---|
| CPU main | Scatter work on the main thread, this frame | Scatter Cpu Main Budget Ms of the tier |
| generation | GPU time of blade generation | Generation Gpu Budget Ms of the tier |
| cull | GPU time of the cull | - |
| Status lines | State and keys of the driver (the spike: draw settings, visible blades, overflow) | Overflow > 0 |

"-" means not measured, or not built yet. The GPU time of depth, colour, shadows and motion vectors is in the HUD's **URP passes** group: whole passes, scatter and everything else.

## CSV columns

After the Frame and URP passes columns: `scatterCpuMainMs`, `generationGpuMs`, `cullGpuMs`. An empty cell means "not measured".
