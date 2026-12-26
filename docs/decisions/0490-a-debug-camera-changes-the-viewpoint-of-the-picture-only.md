# ADR-0490: A debug camera changes the viewpoint of the drawn picture only

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: `openspec/changes/add-debug-tools-foundation/design.md` (D5), approved by the author on 2026-12-25; `docs/audits/debug-tools-study.md`

## Context

The free camera of the debug tools has to look at a scene from anywhere, running or paused. `RenderView.Camera` is used by the renderer, but also by the game: dialogues, cutscenes and the screen to world conversion (`ViewManager.ViewToWorldRay`). The editor play mode and the engine write it again at each world.

## Decision

A render view holds an optional viewpoint override, internal to the engine (`RenderView.ViewpointOverride`: a view matrix and the eye). `RenderView.Camera` does not change.

- The render pipeline ranks the local lights, chooses the reflection probes and builds the `RenderFrame` (view, view-projection, camera position) from the override.
- The projection, `RenderFrame.Camera` and the unshaken view and eye stay those of the game, so the camera occluders give way as they would for the player. The camera shakes do not apply to the override.

## Consequences

- The game cannot see the debug camera: its camera, its screen to world conversions and its scripts are unchanged.
- What the renderers decide from the frame (frustum culling, shadows, fog, sorting) follows the debug viewpoint.
- What is placed from the game camera during the update (scrolling layers, for instance) stays placed for the game camera.
- A 2D scene can be panned but not zoomed, since the projection is kept.
- A view drawn on demand has to be invalidated by whoever moves the override.

Rejected: replacing `RenderView.Camera`, which the play mode and the engine rewrite and which the game reads.
