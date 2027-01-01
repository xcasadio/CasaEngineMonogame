# ADR-0591: The viewport reads the objects a click can take in the world, at the click

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2027-01-01-remove-viewport-selection-pool/design.md` (D1 to D3), approved by the author; findings in `docs/audits/viewport-selection-audit.md`

## Context

The gizmo held a list of the objects a click could take (`Gizmo.SetSelectionPool`). The world viewport rebuilt it, with an adapter per object, at each entity that entered or left the world and at each selection change: work proportional to the world for each event, in each viewport. The same rebuild reset the selection to one object, so a multiple selection, a selected sub-component or a drag in progress did not survive an entity entering. A list built ahead could also be stale, for instance after code hid an entity or replaced a root component.

## Decision

- The gizmo keeps no list. `Gizmo.SelectEntities` takes the candidates as a parameter, and the viewport reads them in the world at the click: the root of each entity and of its descendants (hidden ones according to the setting), plus what is already selected. `SetSelectionPool` and `GetSelectionPool` are removed from `Gizmo` and from `TransformGizmoComponent`, without an `[Obsolete]` period.
- `TransformGizmoComponent` keeps an adapter for the selected objects only.
- The events of the world do not reset the selection: an entity that enters changes nothing; a selected entity that leaves is removed alone; the whole selection is cleared only when the primary object (the first, the one the Hierarchy and the Inspector show) leaves, or when the world is cleared or replaced.
- The editor giving back the primary object already held changes nothing; giving another object replaces the selection.

## Consequences

- The viewport does no work for an entity that enters. A click walks the world once: its cost grows with the world (about 3 ms at 10 000 entities in the audit).
- Code that used the removed members of `GizmoTools` no longer compiles: it passes its objects to `SelectEntities`.
- A selection whose primary object is a sub-component is still reduced to it after a command, because the editor gives the entity before the component.
- Kept alternatives rejected: rebuilding the list at the click (same work, a list that can go stale) and picking through the visibility index (it does not hold lights, cameras and empty child entities).
