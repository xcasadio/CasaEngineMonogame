# ADR-0437: Cutscenes animate entity transforms from keyed tracks

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/add-entity-transform-track/design.md` (decisions 1 to 7)

## Context

- The gestures of [ADR-0303](0303-cutscenes-drive-entity-gestures.md) are linear and turn an entity about the vertical axis only. No action animates a scale.
- `RestoreTransform` gives back a position and an orientation, not a scale.
- `EffectTrack` ([ADR-0351](0351-visual-effect-assets.md)) already reads keys in seconds or at the steps of a game-driven clock, with one curve for the whole track.

Unity animates the `Transform` with an animation track, Unreal with the Transform track of the Sequencer, Godot with position, rotation and scale tracks.

## Decision

- **D1. One action.** `AnimateTransform` takes an `entity` and up to three tracks, `position`, `rotation` and `scale`, in the format of the `.vfx` tracks. It lasts until its last key and writes only the properties that have a track.
- **D2. Relative values.** The start pose is the local pose of the root at the first step of the action. The position is an offset in meters, in the axes of the entity at the start (`axes: "entity"`, the default) or of its parent. The rotation is three angles in degrees, composed as in [ADR-0384](0384-effect-mesh-rotation-flipbook-and-particle-rows.md), applied in the axes of the entity. The scale is a factor above zero. Neutral values give the exact start pose.
- **D3. Curve per key.** A key may name the curve of the segment it opens. `accelerate` (`t²`) and `decelerate` (`1 - (1 - t)²`) join `step`, `linear` and `ease`. The `.vfx` tracks take them too, at the version this chantier introduces.
- **D4. Clock.** The action follows the clock of its play and is drawn interpolated ([ADR-0350](0350-logic-steps-are-drawn-interpolated.md)). An action whose keys are all at time 0 is a placement, drawn without a glide.
- **D5. End.** `at_end` is `keep` (the default, the rule of ADR-0303) or `restore`, which gives back the start pose of the animated properties at the end of the action and at any end of the play, before a replacing play starts. At a normal end the last key is posed on its step and the start pose comes back on the next one, as a cut.
- **D6. Refusals.** An entity that a dynamic body or a character controller moves is refused, as by the other gestures.

Rejected: absolute values (one cutscene serves entities of different sizes through its roles); three separate actions (they repeat the target, the end and the editing); a scale of zero (its matrix has no inverse).

## Consequences

- A jump is three keys: up with `decelerate`, down with `accelerate`.
- `MoveBy`, `FaceEntity` and `RestoreTransform` do not change and stay the short form of simple gestures.
- Two actions that write the same property are not arbitrated: the last one wins. Their ends are: among the `restore` actions of one play on the same property, the last one to end gives back the pose the first one found.
- Collision shapes keep the scale they were built with.
- A turn of more than 180° in one step is drawn along the shortest path between the two steps; the logic stays exact.
- Files without a curve per key keep their bytes.
