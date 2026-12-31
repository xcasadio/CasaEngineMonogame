# ADR-0552: A preview document does not repeat what its playback bar shows

- **Status**: Accepted
- **Date**: 2026-12-27
- **Source**: this chantier: feedback of the author on the playback bar, 2026-12-27. Replaces the status word rule of ADR-0139 (P16).

## Context

After ADR-0550, the time, the duration and the play or pause state of the five previews are in the playback bar. The documents still wrote them a second time, in the Inspector or above the view, and wrote some messages twice (the particle preview message, the problems of the particle and visual effect previews).

## Decision

- The Inspector and the view of a preview document do not write the time, the duration, the speed, or the playing, paused, seeking and stopped states.
- What the bar does not show stays: how a play ended (`Completed`, `Failed`, `Invalid`, `finished`, `ended`), the step and rate of a visual effect, the blend partner, root motion and last event of a clip.
- Errors and warnings are written once. The problems of a particle or visual effect preview are in the **Problems** category of the Inspector; the line above the view says the state and points to it.

## Consequences

The status line of the cutscene preview no longer starts with the transport word (ADR-0139, P16). A problem of a particle or visual effect preview is read in the Inspector, not above the view.
