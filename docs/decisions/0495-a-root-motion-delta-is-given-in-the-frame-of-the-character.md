# ADR-0495: A root motion delta is given in the frame of the character

- **Status**: Accepted (path over a loop, a cross-fade and an inertialized transition superseded in part by ADR-0579)
- **Date**: 2026-12-25
- **Source**: this chantier: `fix/root-motion-bind-rotation`, answers of the author on 2026-12-25 (option B, then option C for `ApplyRotation = false`); X4 of `docs/audits/retrodoc-review-skeletal-animation.md`

## Context

`AnimationController` gave the turn of a step as `inverse(previous) * current`, in the frame of the root joint, and the move as the
difference of two root positions, in the frame of the model. In `Apply` mode it puts the root back to its bind transform. The
consumers apply both to a component:

- The turn was wrong as soon as the root has a bind rotation (Soldier: -90 degrees about X). A rotation channel of glTF replaces
  the rotation of its node, so a turn about the vertical axis is written `yaw * bind`: the clip stands when it is read without
  extraction, and the character fell over with it.
- The move was wrong for a clip that turns while it moves, with or without a bind rotation: the clip preview and
  `AnimationBlendDemo` turn it by an orientation that already holds the turn of the clip. A quarter of a circle of radius 2 ended
  1.95 away from its place without a bind rotation, and 1.82 away with one of -90 degrees about X (30 steps per second).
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
- The bridge turns the move by the current orientation of the entity.
- With `ApplyRotation = false`, the default of the bridge, the move is `RootMotionDelta.ModelTranslation`, the plain difference of
  the two root positions in the frame of the model. The entity walks the path of the clip, turned by the orientation the game gives
  it: a quarter of a circle is walked as a quarter of a circle, without turning. If `ApplyRotation` goes from true to false while
  a clip plays, the entity keeps the turn it has already taken, and the raw path of the clip is then turned by that orientation.

A first rule for `ApplyRotation = false` made the entity follow the turns of the clip straight ahead. It was given up: step by step,
nothing tells the start of a turn from a sway of the root. Over 60 seconds and 90 units, a sway of 3 degrees moved a straight clip
4.7 aside or up, depending on its first image. Measuring the yaw from the bind left 1.6 aside for each degree of mean yaw.

## Consequences

- **The result changes for a clip that turns while it moves**, even without a bind rotation, and for an entity moved by the bridge
  that is not along the axes of the model. No game of the author read during this work uses root motion.
- A clip that moves without turning gives the same delta as before.
- A clip that turns on the spot about a root whose bind translation is not zero now gives a move too: the component turns about its
  own origin, the clip about the root joint. `ModelTranslation` does not hold that part, so an entity that does not turn does not
  drift.
- With `ApplyRotation = false` a sway of the root, of any axis and phase, does not change the path. The root is still shown at its
  bind transform, so the turns of the clip are not seen at all: use `ApplyRotation = true` for a clip that has to turn the character.
- A clip that does not start at the bind rotation keeps its path, and its posture is the one of the clip up to that starting
  difference, as before: `Apply` shows the root at its bind transform. When that difference is a lean, the character turns about an
  axis that leans as much: a root that starts 10 degrees off its bind and turns by half a turn ends 20 degrees off the vertical.
- The bridge reads the orientation of the entity, neither the local orientation nor the scale of the mesh component: a mesh turned or
  scaled inside its entity is not compensated.
- `RootJointIndex` set to a joint that has a parent: the frames are those of that parent, not of the model.
- `ModelTranslation` is an addition: a source that builds a `RootMotionDelta` without it gives `Translation`.
- No asset format changes.
