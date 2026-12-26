# ADR-0505: A logged error pauses the game at the start of the next frame

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: `openspec/changes/add-standalone-debug-remote/design.md` (D5)

## Context

An error logged while a game runs scrolls away: the state that caused it is gone when somebody reads it. Any thread logs, the
audio thread included, and `Logs` kept its loggers in a list that could not change while another thread wrote.

## Decision

- `errors.pause` is off by default. While on, a logger of the game notes the errors; the game thread pauses with
  `SimulationClock.PauseAndDropSteps` before it computes the next frame: the steps still asked for are given up and counted as
  an interruption, so `debug.run` reports them as abandoned.
- A message that already paused the game does not pause it again. At most 32 messages are remembered, until `errors.clear` or the
  end of the play session.
- `DebugToolRegistry.RequestPause(string reason)` is public and does nothing while the tools are off or left out of the build.
  Each request pauses again.
- `Logs` keeps its loggers in an array replaced by a copy at each change, and gains `RemoveLogger`.

## Consequences

- The frame that logged the error runs to its end: the state seen is the one after it.
- A logger may be written to once more after it was removed, by a thread that had already started to write.
- `Logs.Close` closes and drops every logger, this one included.
- In the editor, an exception of a draw still stops the play session (ADR-0503).
