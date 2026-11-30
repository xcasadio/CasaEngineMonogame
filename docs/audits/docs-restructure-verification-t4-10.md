# Documentation restructure: verification against the code, t4-10

Verified against `a3cc4a29`. Rows and sections of the other documents of t4-10 are appended below the existing ones.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| docs/editor/cutscene-editor.md | Implemented | catalog and categories, defaults, timeline projection (rows, shapes, layout of Parallel/At/Repeat), placement rules (`CutscenePlacement`), transport table and `GetStatus`, preview session (rebuild, seek, first instant, sound, input), world resolver order, settings file, drop zones, automation switches and `--cutscene-edit-ops` operations, stagger sample | 1 | `Next` list | 1 |
| docs/editor/graph_node_architecture_recommendation.md | Partial | MGUI control and model types, model shape, validation, serializer, culling classes, absence of any CasaEngine graph editor | 0 | roles of Editor/runtime (target), domain validation, versions plan, dialogue slice, animation case, recommendation | 1 |
| docs/editor/timeline-generic.md | Partial | model and abstractions (`TimelineModel`, `TimelineItem`, `ITimelineAdapter`, `ITimelineEditPolicy`, `ITimelineItemRenderer`, `ITimelinePlaybackController`, snap settings, visual state, hit-test types), construction options, keyboard shortcuts, Animation2D and cutscene wiring | 8 | track properties, typed edit events, domain adapters, domain playback controllers, overlap policy, extra snap modes, public menu provider, specialised renderers, MGUI extraction, unbuilt hit-test areas, migration plan | 1 |
| docs/editor/animation2d_editor_casaengine.md | Partial | `.anim2d` keys (parts, tracks, events, collision_keyframes), event names, load and save rules, composed preview, timeline lanes and editing, inspector, history, corner track | 7 | conceptual model, interpolation modes, parameterised events, source metadata, open JSON format, runtime player, validation panel, V2/V3 | 1 |
| docs/editor/timeline_control_architecture.md | Partial | sub-controls, grid layout, view state, transform, tick steps, zoom, selection, hit-test | 10 | header buttons, mute/lock/visibility, hover and drag guides, `ViewChanged`, vertical zoom, multi-selection, typed tracks | 1 |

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

## docs/editor/timeline-generic.md

Verified by reading `CasaEngine.Editor/Controls/Timeline/` (model, control, viewport, hit test, ruler, editing, rendering, playback, menu), `Animation2dTimelineControl`, `Animation2dTimelineEditPolicy`, `Animation2dTimelinePlaybackController`, the construction part of `CutsceneTimelinePanel`, `CutsceneTimelineEditPolicy`, and the Animation2D panel wiring. Not verified: pixel-level drawing, horizontal wheel scroll, real mouse and keyboard behaviour (one `Unverified` note in the document).

- Corrected: model `Duration` -> `TimelineModel.DurationSeconds`, plus `TimeUnit` and `FrameRate` (`TimelineModel.cs`).
- Corrected: `TimelineTrack` with `TrackType`, `IsVisible`, `IsLocked`, `Source` -> only `Id`, `Label`, `IsEditable` (`TimelineModel.cs`).
- Corrected: `TimelineRenderContext` with `ViewState`, `TrackHeight`, `HeaderWidth` -> `Model`, `Transform`, `CurrentTime`, `TextEngine`, `Font`, `FontScale` (`Rendering/TimelineRenderContext.cs`).
- Corrected: `ITimelineContextMenuProvider` public with one method -> `internal`, two methods (`CreateContextMenu`, `CreateTrackHeaderContextMenu`) (`Menu/ITimelineContextMenuProvider.cs`).
- Corrected: public events `ItemEditCommitted`, `DuplicateRequested(item, track, time)` -> `ItemTimeEditCommitted(item, time)`, `ItemResizeCommitted(item, start, duration)`, `DuplicateRequested(item, time)`, plus `TrackLabelEditCommitted` and `PixelsPerSecondChanged` (`TimelineControl.cs`).
- Corrected: `TimelineViewState` presented as part of the public model -> `internal sealed`; `TimelineViewTransform` is public.
- Corrected: playback and adapter hooks presented as plugged -> `TimelineControl.UpdatePlayback` has no caller in the repository and the only controller (`Animation2dTimelinePlaybackController`) has an empty `Update`; `ITimelineAdapter.BuildModel` and `OnSelectionChanged` are never called by the control; `ITimelineEditPolicy.CanInsertItem` is implemented but never called.
- Corrected: `DrawItems` with `DrawInstantItem`... -> `DrawItems` delegates to `ITimelineItemRenderer`; shapes are in `DefaultTimelineItemRenderer`.
- Moved: track properties, typed edit events, domain adapters, cutscene overlap policy, domain playback controllers, snap modes `Markers` and `Items` (declared, handled by no policy), public menu provider classes, specialised renderers, audio and gameplay timelines, MGUI extraction, unbuilt hit-test areas (`TrackHeader`, `Ruler`, `Playhead`), migration plan and final-usage sample, to `docs/editor/timeline-generic-design-notes.md` (`Status: Design only`); one link left in the main document.
- Unverified: pixel-level rendering and real input behaviour (marked in the document).
- History removed: "Note de revue 2026-06-13" (locked decisions and "reality of the code"), the dated "Mise à jour" headings, the "Premier consommateur" narrative, section 3 "conversion from the old model", section 16 step list and section 19 task list.

