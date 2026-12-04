# ADR-0272: The editor viewport draws hidden entities without changing them

- **Status**: Proposed
- **Date**: 2026-12-01
- **Source**: this chantier: `ai-agent/tasks/editor-hidden-entities-up-axis-tasks.md` (decisions D1 and D3, settled with the author on 2026-12-01; proposals P1 to P5, approved by the author on 2026-12-01), branch `chantier/editor-hidden-entities-up-axis`. Follows ADR-0129 (which introduced `is_visible`), ADR-0018 (the Play works on a copy), ADR-0091 (editor preferences) and ADR-0130 (a video component hides its own entity).
- Renumbered from ADR-0169 on 2026-12-04 when origin/main was merged (its ADR-0169 is another decision)

## Context

- `Entity.IsVisible` is read from the `is_visible` key of a world (default `true`) and gates drawing: `Entity.Draw(float)` returns before drawing the entity and its children when it is false (ADR-0129). `World.Draw(in RenderFrame)` calls it for every entity found in the frustum.
- The editor's world viewport draws the world through the same path as the runtime (`OverlayViewPipeline.RenderOpaque` calls `World.Draw`). A world whose entities are hidden at start therefore opens as an empty view: nothing can be seen, and the picking, which does not test visibility, selects what the author cannot see.
- `is_visible` can be edited only in the JSON of the world. `EditorWorldEditingService.AttachEntity` calls `ReActivate`, which sets `IsVisible` back to true, and `DetachEntity` goes through `Destroy`, which sets it to false: adding a hidden entity, undoing a deletion and duplicating one made it visible (proved by the tests of the plan before the fix).
- The Play and the Launcher must keep `is_visible` as it is: the Play works on a serialized copy of the edited world (ADR-0018).

## Decision

- **A world can draw its hidden entities on request, without changing them.** Additive overloads `World.Draw(in RenderFrame, bool drawHiddenEntities)` and `Entity.Draw(float, bool drawHidden)`; the existing overloads call them with `false`, so no runtime caller changes. The flag is passed down the children, and `IsVisible` is only ever read. `RenderFrame` and `RenderPipeline` do not change.
- **Only the main world viewport of the editor asks for it.** `OverlayViewPipeline.DrawsHiddenEntities` (false by default) is passed by `RenderOpaque` to `World.Draw`. The view sets it to true only when `AllowsHiddenEntities && !HasWorldOverride && !IsPlayModeActive` and the toolbar button is on (`HiddenEntitiesViewRules.ShouldDrawHiddenEntities`). `AllowsHiddenEntities` is false by default and set to true in one place, the creation of the main view in `GameEditor`; the previews (cutscene, 2D animation, entity asset, material), the Play and the Launcher keep the game's behaviour.
- **Mark.** A hidden entity drawn by the view (hidden itself, or under a hidden ancestor) receives an orange wireframe box around its bounds, drawn by the editor's overlay pass; no per-entity tint is added to the renderers. In the hierarchy its name is dimmed.
- **Button and preference.** A toggle "Hidden entities" in the toolbar of the view, on by default. When it is off the hidden entities are neither drawn nor picked by a click in the view (the hierarchy still selects them); when it is on the picking takes them. The choice is kept in the editor preferences (`viewport.show_hidden_entities`, a new additive block of `editor.preferences.json`, default `true`, tolerant reading, ADR-0091). A view that does not allow hidden entities keeps its picking as it is.
- **What stays faithful to the game.** Hidden lights do not light, the background video of a hidden entity is not submitted, and the light and particle overlays of a hidden entity stay absent: `WorldLightCollector`, `VideoSpriteComponent.TrySubmitBackground` and the two overlay collectors do not change.
- **The Inspector edits the flag.** A "Visible in game" check box in the entity section writes `is_visible` through an entry of the editor history ("Change Entity Visibility"; no entry when the value does not change), with undo and redo, and the hierarchy name follows. Editing operations keep the flag: `AttachEntity` has an overload taking the previous visibility and hides the entity again when it was hidden; adding, duplicating and deleting (and its undo) read `IsVisible` before the first detachment. Only the hidden case is forced, so the hiding done by `VideoSpriteComponent.InitializeWithWorld` (ADR-0130) is not undone.

## Consequences

- A world opens in the editor with its hidden entities drawn, marked and selectable, whatever `is_visible` says; the data are unchanged and the Play, the Launcher and the runtime draw exactly what they drew before.
- The public API gains two overloads and no breaking change; the sample images of the runtime are not expected to change.
- A hidden entity shows lit by the lights that shine, but a hidden light does not shine, and a hidden video does not play its background in the view: what the view shows is the game's lighting, not a preview of what the world would be once everything is shown.
- `ReActivate` and `Destroy` also touch `IsEnabled`: a disabled entity comes back enabled after the undo of its deletion. This is outside this decision and is not fixed.
- The "Visible in game" row also appears in the inspector of the entity asset editor, which shares the same panel.
- The status stays Proposed until the author has tried it in the editor.
