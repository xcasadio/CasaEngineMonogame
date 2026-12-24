# ADR-0433: Gizmo drags stay in proportion at grazing angles

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: request of the author on 2026-12-24 (a move of a few pixels could become a gigantic displacement); the measures are in `CasaEngine.Tests/Editor/GizmoGrazingAngleTests.cs`

## Context

- A translation or a scale was the difference between two intersections of the pointer ray with a fixed plane of the handle: Z for X and XY, X for Y, Z and YZ, Y for ZX. Nothing looked at the angle between that plane and the view.
- Seen from its edge, the plane gives an unbounded distance per pixel, and none once the ray misses it. Measured in perspective: up to 6675 times the pointer at 0.1 degree, and no move at 0 degree.
- An axis across the view was dead or unstable when its fixed plane was seen from the edge, although other planes that hold the axis face the camera.
- At an ordinary angle too, a pointer that came near the horizon of the plane sent the object away without limit.
- The plane was read again at each frame, so a change of space or pivot during a drag made the object jump.

## Decision

- The plane of a drag is chosen at the press and kept to the release, with the axes and the position of the gizmo at the press (`GizmoDragPlane`).
- From 10 degrees between the view and the usual plane, that plane is used, as before.
- Below 10 degrees, an axis uses the plane that holds it and faces the camera the most.
- If the best plane is still below 10 degrees (a plane from its edge, an axis from its end), the drag is measured on that plane tilted to 10 degrees, and carried over to the axis or the plane of the handle.
- The line of a pixel is never taken closer than 5 degrees to the plane. Near the horizon and past it, the object stops at that limit.
- The handle stays visible and usable at every angle.

Alternatives: hide the handle or make it inactive at a grazing angle, as other editors do. Not taken: it changes what can be clicked, and a drag that starts at an ordinary angle still needs the limit. Use the best plane at every angle: not taken, it changes the ordinary drags.

## Consequences

- At the start of a drag, the object moves at most 1 / sin(10 degrees), 5.8 times the pointer. During a drag, a pixel moves it at most 11.5 pixels of the place it has reached.
- The position depends on the pointer only, not on the path or the frame rate: the pointer back at the press puts the object back.
- Below 10 degrees the object does not stay under the pointer in depth.
- An object cannot be dragged on a plane past the point seen 5 degrees below its horizon, about 11 times the height of the camera above that plane away. A second drag, or the camera moved, goes farther.
- A change of space during a drag applies to the next drag.
- The component handles (ADR-0398) use the same gizmo and get the same behaviour. The rotation does not use a plane and does not change.
