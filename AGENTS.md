# Agent instructions - GrassRendering

Unity 6.6 (6000.6.10f1) prototype of a GPU-driven procedural scatter system (grass, flowers, moss, small rocks, bushes) for URP Forward+, rendered with BatchRendererGroup indirect draws. Target PC GPUs: RTX 3060 Ti (test), RTX 5070 Ti (target).

## Read first
Before any work, read these documents:
- `Docs/GrassPrototype_Design.md`: **what** is built and **why**. Source of truth for the architecture. Section 2 is the vocabulary; section 16 lists the decisions taken and the open items.
- `Docs/Implementation/README.md`: **how** and **in which order**: the progress table (the only place with phase status), how the plan is kept up to date, the cross-cutting rules.
- The file of the **current phase** in `Docs/Implementation/` (items with checkboxes, exit check, Notes), and the Notes of the previous phase. Open older phase files only when a task needs them: their findings are summarized in design 16.1.
- `Packages/com.gaiagames.scatter/Documentation~/Internals/README.md`: how the package works **today** (classes, frame workflow, Unity APIs used), for its maintainers. The package `README.md` and `Documentation~/Manual` are the user side: how to install and use it.
- `Packages/com.gaiagames.diagnostics/Documentation~/Internals/README.md`: the same for the diagnostics package (debug HUD, CSV logger, timings, HUD sections), when a task touches the HUD.
- `Docs/ProjectGuide.md`: the **prototype repository** today (layout, scenes, project settings, tests, builds).
- `Docs/CodingRules.md`: coding rules (structure, naming, zero allocation per frame, GPU code, documentation). Follow them for every change; `.editorconfig` enforces formatting and naming.

## Workflow
- Before any work (a phase, an item, a fix or a refactor), present a detailed plan to the user and wait for approval. Ask questions or offer choices when something is ambiguous; do not decide alone.
- Never commit: the user reviews and commits the changes. At the end of a task, report what changed and what still needs to be committed (for example new `.meta` files).
- Work phase by phase, in order. Do not start a phase before the previous one meets its exit check. A phase whose exit check says **stop and review** ends with a review with the user before the next phase.
- An item is done only when its unit tests pass (Unity Test Framework, Edit Mode; GPU tests need a graphics device, so never use `-nographics`).
- Keep the documents in sync **in the same change as the code**:
  - tick the item in its phase file, and update the phase status in the progress table of `Docs/Implementation/README.md`;
  - record deviations and findings in a **Notes** list at the end of the phase file;
  - if a design decision changes, update the design section and its row in design 16.1. Do not reopen a 16.1 decision without new facts; ask the user first;
  - update the package `README.md` and `Documentation~/Manual` (of each package touched: scatter, diagnostics) when the package's requirements (project settings, dependencies), contents or usage change: it is what a project importing the package reads;
  - after a change to a public type, member or `///` comment, run `Tools/ApiDocs/Build-ApiDocs.ps1` and commit the `Documentation~/Api` of the package (`-Check` tells whether it is up to date);
  - update `Documentation~/Internals` when the package's classes, frame workflow, data flow or Unity APIs change;
  - update `Docs/ProjectGuide.md` when the prototype repository changes (layout, scenes, settings, tests, builds), and the status line of `README.md` when a phase changes.
- Use the vocabulary of design section 2 in code, comments and documents (chunk, cluster, ring, block, arena, rank, packed blade...). Add new terms to the vocabulary.

## Code rules (summary of `Docs/CodingRules.md`)
- The scatter system lives in the embedded package `Packages/com.gaiagames.scatter`, the debug HUD and generic measuring tools in `Packages/com.gaiagames.diagnostics`. Neither may reference terrain code or anything in `Assets`; the scatter depends on diagnostics, never the reverse (scatter values reach the HUD through a HUD section). Prototype-only content (mock terrain, test scenes, player) stays in `Assets`.
- **Zero managed allocation per frame** (no `new`, LINQ, strings, capturing lambdas, boxing in per-frame code). Every per-frame entry point has an `Is.Not.AllocatingGCMemory()` test.
- No GPU readback in the frame (exceptions: tests, and the non-blocking debug stats readback of design 12.1).
- No per-frame managed allocations; GPU buffers allocated at startup from the quality tier and released in `OnDisable`.
- Few shader keywords: debug views and cheap toggles branch on global values; a costly feature is a local keyword declared for all stages and tested with `if (KEYWORD)`, never `#if`, so it can be built as variants or as a dynamic branch (design 10.2). Hand-written HLSL, no alpha clipping on blades. Every scatter shader has `UniversalForward`, `ShadowCaster`, `DepthOnly`, `DepthNormals` and `MotionVectors` passes.
- Every new feature comes with its debug support (HUD values in its HUD section, debug view or control, design 12.1/12.2).
- `public` only for what a user of the package needs; everything else `internal` (spike code excepted).
- Write code and documents for a maintainer who knows C# and Unity basics but not SRP, BRG or compute shaders: a `///` summary on every type (role, owner, lifetime, when it runs), numbered steps in per-frame methods, comments where an effect happens later or on the GPU, and Unity APIs explained in `Documentation~/Internals/UnityConcepts.md` (CodingRules 6). Never assume an API is understood at first sight.

## Writing the documents
- Keep them easy to read: describe only the recommended solution; alternatives go only in the short "Optional experiments" list.
- Diagrams in Mermaid, top-to-bottom, default font size.
- When citing Unity documentation, use the version of this project (6000.6).
