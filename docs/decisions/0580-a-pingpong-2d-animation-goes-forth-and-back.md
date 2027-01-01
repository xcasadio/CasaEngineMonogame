# ADR-0580: A PingPong 2D animation goes forth and back, without end

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/repair-animation-and-layer-playback/design.md` (D3), answers of the author of 2026-12-31 and 2027-01-01; S16-D10 of `docs/audits/retrodoc-defects-status.md`

## Context

`AnimationType.PingPong` was offered by the editor, saved and loaded, and played as `Once` (S16-D10).

## Decision

- A `PingPong` clip plays from 0 to its duration and back, and never finishes. A period is twice the duration. The elapsed time alone
  decides what is shown, whatever the update rate.
- The time of the clip (`CurrentTime`) goes back down on the way back. `Seek` takes an elapsed time.
- An event fires on the way forth and on the way back, once at each turn point. The event at 0 s also fires when the playback starts
  ([ADR-0617](0617-an-event-at-time-zero-fires.md)), and not again when the way forth leaves 0.
- The loop notification (`LastUpdateLoopTurns`, `AnimationLooped`) is raised at the end of each period. With the logical tick clock,
  a period is twice the ticks of the duration.
- The editor preview plays it the same way. With its **Loop** switch off it does one way forth and one back, and stops at 0.

## Consequences

- **A `.anim2d` of type PingPong now does what its name says**: it no longer stops at its duration, and `AnimationFinished` is no
  longer raised for it. None was found in the repository or in the games that use the engine (search of 2027-01-01, see the proposal).
- `Animation2dCompositionData.IsLooping` is true for `PingPong` too.
- The collision keyframes and the tracks are sampled at the time of the clip, so they are replayed in reverse on the way back.
