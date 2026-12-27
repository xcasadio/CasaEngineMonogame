# ADR-0516: A script that fails to draw is put aside while the world is edited

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: the grey viewport found while preparing the trial of the major fixes, approved by the author

## Context

`Entity.Draw` calls the draw of the gameplay proxy in every policy, editing included. An exception left `World.Draw` before the
renderers were flushed: the view stayed empty, the views after it were not drawn, at every frame. In the editor viewport the
mesh queues were not emptied either, so they grew from frame to frame.

## Decision

- Under the policies of a world that is shown without being played (`EditorPreview`, `EditorLivePreview`), `Entity` catches the
  exception of the draw of its script, puts the script aside, restores what it left open and writes one error to the logs with
  the entity, the script and the stack.
- The script stays aside until the entity gets a new proxy instance, which the reload of the compiled scripts does by building
  the world again.
- Play and a game are unchanged (ADR-0503). The policy that decides it is internal: no public API changes.
- The editor viewport pipeline and the layered pipeline empty the mesh queues when the drawing of their world fails, as the
  default pipeline does.

## Consequences

- A script disabled while editing is still run, and still stops it, when Play starts.
- Reopening a world builds new entities: a failing script is run and reported once more.
- Restored: render targets, viewport, scissor rectangle, blend state and factor, depth-stencil, rasterizer and sampler states,
  and the sprite batch of the game when the script left it begun.
- Not restored: the state of a sprite batch of the script's own, textures, vertex and index buffers, effect parameters, what the
  script had queued in a renderer before it failed, and the content of a discarding render target it switched away from.
- Only the draw of an entity's script is isolated. A failing component, or an update, behaves as before.
