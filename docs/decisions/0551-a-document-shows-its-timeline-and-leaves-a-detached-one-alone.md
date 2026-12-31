# ADR-0551: A document shows its timeline when it opens, and a detached timeline stays where the user put it

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-unify-timeline-transport/design.md` (D6), approved by the author on 2026-12-26 (question Q1). Extends the hosting of ADR-0137 to every timeline.

## Context

Only the cutscene brought its timeline to the front when it opened; the other documents added their tab behind the active one, and a closed timeline could not be shown again. With the playback buttons in the timeline, a hidden or lost timeline hides them. The presence test read the docked tree only: a timeline detached into a floating window was added a second time when its document came back (observed on 2026-12-26).

## Decision

- Opening an asset whose document has a timeline shows the timeline in front of its group.
- When the active document changes, a timeline that comes back is in front only if it was in front when it left (`ContextualPanelTabs`).
- `Windows > Timeline` is listed while the active document has a timeline; it adds the panel again if it was closed, and brings it to the front.
- A floating timeline counts as present: it is never added a second time, and is left floating. It is still not removed when another document becomes active; it then shows nothing.
- The automation names `--activate-panel effecttimeline` and `particletimeline` join `animation2dtimeline` (or `timeline`) and `cutscenetimeline`.

## Consequences

- The buttons of a preview are visible after its document opens.
- A user who prefers another tab keeps it while switching documents, not when opening an asset.
