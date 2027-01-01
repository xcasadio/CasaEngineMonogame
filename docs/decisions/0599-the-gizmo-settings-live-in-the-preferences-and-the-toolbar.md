# ADR-0599: The gizmo settings live in the preferences and the toolbar

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/recreate-editor-gizmo/design.md`, decision D6, approved by the author on 2026-12-31; defect G19 of `docs/audits/gizmo-audit.md`

## Context

- The snap steps were fixed in the code, snapping and the pivot had no display, and the size of the gizmo had no setting.

## Decision

The size and the three steps are preferences of the user, in a `gizmo` block of the preferences file (ADR-0091): size 100 pixels per axis (50 to 200), move step 5 units, rotate step 30 degrees, scale step 0.5 of the factor.

The toolbar shows snapping, the snap to the world grid, the three steps and the pivot on a second row, so that the tools and the Play controls of the first row stay visible. The steps it offers are 0.1, 0.25, 0.5, 1, 5, 10 and 50 units; 1, 5, 10, 15, 30, 45 and 90 degrees; 0.1, 0.25 and 0.5 for the scale. A preference stays between the first and the last of its list; a value between them is listed with the others.

Snapping, the grid, the pivot, the mode and the space stay per view, for the session.

The keys O, I and P, and 4, are ignored while Ctrl is held.

Alternative: keep the settings per project. Not taken: they are habits of the user, like the camera preferences.

## Consequences

- A step chosen in a view is the step of every view, and of the next session.
- A gesture in progress keeps the steps of its press.
