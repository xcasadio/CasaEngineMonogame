# Character Controller: design notes

> **Status:** Design only
> **Verified against:** `bb78b7d43`
> **Verification:** code
> **Summary:** Character controller features that the code does not contain: crouch and prone, full moving platforms, controller-integrated foot IK, traversal moves other than the jump and ladder moves of the heading mode, network prediction, deterministic replay, a dedicated debug draw and initial depenetration.
> **Code:** none yet; the implemented controller is described in [character-controller-features.md](character-controller-features.md) and [character-motion.md](character-motion.md)

## Remaining exclusions of V1

These subjects are not built; the physics queries (sweeps) and the base solver are in place to host them:

- Crouch and prone.
- Full moving platforms: rotation and attachment are not followed, only the linear velocity of the ground is inherited (that part is implemented).
- Foot IK integrated into the controller; a two-bone IK solver exists on the animation side (`IkSolverTwoBone`, `CasaEngine/Framework/Animations/IkSolverTwoBone.cs`).
- Ledge grab, wall jump, swimming (no water volume nor buoyancy; the [flying mode](character-motion.md#flying-mode) can move a swimmer). Ladders and jumps to a target exist only as the `LadderMove` and `JumpMove` of the heading mode on a walk mesh ([walk-mesh.md](walk-mesh.md#jump-and-ladder)); the other modes have none.
- Network prediction.
- Deterministic replay.

## Proposed work not done

- Dedicated initial depenetration: expose and use an overlap or depenetration query to get out of a state that is already in collision (the multi-hit `ShapeSweepPenetrating` exists, the controller does not use it).
- Debug draw dedicated to the controller: draw the capsule, the sweeps, the normals and the ground. Today only debug data is exposed.
- A CasaEngine-specific collision mask abstraction: if created, it must map to the existing physics filtering (the channels of the collision profile).
- 2D controller: to be treated separately from the 3D controller.
- Dynamic controller based on a rigid body: useful later for ragdoll, physical objects, violent knockback or vehicles; it does not give the level of control expected for the main locomotion.
