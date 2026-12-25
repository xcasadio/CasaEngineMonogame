# ADR-0495: The turn of a root motion delta is given in the frame of the model

- **Status**: Proposed
- **Date**: 2026-12-25
- **Source**: this chantier: `fix/root-motion-bind-rotation` (choice taken by the agent, to be confirmed by the author; defect found while trying the clip preview, X4 of `docs/audits/retrodoc-review-skeletal-animation.md`)

## Context

`AnimationController` gave the turn of a step as `inverse(previous) * current`, in the frame of the root joint, and in `Apply`
mode it puts the root back to its bind transform. The clip preview, `AnimationBlendDemo` and
`CharacterControllerRootMotionBridgeComponent` apply that turn to a component, whose frame is the frame of the model.

The two frames are the same when the root has no bind rotation. When it has one (Soldier: -90 degrees about X), they are not. A
rotation channel of glTF replaces the rotation of its node, so a clip that turns such a character about the vertical axis is
written `yaw * bind`. Read without extraction it stands; with extraction it fell over: after a turn of 90 degrees, a point 1.8 away
from the root was 2.4 away from its place.

## Decision

- `RootMotionDelta.Rotation` is `bind * inverse(previous) * current * inverse(bind)`, with the bind rotation of the root joint. A
  consumer composes it with the orientation of the component, without knowing the skeleton.
- Without a bind rotation the value is computed as before, bit for bit.
- `RootMotionDelta.Translation` does not change: the difference of the two root positions, in the frame of the model.

## Consequences

- The preview, the demo and the bridge are right for the posture with no change of their own. No asset format changes.
- A clip written `bind * yaw`, the other order, falls over with extraction as it does without.
- Not decided here: a clip that turns **and** moves. The preview and the demo turn the translation by the current orientation, which
  already holds the turn of the clip, so the path differs from the path of the clip, with or without a bind rotation. Giving the
  translation in the frame of the character at the previous step would fix it, but it changes the result of skeletons without a bind
  rotation and the rule of the bridge.
- `RootJointIndex` set to a joint that has a parent: the turn is in the frame of that parent, not of the model.
- Not changed: during an `Inertialize` transition, the pose in `Apply` mode differs from the one in `Observe` mode, because the pose
  history is captured after the root is put back to its bind transform.
