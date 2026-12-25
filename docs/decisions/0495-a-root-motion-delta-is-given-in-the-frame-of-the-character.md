# ADR-0495: A root motion delta is given in the frame of the character

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `fix/root-motion-bind-rotation`, answer of the author on 2026-12-25 (option B, and the rule of `ApplyRotation = false`); X4 of `docs/audits/retrodoc-review-skeletal-animation.md`

## Context

`AnimationController` gave the turn of a step as `inverse(previous) * current`, in the frame of the root joint, and the move as the
difference of two root positions, in the frame of the model. In `Apply` mode it puts the root back to its bind transform. The
consumers apply both to a component:

- The turn was wrong as soon as the root has a bind rotation (Soldier: -90 degrees about X). A rotation channel of glTF replaces
  the rotation of its node, so a turn about the vertical axis is written `yaw * bind`: the clip stands when it is read without
  extraction, and the character fell over with it.
- The move was wrong for a clip that turns while it moves, with or without a bind rotation: the clip preview and
  `AnimationBlendDemo` turn it by an orientation that already holds the turn of the clip. A quarter of a circle of radius 2 ended
  1.7 away from its place.
- `CharacterControllerRootMotionBridgeComponent` did not turn the move: an entity that does not start along the axes of the model
  went the wrong way.

## Decision

- A `RootMotionDelta` is the step of the character that shows the root at its bind transform, in the frame this character had at the
  previous step. To apply it: `position += rotate(Translation, orientation)`, then `orientation = orientation * Rotation`.
- The frame of the character is the frame of the model when the playback starts (`Play`, `PlayGraph`, `Stop`). `Seek` moves the clip
  and not the character: the move goes on from the way the character faces.
- With this rule the character has the posture and the path of the clip read without extraction: in the preview, in the demo and
  through the bridge, whatever the orientation it starts with, over a loop, a cross-fade, an inertialized transition and a layer.
- An inertialized transition starts from the sampled root, not from the bind transform that `Apply` leaves in the output pose.
- The bridge turns the move by the orientation of the entity. With `ApplyRotation = false` the entity keeps its orientation and the
  move goes the way it faces: an arc is walked straight ahead.

## Consequences

- **The result changes for a clip that turns while it moves**, even without a bind rotation, and for an entity moved by the bridge
  that is not along the axes of the model. No game of the author read during this work uses root motion.
- A clip that moves without turning gives the same delta as before.
- A clip that turns on the spot about a root whose bind translation is not zero now gives a move too: the component turns about its
  own origin, the clip about the root joint. With `ApplyRotation = false` that move is not compensated by a turn, so the entity
  drifts when the root is bound away from the vertical axis of the model.
- A clip that does not start at the bind rotation keeps its path, and its posture is the one of the clip up to that starting
  difference, as before: `Apply` shows the root at its bind transform.
- The bridge reads the orientation of the entity, neither the local orientation nor the scale of the mesh component: a mesh turned or
  scaled inside its entity is not compensated.
- `RootJointIndex` set to a joint that has a parent: the frames are those of that parent, not of the model.
- No asset format changes.
