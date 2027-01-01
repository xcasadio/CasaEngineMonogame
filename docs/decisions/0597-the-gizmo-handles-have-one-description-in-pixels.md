# ADR-0597: The gizmo handles have one description, in pixels

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/recreate-editor-gizmo/design.md`, decision D3, approved by the author on 2026-12-31; defects G3, G6, G7, G18 and G22 of `docs/audits/gizmo-audit.md`

## Context

- The grab zones were boxes in the world, the picture was lines and meshes: they did not coincide, and in two modes part of the zones was tested near the world origin.
- The size on screen followed the distance to the camera only, not the field of view, the view height or an orthographic height.
- ADR-0433 asks a handle to stay visible and usable at every angle.

## Decision

`GizmoLayout` projects the gizmo into shapes in pixels of the view: lines, discs and convex polygons. The drawing fills these shapes and the pick measures the distance of the pointer to the same ones.

An axis is 100 pixels long by default (50 to 200 by setting), in perspective as in orthographic. A view lower than four times that size shortens the axes, rings and squares in proportion. Lines, centre and heads keep their thickness (decision of the author, amended 2027-01-01, after the trial showed that a size of 200 drew thinner handles than a size of 100).

Pick margins: 8 pixels around the centre of the centre handle, 6 around an axis or a ring, 4 around a plane square. The centre goes first, then the nearest shape, then the closest to the camera; the front of a ring goes before the back of another.

Two cases overlap on the screen. An axis that points to the camera ends in a disc under the centre handle, taken from 8 to 14 pixels. A plane square seen from less than 10 degrees wins over an axis on its length.

Alternative: test rays against volumes in the world, as before. Not taken: it needs a second description of the handles that has to be kept equal to the picture.

## Consequences

- What is drawn is what is grabbed; a change of the shapes changes both.
- The layout needs no graphics device and allocates nothing per frame.
- ADR-0433 stays: every handle remains usable at every angle.
- The margins are fixed in pixels and do not follow a shrunk gizmo.
