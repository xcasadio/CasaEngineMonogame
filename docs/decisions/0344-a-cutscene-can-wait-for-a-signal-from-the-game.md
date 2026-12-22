# ADR-0344: A cutscene can wait for a signal from the game

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [seconds-fades-mask-transitions-and-cutscene-signals-tasks.md](../tasks/seconds-fades-mask-transitions-and-cutscene-signals-tasks.md), branch `chantier/seconds-fades-mask-transitions-and-cutscene-signals` (points P1 to P18 approved by the author with their recommendations on 2026-12-22), points P4 to P7.

## Context

- The `Event` action raises `CutsceneDirector.EventRaised` and does not wait for an answer (ADR-0302). The director offers `Play`, `Stop` and, on a clock the game advances, `Step` (ADR-0304); it has no pause, and no action waits for the game.
- The coroutines of a play are owned by its director; `WaitFor` makes a wait in seconds last an exact number of steps on a game-driven clock (`CutsceneDirector.StepsFor`).
- A game system, a dialogue for instance, needs to hold a sequence until it is done, then let it go on.

How modern engines do it: Unity Timeline sends signals to the game with `SignalEmitter` and `SignalReceiver`, and the game holds the timeline with `PlayableDirector.Pause()` and `Resume()`. Unreal Sequencer has event tracks towards Blueprint, and `ULevelSequencePlayer::Pause()` then `Play()`. Godot has method call tracks in `AnimationPlayer`, `pause()` and `play()`, and in script `await` on a signal suspends a coroutine until it is emitted. Common: the sequence raises events towards the game, and the game holds it, by a pause or an explicit wait, then lets it go.

## Decision

- **Action and API (P4).** A new action `WaitSignal`: `{ "type": "WaitSignal", "name": "answered", "timeout_seconds": 2.5 }`. `name` is required and not empty; `timeout_seconds` is optional and, when given, greater than zero. `CutsceneDirector` gains `public void Signal(string name)` and `public bool IsWaitingForSignal(string name)`.
- **Signal sent early (P5).** `Signal` with no play in progress does nothing. During a play it is counted for that play, by name (ordinal); the first `WaitSignal` of that name reached, or already waiting, consumes one. The counts are cleared at each `Play`, at `Stop` and at the end of a play. So a handler of `EventRaised` that answers at once does not hold the sequence forever.
- **Timeout (P6).** Without `timeout_seconds` the wait has no end. With it, the action ends when the delay is over, through the same wait as `Wait`, so in exact steps on a game-driven clock. Ending by timeout is not a failure: the next action runs. The debug snapshot shows the active `WaitSignal`, the name it waits for, and why it ended (`Signal` or `Timeout`).
- **Clocks.** `WaitSignal` runs on the world's clock and on a game-driven clock; it is checked at each update of its director.
- **No pause (P7).** The director gains no `Pause` and `Resume` here: a correct pause also suspends clips, moves, audio and fades already started, as `PlayableDirector.Pause` does, and is a chantier of its own. `WaitSignal` covers the need to hold a sequence.

## Consequences

- Gameplay code holds a cutscene at a chosen point and releases it, without polling and without stopping it.
- A `WaitSignal` with no timeout and no sender holds the play until it is stopped: this is also how a test or a demo keeps a play running (ADR-0341 uses it to replace a `WaitFrames` of `int.MaxValue`).
- An engine without this record reads `WaitSignal` as an unknown action type.

See also: ADR-0302, ADR-0304, ADR-0341.