## docs/editor/animation2d_editor_casaengine.md

Verified by reading `Animation2dData`, `Animation2dPartData`, `Animation2dTrackData`, `Animation2dCollisionKeyframeData`, `AnimationEventAssetJsonSerializer`, `Animation2dEventNames`, `Animation2dCompositionSampler` (event dispatch, loop), `AnimatedSpriteComponent` (event relay), `EditorAssetJsonSerializer.SaveAnimation2dData`, `GameEditor.TryOpenAnimation2dAsset`, and parts of `Animation2dAssetInspectorPanel` (4800 lines: surfaces, preview, timeline lanes and events, insert/duplicate/delete/paste entry points, history, validation, snapshot serialization). Not verified: the editor running; not every one of the 4800 lines was read.

- Corrected: "V1 is mono-sprite, one logical event track, read-only timeline, events `changeSprite` and `restart` only" -> composed animation with parts and editable property tracks (`Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation`; `Corners` kept and not shown), editable timeline, editable inspector, undo and redo (`Animation2dAssetInspectorPanel`, `ExecuteHistoryMutation`).
- Corrected: events `changeSprite` and `restart` "required" -> `restart` events are dropped at load (the type becomes `Loop` when `animation_type` is absent) and never written (`Animation2dData.Load`, `SaveAnimation2dData`); persisted events have a free name (`NewEvent` by default); `changeSprite` is a reserved constant used by the inspector to offer a sprite selector.
- Corrected: validation panel with six checks -> `BuildValidationMessages` exists with different checks but has no caller, so no validation panel is shown.
- Corrected: `Animation2DAsset` / `SpriteLibrary` / `AnimationClip2D` / `Keyframe2D` structures and the JSON example (`formatVersion`, `clips`, `frame`) -> real classes and `snake_case` keys (`Animation2dData`, `Animation2dPartData`, `Animation2dTrackData`).
- Corrected: interpolation `Step | Linear | Cubic` -> only `Animation2dInterpolationMode.Step`.
- Corrected: animation types -> enum has `Once`, `PingPong`, `Loop`; the sampler only distinguishes `Loop`; the selector offers `Once` and `Loop`.
- Corrected: sprite and part references in events are written only when not empty (`AnimationEventAssetJsonSerializer.Save`); added `collision_keyframes` (written when not empty).
- Moved: conceptual model, interpolation modes, `DrawOrderKeyframe`, parameterised events, source metadata, open JSON format, runtime player, renderer and instances, validation panel, V2 and V3, inspirations, to `docs/editor/animation2d_editor_casaengine-design-notes.md` (`Status: Design only`); one link left.
- Unverified: real editor behaviour (marked in the document).
- **Code defect observed, not fixed (stated as a limit in the document):** the history snapshot `SerializeAnimationData` (`Animation2dAssetInspectorPanel.cs`) does not write `collision_keyframes`, while `ApplyHistorySnapshot` rebuilds the asset from that snapshot (`new Animation2dData()` then `Load`) and `ExecuteHistoryMutation` applies it after every mutation made in a history context; `EditorAssetJsonSerializer.SaveAnimation2dData` does write them. Read from the code, not run. Worth a task.
- History removed: the paragraph saying older V1 mentions must be read as design history, the "V1 recommandée" and "À éviter en V1" lists, the workflow narrative and the conclusion.

## docs/editor/timeline_control_architecture.md

Verified by reading `TimelineControl` (constructor, layout, zoom, scroll, selection, end of timeline), `TimelineRuler`, `TimelineViewport` (draw, hover, press and release, wheel), `TimelineTrackHeaderPanel`, `TimelineCornerHeader`, `TimelineHorizontalScrollBar`, `TimelineTickCalculator`, `TimelineViewTransform`, `TimelineHitTest`, `TimelineControlMetrics`.

