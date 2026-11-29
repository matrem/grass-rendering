# Coding rules - GrassRendering

Rules for all code of the project. Goal: code that is coherent, easy to read, and fast, with **zero managed allocation per frame** on the CPU side.
Design section references (e.g. 12.1) point to `GrassPrototype_Design.md`.

Contents: [1. Structure](#1-structure) · [2. Naming and readability](#2-naming-and-readability) · [3. CPU performance and garbage collection](#3-cpu-performance-and-garbage-collection) · [4. GPU and shader code](#4-gpu-and-shader-code) · [5. Unity specifics](#5-unity-specifics) · [6. Documentation](#6-documentation) · [7. Before committing](#7-before-committing)

---

## 1. Structure

- **The packages are the product.** Scatter code lives in `Packages/com.gaiagames.scatter`, the debug HUD and the measuring tools in `Packages/com.gaiagames.diagnostics`. Neither references `Assets` or terrain code. The scatter depends on diagnostics, never the reverse: the diagnostics package knows nothing of the scatter, which adds its values through a HUD section (design 12.1). Prototype-only code (mock terrain, player, test scenes) lives in `Assets`.
- **Assemblies and namespaces start with the company prefix `GaiaGames`**, then the package name, as the package id `com.gaiagames.<package>`: assemblies `GaiaGames.Scatter.Runtime`, `.Editor`, `.Tests`, `.Tests.PlayMode` and `GaiaGames.Diagnostics.Runtime`, `.Editor`, `.Tests`, `.Tests.PlayMode`. The prefix keeps the names unique in any project that imports the packages (two assemblies with the same name do not compile), and keeps `GaiaGames.Diagnostics` apart from `System.Diagnostics`. Prototype code in `Assets` keeps `Prototype` and `Prototype.Editor`. **Namespaces follow folders** under the package namespace: `GaiaGames.Scatter.Chunks`, `GaiaGames.Scatter.Rendering`, `GaiaGames.Scatter.Ground`, `GaiaGames.Scatter.Diagnostics`... Never name a namespace `Debug`: it would hide `UnityEngine.Debug`.
- **Editor menus.** Every entry of a package goes under a **GaiaGames** submenu: **GameObject > GaiaGames** for commands that add something to a scene (priority 10, so they also appear in the Hierarchy's **Create** menu), **Assets > Create > GaiaGames** for assets (`[CreateAssetMenu]`). A package gets its own submenu there only once it has several entries: **GameObject > GaiaGames > Debug HUD**, **Assets > Create > GaiaGames > Diagnostics Targets**, **Assets > Create > GaiaGames > Scatter > Scatter Quality**. An entry keeps the name of its type. Prototype-only tools stay in the **Scatter Prototype** menu.
- **One type per file**, file name = type name.
- **Thin MonoBehaviours.** A MonoBehaviour holds references and settings, and forwards to plain C# classes that do the work. Plain classes are testable in Edit Mode without a scene.
- **One driver per frame.** A single `ScatterSystem` runs the per-frame work in a fixed order (CPU chunk update, uploads, cull dispatch, draw submission). No `Update()` scattered over many components.
- **Settings in ScriptableObjects** (`ScatterLayer`, `ScatterQuality`...). No magic numbers in code: a value that can be tuned is a setting; a value that cannot is a named `const`.
- **One definition of shared data.** Structs read by both C# and HLSL (packed blade, block table entry, layer parameters) are defined once in C# and once in HLSL, in files with the same name, side by side, each pointing to the other in a comment. Their size is checked by a unit test.
- **`public` only for users.** A type or member is `public` only when a project using the package needs it (components, settings assets, the API of the package Manual). Everything else is `internal`; tests reach it through `InternalsVisibleTo` (`Runtime/AssemblyInfo.cs`). Exception: the Phase 1 spike code (`Rendering/Spike`), used by `Prototype.Editor` and replaced in Phase 2.

## 2. Naming and readability

- C#: `PascalCase` types, methods, properties, constants; `camelCase` locals and parameters; `_camelCase` private fields; `s_PascalCase` private static readonly fields (shader IDs, profiler markers); interfaces start with `I`. C# 9 (Unity's version): no file-scoped namespaces.
- Use the **design vocabulary** (section 2): `Chunk`, `Cluster`, `Ring`, `Block`, `Arena`, `PackedBlade`, `Rank`, `GroundPatch`... Never two names for one concept.
- **Units in names** when not obvious: `rangeMeters`, `gpuTimeMs`, `sizeBytes`, `densityPerSquareMeter`.
- Inspector fields: `[SerializeField] private`, with `[Tooltip]` giving the unit and `[Min]`/`[Range]` where it makes sense. `OnValidate` clamps invalid values.
- Short methods with one job. Early returns rather than deep nesting.
- Comments explain **why**. They also explain **what** when the effect is not visible where the code is written (section 6). Non-obvious code points to the design section it implements: `// Design 5.2: keep blades with rank < density.`
- `.editorconfig` at the project root defines formatting and naming; Rider and Visual Studio apply it. Do not fight it.

## 3. CPU performance and garbage collection

**Rule: the steady-state frame allocates 0 bytes of managed memory.** Allocation is allowed at startup, on settings change, and in editor code.

Forbidden in per-frame code:
| Do not | Do instead |
|---|---|
| `new` of classes, arrays, lists, strings | Allocate at startup from the quality tier; reuse; `Clear()` |
| LINQ | Plain `for` loops |
| String concatenation, interpolation, `ToString()`, `string.Format` | Strings built only when the debug HUD is visible, at a low rate (12.1) |
| Lambdas capturing variables; creating delegates (`Method` passed as a delegate allocates each time) | Cache delegates in fields at startup |
| `foreach` over an interface (`IEnumerable<T>`, `IList<T>`) | `for`, or `foreach` over a concrete `List<T>`/array/`NativeArray<T>` |
| Boxing: structs passed as `object` or as an interface; struct dictionary keys without `IEquatable<T>` | Struct keys (`ChunkKey`...) implement `IEquatable<T>` and `GetHashCode` |
| Coroutines, `yield return new WaitForSeconds` | Timers in the driver |
| `params` methods, `Enum.ToString()`, `GetType()`-based logic | Explicit overloads, lookup tables |
| `Debug.Log` in the frame | HUD counters (12.1) |

Unity APIs:
- `Shader.PropertyToID` once, in `static readonly int s_...` fields. Never set shader values by string.
- Use non-allocating overloads: `GeometryUtility.CalculateFrustumPlanes(camera, planes)` with a cached `Plane[]`, `GetComponents(list)`, `Physics.*NonAlloc`.
- Cache `Camera.main` and component references; use `CompareTag`, never `tag ==`.
- `CommandBuffer`s created once, `Clear()`ed and reused.
- GPU uploads from `NativeArray<T>` (`Allocator.Persistent`) with `GraphicsBuffer.SetData`, sized at startup; no managed array copies.
- `AsyncGPUReadback` (debug stats only) with a cached callback, into a persistent `NativeArray`.

CPU work:
- Keep per-frame CPU work proportional to chunks (hundreds), never to blades (millions): blade work belongs to the GPU.
- Plain C# first. Move a loop to Burst + Jobs only when the profiler shows it (design 10.2: measure first).
- Each CPU stage is wrapped in a `static readonly ProfilerMarker` (`using (s_Marker.Auto())`), named like the HUD timing rows.

How it is checked:
- **Unit tests:** every per-frame entry point (`ScatterSystem.Tick`, chunk manager update, cull submission...) has an Edit Mode test wrapping one warmed-up call in `Assert.That(() => ..., Is.Not.AllocatingGCMemory())` (Unity Test Framework). So do the `Sample` and `WriteCsv` methods of every HUD section.
- **A hidden HUD costs nothing.** Debug measuring (GPU markers, readbacks, debug counters) runs only while its HUD section is active (`HudSection.IsActive`, between `OnActivated` and `OnDeactivated`: the HUD shows or records it) or a tool such as a benchmark asks for it. Tested: a hidden HUD's `Tick` does not allocate, and the measuring of each section is off by default.
- **HUD and CSV:** "GC Allocated In Frame" (`ProfilerRecorder`, Memory category) is shown in the HUD and logged in the CSV, in red when > 0. The visible HUD builds a few strings at a low rate, so acceptance runs use the CSV logger with the HUD hidden; the CSV logger writes into a preallocated buffer, flushed at the end of the run.
- Incremental GC stays enabled (Player Settings) as a safety net, not as a solution.

## 4. GPU and shader code

- Shared HLSL in `.hlsl` include files, used by both compute shaders and blade shaders: one unpack of the packed blade, one hash, one rank test.
- Shader properties and globals: `_PascalCase`. Kernels have descriptive names (`CullClusters`, `PlaceTerrainPoints`), never `CSMain`.
- Thread group sizes are constants defined in one HLSL file and mirrored in C#, checked by a unit test.
- **Shader options** (design 10.2):
  - debug views and cheap toggles: a branch on a global value, no keyword (debug views use one global value, 12.2);
  - a feature that costs when it is on: a local keyword, `multi_compile_local` or `shader_feature_local`, **declared for all stages** (no `_vertex` or `_fragment` suffix) and tested with `if (KEYWORD)`, **never `#if` or `#ifdef`**. It then works both as variants and, with a Shader Build Settings override, as a dynamic branch;
  - after adding an override, check that the keyword became dynamic (`LocalKeyword.isDynamic`): Unity keeps an incompatible shader as variants without a warning (UnityConcepts: Shader keywords).
- `half` where precision allows (colours, wind weights), `float` for positions.
- Every `GraphicsBuffer` and `RenderTexture` gets a `name` (visible in RenderDoc/PIX). Every GPU pass is inside a `ProfilingScope` named like the HUD row.
- All GPU resources are created at startup and released in `OnDisable`/`Dispose`. A play-mode smoke test checks for leaks after unload.

## 5. Unity specifics

- Support **Enter Play Mode without domain reload** (faster iteration): reset static state in a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` method.
- Classes owning native or GPU memory implement `IDisposable`, and their owner disposes them.
- Invariants are checked with `Debug.Assert` / `UnityEngine.Assertions` (stripped from release builds). No exceptions thrown in the frame.
- No `GameObject.Find`, no `FindObjectOfType` at runtime: references are serialized or passed in.

## 6. Documentation

**Who reads it.** Two readers, never mixed:
- **User:** a game developer who imports the package and uses it. Reads the package `README.md` and `Documentation~/Manual`, and the `///` comments of `public` types.
- **Maintainer:** a developer who changes or extends the package. Knows C#, MonoBehaviours and the basics of Unity rendering, but **not** SRP internals, BatchRendererGroup, compute shaders or the GPU profiling APIs. Reads `Documentation~/Internals` and the code. Code and documents must be understandable by this reader without opening the design document.

**Where it goes.**
| Content | Place |
|---|---|
| What to install, set up, call, and what the user sees | Package `README.md` (entry point) and `Documentation~/Manual` |
| The public API: types, members, units (generated from the `///` comments, never edited by hand) | `Documentation~/Api` (`Tools/ApiDocs/Build-ApiDocs.ps1`) |
| How the package works inside: classes, frame workflow, data flow, Unity APIs used | `Documentation~/Internals` |
| What is built and why | Design document |
| The prototype repository (scenes, mock terrain, builds, measurements) | `Docs/ProjectGuide.md` |

Each package (scatter, diagnostics) has its own `README.md`, `Documentation~/Manual`, `Documentation~/Api` (generated) and `Documentation~/Internals`; a page may link to the other package's page of the same kind. A Manual page never links into Internals: if a user needs an internal to use the package, the usage is wrong. `Documentation~` ends with `~`, so Unity does not import it as assets, but it travels with the package.

**In the code.**
- **Every class and struct** has a `///` summary: its role, who creates and owns it, its lifetime (created at startup, per settings change...), and when it runs (every frame from `Tick`, from a Unity callback...). `public` summaries are written for the user; `internal` ones for the maintainer.
- **Every per-frame method** lists its steps, numbered, in its `///` summary, and the body repeats the numbers as `// 1.`, `// 2.` comments. The frame workflow page of `Documentation~/Internals` uses the same steps.
- **Effects that are not visible at the call site** are explained where they are written:
  - recorded GPU commands (design 2, "Record"): what the command does when the buffer is executed, which buffers it reads and writes;
  - work that Unity does later or calls back (BRG culling callbacks, `AsyncGPUReadback` callbacks, profiler markers): when it happens and for which views or frames;
  - values that arrive late (GPU timings, readback counters): how many frames late.
- **Unity APIs.** The first use of a non-trivial Unity API in a file has a short comment and the name of its entry in `Documentation~/Internals/UnityConcepts.md`: `// ProfilingScope: GPU marker around the cull (UnityConcepts: Profiling markers).` A new API gets its entry in the same change.
- **HLSL.** Every kernel and every shader pass has a header comment: what it computes, the thread mapping (one thread per...), the buffers and globals it reads and writes, and the C# class that dispatches or draws it.
- **Public API.** The `///` summaries of `public` types and members are the package's API reference: `Tools/ApiDocs/Build-ApiDocs.ps1` generates them as Markdown into `Documentation~/Api`, committed with the code, and lists every public member without a summary as a warning. Write them for the user (what it is, the unit, when to call it, whether it allocates). After a change to a public type, member or comment, run the script and commit `Documentation~/Api` in the same change; `-Check` tells whether it is up to date.

**Writing.** Short sentences, one idea each; the vocabulary of design 2; Mermaid diagrams top to bottom. Describe what the code does today, not what it did before.
- A page of more than one screen (about 60 lines) with five sections or more starts with a **contents line**: `Contents: [Section](#section) · [Next section](#next-section)`, placed just before the first section. Update it when a section is added, renamed or removed.
- Mermaid: no `;` in a sequence diagram text (it ends the statement), and no label starting with `1. ` (read as a Markdown list): write `Step 1: ...`.

## 7. Before committing

- Unit tests pass (Edit Mode), including the no-allocation tests.
- No new compiler warnings.
- The implementation plan is updated (item ticked, notes), and the design if a decision changed (see "How the plan is kept up to date" in `Docs/Implementation/README.md`).
- The documentation of section 6 describes the change: package README and Manual (usage), `Documentation~/Internals` (how it works), `Docs/ProjectGuide.md` (prototype repository).
