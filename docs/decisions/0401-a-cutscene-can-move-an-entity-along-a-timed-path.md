# ADR-0401: A cutscene can move an entity along a timed path

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-cutscene-timed-path-action/` (`design.md`, decisions D1 to D10 and the answers of the author to Q1 to Q11 of 2026-12-23, all with their recommendation), branch `chantier/cutscene-timed-path`; measurement of task 2.2 in `CasaEngine.Tests/Cutscenes/FollowPathCharacterControllerTests.cs`.

## Context

- `MoveTo` sends a character controller toward one destination through the character motion system, at the speed and acceleration of its settings: the time of arrival is not data (`CutsceneActionCoroutineFactory.cs`, `CharacterMotionSystem.MoveTo`).
- `MoveBy`, `MoveRelative`, `FaceEntity` and `RestoreTransform` follow the play clock over one linear segment, and refuse an entity with a `CharacterControllerComponent` or a dynamic physics body (ADR-0303, P8).
- No action moves an entity through a list of points, each reached at a given time, nor raises an event when a point is reached. A game had to write that itself: raise an `Event`, call `CharacterControllerComponent.Teleport` at each update with the position it works out, play its own footstep sounds, then wait for a second `Event`.
- The coroutines of a play run before the character motion system in the same update of the world (`WorldRuntimeSystems.Update`).
- Modern engines offer this in their sequencer: position keys at given times (Unity Timeline animation tracks, Godot `Animation` position tracks) and event markers on the timeline (Unity Signal Emitters, Unreal Sequencer Event Track, Godot method tracks). `PathFollow3D` (Godot) and Cinemachine Spline Cart follow a path by distance, not by time.

## Decision

- **One action, points inline (D1, Q1).** A new action `FollowPath` holds its points in the `.cutscene` file: `entity` (a name or a `$role`), `points` (objects with `time` in seconds since the start of the action, `position` `{ "x", "y", "z" }` in world coordinates (Q6), and an optional `event` `{ "name", "payload" }`), `seconds` (optional, default the time of the last point, at least that time), `orient` (`None` by default, or `Path`) and `yaw_offset_degrees` (default 0). An optional field that is not given is not written back. No path asset and no path component.
- **Absolute times, linear position (D2, Q7).** At time `t` of the play clock since the start of the action, the entity is at the linear interpolation of the two points around `t`; before the first time it is on the first point, after the last time on the last point. The path imposes the whole position, height included. The position at a time depends only on the points and on that time, not on the rate of the updates. The last point is written exactly at the end.
- **Events of the points (D3, Q3).** The `event` of a point is read and validated like an `Event` action and raised through `CutsceneDirector.EventRaised` at the update where the time of the action reaches the time of the point, once, in the order of the points, even when one update crosses several points, after the pose of that update. The notification carries the `EventCutsceneActionData` of the point. A handler that stops the play stops the path: no more event, no more move.
- **Character controller (D4, Q2, measured).** An entity with a `CharacterControllerComponent` is accepted, unlike the gestures of ADR-0303. The measurement of task 2.2, in a whole world with a gravity of 20 and steps of 0.25 s, showed that a pose by `Teleport` alone does not hold: the update of the controller that follows moved the entity down by 1.25 per update in `Footprint` and `TriangleMover`, and `Teleport` put the root on the plane of the triangle in `HeadingDeflect`. So the fallback the author approved for Q2 is applied: the controller is set to `CharacterControlMode.Disabled` while the path runs, `Teleport` is still called at each update so that the controller keeps the triangle under the entity and no intent nor velocity, the whole position of the path is written after it, and the controller gets back the mode it had at the start when the action ends, fails or its play is stopped, unless another caller set a mode meanwhile. The distance measured after this fallback is 0 in the three modes, on the ground and above it.
- **Dynamic body refused (D5, Q10).** An entity with a dynamic physics body fails the action when it starts, naming the entity and the body, as for the gestures. A missing entity or role fails the same way.
- **Orientation (D6, Q4).** With `orient` `Path`, at each update the entity turns about the vertical axis of the world, by the rule of `FaceEntity`, so that its forward axis plus `yaw_offset_degrees` follows the horizontal direction of the segment it is on. Each turn is worked out from the orientation at the start, at once on each segment, with no smoothing. A segment with no horizontal length keeps the orientation. A forward axis parallel to the vertical fails the action at its start. `None` does not touch the orientation.
- **Blocking (D7).** The action holds its sequence until `seconds`; a `Parallel` or an `At` plays other actions meanwhile.
- **Both clocks (D8).** On the world's clock the time is the play clock since the start of the action; on a clock the game advances (ADR-0304), elapsed steps over steps per second, and the action ends on the step P2 gives for its duration; the event of a point is raised on the step P2 gives for its time. `FollowPath` is allowed on a game-driven clock.
- **No velocity published (Q5).** The controller publishes no locomotion velocity during the path; a walk clip is played by `PlayClip` alongside.
- **Editor (Q8).** The editor offers the simple fields of the action; the points are shown read-only and edited in the file.

## Consequences

- A game plays a timed walk with footsteps from data: one `FollowPath`, events on the points, the game answering them like any `Event`.
- No allocation per update: the points are copied once when the action starts, and the action keeps the index of its segment and of its next event.
- An event is raised at the update that reaches its point, not at the exact time of the point; `ElapsedSeconds` of the notification gives the play clock.
- `Velocity` of a controller reads zero during the path, so a blend tree driven by speed does not walk by itself.
- A controller stays `Disabled` until the coroutine of a stopped play is released, which happens at the next update of the coroutines of its director (lazy release of `CoroutineManager`); for the world's director that is before the character motion of the same world update. A director on a game-driven clock that is stopped and never stepped again leaves the controller `Disabled`.
- In `HeadingDeflect`, the `CurrentHeading` of the controller is not changed by `orient` `Path`; when the controller walks again, its heading drives the orientation.
- Two plays that move the same entity are not arbitrated: the last writer wins. Their holds on a controller are counted, though: a play that replaces another during its path, or two paths of a `Parallel` on one entity, keep the controller `Disabled` until the last path ends, and only that one gives the mode back (found by the independent review of the change; without the count, the old path gave the mode back in the middle of the new one).
- Deferred: curved interpolation, a path by distance or speed, a looped path, a smoothed turn, a list of actions on a point, a path asset, an editor for the points.

See also: ADR-0302, ADR-0303, ADR-0304.
