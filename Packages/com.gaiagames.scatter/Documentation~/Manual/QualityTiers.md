# Quality tiers

Part of the [GPU Scatter manual](../../README.md#documentation).

A quality tier is the set of scatter settings for one class of GPU: how dense the scatter is, how far it goes, which shadows it casts, and the time budgets of the scatter that the debug HUD checks. The whole-frame target is not a scatter setting: it is in the Diagnostics package's Diagnostics Targets assets. Each Unity quality level uses one tier.

## Create a tier

1. **Assets > Create > GaiaGames > Scatter > Scatter Quality**, one asset per GPU class (for example `ScatterQuality_RTX3060Ti`).
2. Set the values below.
3. Give the assets, in the order of **Project Settings > Quality**, to every component that takes a quality list (today: the scatter driver, [Scatter in the debug HUD](DebugHud.md)). Levels past the end of the list use the last asset.

> Today only the budgets are used, by the Scatter group of the debug HUD. The scatter itself will read the content settings and size its GPU memory from them at startup.

## Settings

**Content**

| Setting | Unit | Meaning |
|---|---|---|
| Density Multiplier | 0 to 4 | Multiplies the density of every layer |
| Ring Outer Distances Meters | meters, ascending | Outer distance of each distance band around the camera. Closer bands keep more blades. The last value is the scatter range: nothing is drawn beyond it |
| Max Shadow Mode | Off, Near, All | Highest shadow setting any layer may use: no shadows, the closest blades only, or all blades |
| Generation Budget Chunks Per Frame | chunks | How many areas of the world may get new blades in one frame. Lower: smoother frames, slower to fill in |

**Budgets**, shown in red in the Scatter group of the HUD when a value is over them

| Setting | Unit | Compared with |
|---|---|---|
| Scatter Gpu Budget Ms | ms | All GPU work of the scatter (not checked yet: the HUD has no scatter GPU total before the pipeline exists) |
| Generation Gpu Budget Ms | ms | Blade generation in any single frame |
| Scatter Cpu Main Budget Ms | ms | Scatter work on the main thread |

## Starting values

| Setting | RTX 3060 Ti class | RTX 5070 Ti class |
|---|---|---|
| Density multiplier | 0.75 | 1 |
| Ring outer distances (m) | 30, 80, 200 | 30, 80, 200 |
| Max shadow mode | All | All |
| Generation budget (chunks per frame) | 2 | 4 |
| Scatter GPU budget (ms) | 2.5 | 2 |
| Generation GPU budget (ms) | 0.4 | 0.3 |
| Scatter CPU main budget (ms) | 0.5 | 0.5 |
