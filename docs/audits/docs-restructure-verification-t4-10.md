# Documentation restructure: verification against the code, t4-10

Verified against `a3cc4a29`. Rows and sections of the other documents of t4-10 are appended below the existing ones.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| docs/editor/cutscene-editor.md | Implemented | catalog and categories, defaults, timeline projection (rows, shapes, layout of Parallel/At/Repeat), placement rules (`CutscenePlacement`), transport table and `GetStatus`, preview session (rebuild, seek, first instant, sound, input), world resolver order, settings file, drop zones, automation switches and `--cutscene-edit-ops` operations, stagger sample | 1 | `Next` list | 1 |
| docs/editor/graph_node_architecture_recommendation.md | Partial | MGUI control and model types, model shape, validation, serializer, culling classes, absence of any CasaEngine graph editor | 0 | roles of Editor/runtime (target), domain validation, versions plan, dialogue slice, animation case, recommendation | 1 |

## docs/editor/cutscene-editor.md

- Corrected: the shape table listed `WaitFrames` and `FadeScreenFrames` as solid bars, while the next row says frame-based durations are estimated (dashed) -> solid bars are the durations given in seconds (`Wait`, `FadeScreen`, `FadeMusic`, `TintSprite`, fades of `PlayMusic`/`StopMusic`) plus measured durations; a zero duration gives a diamond (`CutsceneTimelineProjection.Place`, `AddBar`, `PlaceMeasured`).
- Moved: the `Next` section (multiple selection, scroll during drag, keyboard moves, palette drag, entity picking, game view, transport shortcuts, speed, resizing on the timeline) to `docs/editor/cutscene-editor-design-notes.md` (`Status: Design only`); one link left in the main document.
- Unverified: behaviour of the skeletal animation of 3D models in the preview. `GameplayExecutionPolicy.EditorLivePreview` has no flag for it and no code read settles it (marked in the document).
- Not verified individually (stated plainly): the real-mouse and keyboard behaviours (drag, Escape, Delete, Ctrl shortcuts), the exact status-line wording of every message, pixel-level drawing (dashed outline, lighter left edge), the "60 steps / 30 steps" seek figures, the `Save`/close-prompt rules beyond the prompt text `Save changes to '<name>' before closing?`, and the typed-field table beyond the 256-character limit. I read the code that defines the preview, transport, timeline projection, placement, catalog, drop zones, resolver, settings and the automation switch names/operations; I did not read every line of `CutsceneAssetInspectorPanel.cs` (2019 lines), `CutsceneDetailsPanel.cs` and `CutsceneSaveGuard`.
- History removed: "gained one action type", "as before", "unchanged", "now also steps", "earlier behaviour" and "left to a later change" phrasings; no dated journals existed.

## docs/editor/graph_node_architecture_recommendation.md

- Corrected: nothing contradicted; the status paragraph ("replaces the previous version") removed as history. The dead-file note about `graph_node_system_agent_plan.md` removed (history).
- Moved: the target role of CasaEngine.Editor and runtime, business validation to add, recommended serialization, "not to relaunch as V1", needs editor/runtime, first domain (dialogue), animation case, versions 1-4, short/mid-term architecture, final recommendation, to `docs/editor/graph_node_architecture_recommendation-design-notes.md` (`Status: Design only`). The main document keeps the verified MGUI contract, dependency rules, validation, serialization, rendering.
- Unverified: that MGUI never depends on CasaEngine (marked; the MGUI csproj has no CasaEngine reference, the whole submodule was not audited).
- Confirmed: no graph editor, document, asset or compiler exists in `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices` (`rg` for `GraphDocument|MGGraphView` found nothing there); `IAnimationGraphNode` and `AnimationController.PlayGraph` exist.
- History removed: the "Statut du document" section.

## Decisions without ADR

- None found among removed passages. (The `At` action format is in ADR-0141; the graph recommendations are not decisions.) The graph document's layering rules (MGUI must not depend on CasaEngine; domain meaning lives in the editor) have no ADR of their own; I kept them in the main document, not removed.

## Index lines

- [cutscene-editor.md](cutscene-editor.md) — The editor for `.cutscene` assets: outliner, typed fields, structure editing, timeline with placement in time, and a transport-driven preview.
- [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md) — Planned, unbuilt work for the cutscene editor (selection, keyboard, game view, timeline editing).
- [graph_node_architecture_recommendation.md](graph_node_architecture_recommendation.md) — The existing MGUI node-graph contract and layering rules; CasaEngine has no graph editor yet.
- [graph_node_architecture_recommendation-design-notes.md](graph_node_architecture_recommendation-design-notes.md) — Recommended versions plan for integrating node graphs (dialogue first), not built.
