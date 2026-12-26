# ADR-0433: Gizmo drags stay in proportion at grazing angles

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: request of the author on 2026-12-24 (a move of a few pixels could become a gigantic displacement); the measures are in `CasaEngine.Tests/Editor/GizmoGrazingAngleTests.cs`
- **Acceptance**: the behaviours were submitted to the author, who accepted the manual check on 2026-12-24 ("recette OK pour tout"). The rule below 20 degrees for an axis (commit `c8c58e431`) was finished while the author was testing, so the author may not have seen it.

## Context

- A translation or a scale was the difference between two intersections of the pointer ray with a fixed plane of the handle: Z for X and XY, X for Y, Z and YZ, Y for ZX. Nothing looked at the angle between that plane and the view.
- Seen from its edge, the plane gives an unbounded distance per pixel, and none once the ray misses it. Measured in perspective: up to 6675 times the pointer at 0.1 degree, and no move at 0 degree.
- An axis across the view was dead or unstable when its fixed plane was seen from the edge, although other planes that hold the axis face the camera.
- At an ordinary angle too, a pointer that came near the horizon of the plane sent the object away without limit.
- An axis could go against the hand. When the usual plane is seen at a small angle, its other direction is nearly over the axis on the screen, so a hand slightly beside the axis decides the result. Measured with the hand up to 80 degrees off the axis: reversed in 21.5 % of the pulls between 10 and 20 degrees, by up to 4.4 times the pointer.
- The plane was read again at each frame, so a change of space or pivot during a drag made the object jump.

## Decision

- The plane of a drag is chosen at the press and kept to the release, with the axes and the position of the gizmo at the press (`GizmoDragPlane`).
- A plane handle uses its own plane from 10 degrees between that plane and the view, as before.
- An axis uses its usual plane from 20 degrees between that plane and the view, as before. Below 20 degrees, it uses the plane that holds it and faces the camera the most: the object then goes the way of the hand along the axis on the screen.
- If the best plane is still below 10 degrees (a plane from its edge, an axis from its end), the drag is measured on that plane tilted to 10 degrees, and carried over to the axis or the plane of the handle.
- The line of a pixel is never taken closer than 5 degrees to the plane. Near the horizon and past it, the object stops at that limit.
- The handle stays visible and usable at every angle.

Alternatives: hide the handle or make it inactive at a grazing angle, as other editors do. Not taken: it changes what can be clicked, and a drag that starts at an ordinary angle still needs the limit. Use the best plane of an axis at every angle: it would never reverse an axis, but it changes the ordinary drags when the hand is not on the axis. Not taken; the limit of 20 degrees leaves every drag above it as it was.

## Consequences

- A small move from the centre of the gizmo is multiplied by 1 / sin(10 degrees), 5.8, at most. The perspective adds to it: 6.0 measured for 10 pixels, 8.1 when the far end of an axis is held. During a drag, a pixel moves the object at most 11.5 pixels of the place it has reached.
- A translation depends on the position of the pointer only, not on the path or the frame rate: the pointer back at the press puts the object back. This is not true of the uniform scale, which multiplies at each frame, nor of a scale that has reached 0.
- Below 20 degrees no pull reverses an axis, for a hand up to 80 degrees off it. Above, nothing changes: the axis can still be reversed when the hand is more than 35 degrees off it, in 14.5 % of the pulls between 20 and 30 degrees (up to 1.6 times the pointer), 7.6 % between 30 and 45 degrees (0.8) and 1.3 % beyond (0.2).
- Below 10 degrees the object does not stay under the pointer in depth.
- An object cannot be dragged on a plane past the point seen 5 degrees below its horizon, about 11 times the height of the camera above that plane away. A second drag, or the camera moved, goes farther.
- A change of space during a drag applies to the next drag.
- The component handles (ADR-0398) use the same gizmo and get the same behaviour. The rotation does not use a plane and does not change.
