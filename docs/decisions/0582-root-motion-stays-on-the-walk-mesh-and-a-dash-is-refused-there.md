# ADR-0582: Root motion stays on the walk mesh, and a dash is refused there

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-repair-character-motion-and-navigation/design.md` (D1, D4), findings S06-D1 and S06-D9 of `docs/audits/retrodoc-review-character-motion.md`; approved by the author on 2026-12-31

## Context

`CharacterControllerComponent.Move`, used by the root motion bridge, always ran the footprint collision solver, even for a character in the heading mode of a walk mesh: the root could leave the surface while the current triangle did not change. `RequestDash` accepted a dash that the heading step never reads, and the request stayed armed.

## Decision

- In the heading mode, `Move` walks the horizontal part of the displacement with the same steps as the walk (walls, locked triangles, obstacles, deflection). The height comes from the surface; the up part of the displacement is ignored. A displacement longer than the radius of the character is cut in steps of at most that length.
- `Move` does not change the heading or the orientation of the character.
- In the heading mode, `RequestDash` returns `false` and keeps nothing.

## Consequences

- A root motion clip slides along an edge as the walk does, and stops at the distance of the probes from it, like the walk. The slope mode shortens it as it shortens the walk.
- The vertical motion of a clip is lost on a walk mesh. A jump there is a `JumpMove`.
- A segment crossed by a root motion move is not reported as `Crossed`: segment events look at the steps of the controller only.
- A dash on a walk mesh is not built; it would be a new feature.
- Rejected: stopping dead at the edge, which blocks a character that only grazes a wall.