- Corrected: model `TimelineModel { DurationSeconds = 10, Events }` / `TimelineEvent` and "no explicit track" -> `Tracks` and `Items` (`TimelineTrack`, `TimelineItem`); `DurationSeconds` defaults to 0 (`TimelineModel.cs`).
- Corrected: `TimelineViewState.PixelsPerSecond = 100` -> 96, with `SelectedItemId` and `SelectedTrackId`, `internal` (`TimelineViewState.cs`).
- Corrected: transform methods `TimeToX` / `XToTime` -> `TimeToViewportX` / `ViewportXToTime` and the content-space variants (`TimelineViewTransform.cs`).
- Corrected: `GetMajorTickStep` thresholds -> candidate list 0.1 to 60 s with a 64 px target, minor step = major / 5, at least 0.02 s (`TimelineTickCalculator.cs`).
- Corrected: event shape 10 px with a 16 px square hit area -> diamond half-size 7 px, circular hit radius 14 px (`TimelineControlMetrics.ItemHalfSize`, `ItemHitRadius`).
- Corrected: zoom clamp 20 to 1000 -> 48 to 288 by default, wheel factor 1.12 per notch.
- Corrected: horizontal scroll bar acts only on the time column -> a `MGSlider` in row 1 of the control, full width, visible only when the content overflows.
- Corrected: `SelectedEvent` and `SelectedEventChanged(object, event)` -> `SelectedItemChanged(TimelineItem?)` and `SelectedTrackChanged`; no public selected-item property.
- Corrected: grid rows 24 / * / 16 -> ruler row auto-sized (the constant `RulerRowHeight` = 30 is not referenced), track column = max(120, widest label), scroll row 0 or 16.
- Moved: header buttons, per-track mute/lock/visibility, hover line and drag guides, `ViewChanged`, vertical zoom, multi-selection, typed tracks, undo in the control, dirty flags, to `docs/editor/timeline_control_architecture-design-notes.md` (`Status: Design only`).
- Unverified: absence of per-frame allocations (marked; `DrawItems` creates a `TimelineRenderContext` at each draw).
- History removed: "architecture cible de refactor pour la V1", the V1 scope list, "Évolution vers la V2" and the final recommendation.

## Decisions without ADR

- None found among removed passages of the two first documents. (The `At` action format is in ADR-0141; the graph recommendations are not decisions.) The graph document's layering rules (MGUI must not depend on CasaEngine; domain meaning lives in the editor) have no ADR of their own; I kept them in the main document, not removed.
- `timeline-generic.md`: the timeline model is deliberately not generic in C# (`TimelineControl<TAsset, TTrack, TItem>` rejected in favour of one non generic `TimelineControl`, `TimelineModel`, `TimelineTrack`, `TimelineItem`, `object? Source`, `ITimelineAdapter`, because generics would propagate to viewport, ruler, hit test, drag state, renderer and selection). The code follows it; kept in the main document ("Principe"), not an ADR.
- `timeline-generic.md`: the timeline stays in `CasaEngine.Editor.Controls.Timeline` because it is tied to the editor theme, assets, inspector and entity selection; extraction to `MGUI.Controls.Timeline` only if it no longer depends on CasaEngine types. Kept in the design notes ("Extraction vers MGUI").
- `timeline_control_architecture.md`: view state (zoom, scroll, selection) is kept out of the data model, and the viewport draws its own items instead of using a child control per item or a global overlay. The code does this; kept in the main document.
- `animation2d_editor_casaengine.md`: default interpolation `Step` for property tracks, and optional source data kept in a separate block rather than in the runtime contract. Kept in the design notes.

## Index lines

- [cutscene-editor.md](../editor/cutscene-editor.md) — The editor for `.cutscene` assets: outliner, typed fields, structure editing, timeline with placement in time, and a transport-driven preview.
- [cutscene-editor-design-notes.md](../editor/cutscene-editor-design-notes.md) — Planned, unbuilt work for the cutscene editor (selection, keyboard, game view, timeline editing).
- [graph_node_architecture_recommendation.md](../editor/graph_node_architecture_recommendation.md) — The existing MGUI node-graph contract and layering rules; CasaEngine has no graph editor yet.
- [graph_node_architecture_recommendation-design-notes.md](../editor/graph_node_architecture_recommendation-design-notes.md) — Recommended versions plan for integrating node graphs (dialogue first), not built.
- [timeline-generic.md](../editor/timeline-generic.md) — The generic timeline control used by the Animation2D editor and the Cutscene Timeline panel: model, abstractions, options and wiring.
- [timeline-generic-design-notes.md](../editor/timeline-generic-design-notes.md) — Unbuilt parts of the generic timeline design: track properties, domain adapters, playback controllers, extra snap modes, MGUI extraction.
- [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md) — The Animation2D editor for `.anim2d` assets: format, composed preview, timeline editing, inspector, undo and save.
- [animation2d_editor_casaengine-design-notes.md](../editor/animation2d_editor_casaengine-design-notes.md) — Conceptual Animation2D model and later versions that the code does not contain (clips, interpolation modes, runtime player, validation panel).
- [timeline_control_architecture.md](../editor/timeline_control_architecture.md) — How `TimelineControl` is built: sub-controls, layout, view state, transform, ruler ticks, hit test, selection, scroll and zoom.
- [timeline_control_architecture-design-notes.md](../editor/timeline_control_architecture-design-notes.md) — Unbuilt timeline control ideas: header buttons, mute/lock, guides, `ViewChanged`, vertical zoom, multi-selection.
