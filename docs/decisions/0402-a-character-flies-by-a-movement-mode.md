# ADR-0402: A character flies by a movement mode of its controller

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-character-flying-movement/` (`proposal.md`, decisions of the author of 2026-12-23; `design.md`)

## Context

- `CharacterControllerComponent` had a horizontal move intent and a horizontal dash (`Vector2`). Its vertical motion belonged to gravity, to a jump or to a script, so a game with flight, swimming or weightlessness had to compute its own velocity.
- Its collision stage already sweeps and slides in three dimensions. `World.CollisionField` only answers with the height of the ground.
- The walking modes depend on the update rate in small ways (the velocity is changed before the whole step is moved, a displacement of `MinMoveDistance` or less is dropped, the contact margin is only taken off after a hit). Existing games rely on that exact behaviour.
- Unreal has a flying movement mode (`MOVE_Flying`, `MaxFlySpeed`, `BrakingDecelerationFlying`) and Godot a floating motion mode (`MOTION_MODE_FLOATING`). A dash whose direction changes on its way was found in the documentation of neither, nor in Unity's.

## Decision

- **A mode of its own.** `CharacterMovementMode` is `Walking` (0, the default) or `Flying` (1). It is a state of the component, like the control mode: `MovementMode`, `SetMovementMode`, JSON `movement_mode` next to `control_mode`. It is not a value of `CharacterFieldMoveMode`, which says how to walk on a field and must be found again when the character lands.
- **One intent, in three dimensions.** `SetMoveIntent(Vector3)` takes a direction of the world; walking uses its horizontal part, and the `Vector2` overloads give a horizontal flight.
- **A dash in three dimensions with a fixed direction** (`RequestDash(Vector3)`), which `CancelDash` ends early. `FlyingDashExitSpeed` caps the speed kept at its end; 0 stops the character. The direction does not change on the way (decision of the author): a curved path is flown with the intent, a high speed and a high acceleration.
- **Exact motion.** A step integrates the acceleration, the end of the dash and the cruise at the times they happen, so the position does not depend on the update rate while the orders are constant. Orders that change all the time need `CharacterMotionSystem.FixedTimeStep` and `BeforeStep`.
- **A collision loop of its own.** It looks one `SkinWidth` ahead and drops no displacement, so a contact is reported at every update that pushes against a surface. The walking loop is not touched.
- **Only volumes stop a flight** (decision of the author): `World.CollisionField` is ignored, which the log says once per controller; `World.MovementObstacleProbe` is still asked.
- **The tested volume does not turn** with the entity (decision of the author): only the visual model leans.
- **The engine reports the contact, the game decides.** `CharacterControllerContactReport.ContactNormal` is the normal most opposed to the requested displacement. There is no "blocked" flag.
- **Additive format.** `max_flying_speed`, `flying_acceleration`, `flying_deceleration`, `flying_dash_exit_speed` and `movement_mode` are written only when they differ from their defaults.

## Consequences

- Existing files load and are saved without a new key, and the walking modes give the same results as before.
- Walking and flying do not depend on the update rate in the same way. This is intended: correcting the walk would change existing games.
- The controller has two collision loops to maintain; they share the sweep and the query shape.
- `MoveTo`, navigation and steering stay horizontal: a flying character that follows them keeps its height.
- A flight in a world whose ground is only a collision field goes through that ground. Such a game adds volumes, or a later decision gives the field a meaning in flight.
- A character placed inside a volume stays stuck, as in the walking modes: there is no depenetration.
- Completes ADR-0025 and ADR-0283 without superseding them. The number leaves room for the records ADR-0391 to ADR-0400 of other open branches.
