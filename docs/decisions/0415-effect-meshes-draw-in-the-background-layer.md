# ADR-0415: Effect meshes draw in the background layer

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-effect-mesh-background-layer`](../../openspec/changes/archive/2026-12-31-add-effect-mesh-background-layer/design.md)

## Context

Model components can draw behind the whole scene, in priority groups ([ADR-0367](0367-background-mesh-render-layer.md)). A `mesh` element of a `.vfx` creates its own model component and gives it neither the layer nor the priority, so an effect cannot replace the sky or open a tunnel behind the actors.

## Decision

- A `mesh` element takes `render_layer` (`default` or `background`) and `background_priority`, with the names, values and rules of ADR-0367. Both are constant for the life of the element.
- The fade is the existing `opacity` track.
- Version 12 of `.vfx`, shared with ADR-0410, ADR-0411, ADR-0412 and ADR-0414; defaults are not written.

## Consequences

- No change to the pass: it already sorts blended meshes inside their group.
- An effect mesh is blended and writes no depth, so geometry that overlaps itself is split into elements of increasing priority.
- A view without a depth buffer refuses the layer, as in ADR-0367.
- Particles and trails do not take the layer.
