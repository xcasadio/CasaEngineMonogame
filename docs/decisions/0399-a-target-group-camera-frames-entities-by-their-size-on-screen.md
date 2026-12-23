# ADR-0399: A target group camera frames entities by their size on screen

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: `openspec/changes/add-target-group-camera/design.md`, approved by the author on 2026-12-23

## Context

A 3D game with several characters needs a camera that keeps them all in the picture. The engine had an orbit (`OrbitCameraComponent`), a 2D follow and keyed tracks, but nothing that computes a distance from a group. The need came with a formula that adds a weighted horizontal gap and a weighted vertical gap. Its weights depend on the field of view, the pitch and the shape of the picture, and it ignores depth. Unity (Cinemachine target group and group framing) and Unreal (framing zones) ask for a size on screen instead.

An entity is updated in the order of the list of its world: a camera updated before a target sees it one frame late. The usual damping, `gap * 0.5^(dt / halfLife)`, takes the goal as still during the frame, so its result depends on the frame rate as soon as the goal moves.

## Decision

- `TargetGroupCameraComponent` is a camera behaviour (ADR-0148) next to an `OrbitCameraComponent`. It writes the target and the distance of the orbit; the yaw and the pitch stay the orbit's.
- The camera stands at the smallest distance at which the sphere of every target fits a window of the picture, between a minimum and a maximum. The computation is direct, without iteration. The field of view is never changed to frame.
- The target and the distance are damped, each with a half-life in seconds. The damping is solved exactly for a goal that moves in a straight line during the frame.
- The world poses these cameras after all its entities and before the cutscene shots (ADR-0355), which win. A shot of a director on a game-driven clock, posed in its own step, wins too. A playing camera track of the same entity wins too.
- Targets are entity names in the data, or entities given by code. Every key of the data is optional; an invalid value fails the load with the component and the key.
- An entry from another camera and a change of the group are eased blends in seconds, made by this component. There is no general manager of virtual cameras.

## Consequences

- A setting stays right when the field of view, the angle or the screen changes. At a constant speed the pose is the same at 30, 60 and 144 frames per second.
- The distance is not the one a formula of an existing game gives: the author accepted it.
- The most demanding target sets the distance, so its speed can change at once; the damping softens it.
- The orbit has no roll, so a blend loses the roll of its source. The picture offset, the picture scale and the depth planes are not blended.
- The camera is expected to have no parent, like the other behaviours.
- `World.UpdateBody` has one more pass; a world without such a camera only reads an empty list.
