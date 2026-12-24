# ADR-0411: Effect elements travel between two anchors

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-effect-element-path`](../../openspec/changes/add-effect-element-path/design.md)

## Context

An element of a `.vfx` has one anchor, and its `position` track is in fixed metres ([ADR-0396](0396-effect-anchor-axes-and-mesh-position-tracks.md)). A projectile from a hand to a target that moves, or a charge held between two hands, needs game code. An anchor already reads an entity, a joint, a fixed point or the centre of several entities, at each step or once.

Godot places a node on a path by a ratio from 0 to 1 and can turn it along the path ([PathFollow3D](https://docs.godotengine.org/en/stable/classes/class_pathfollow3d.html)).

## Decision

- **`end_anchor`**, at the level of the element, next to `anchor`: a second full anchor. It is the one key of the second anchor of any element; the beam element planned separately uses it too.
- A `mesh` or `particles` element with an `end_anchor` is at `A + (B − A) × p`, both anchors being read at the current step according to their `follow`.
- **Progress `p`** has one source: the number track `path_progress`; or `path.speed` in metres per second, the duration being the distance at the start divided by the speed; or, by default, 0 to 1 over the life of the element. A single key at 0.5 holds the element halfway.
- **`path`**, optional: `at_arrival` (`hold` or `end`), `arc` (metres to the side and up, times `4p(1 − p)`), `wave` (metres, `frequency_hz`, `phase_degrees`, `taper`), and `orient` (`none` or `along`: the forward of the model, `Vector3.Forward`, follows the tangent of the path with its arc). `arc` and `wave` take a `scale_by` parameter.
- The end anchor refuses `inherit_bone_rotation` and `bone_walk`; both ends refuse the camera frame of ADR-0412.
- The preview places a second, unsaved entity for the roles that only an `end_anchor` names.
- Version 12 of `.vfx`, shared with ADR-0410, ADR-0412, ADR-0414 and ADR-0415.

## Consequences

- With a speed, the arrival time is fixed at the start: a target that moves is always reached, at a speed that then differs a little from the one asked.
- Between two steps the element moves in a straight line, so a fast arc on a slow clock shows segments.
- No path of several points, no obstacle avoidance, no event at the arrival.
