# ADR-0306: Parallel branches start on the step of a game-driven clock

- **Status**: Proposed
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/sequence-parallel-steps-tasks.md` (decisions D1 to D4, choices P1 to P4 approved by the author on 2026-12-11)

## Context

ADR-0304 lets a game advance a cutscene director by `Step()`, so that waits, gestures, clips and events fall on exact steps. A game often writes an action as a `Parallel`: a main branch (clips, gestures, events) next to tracks placed by `At` (a sound, a move, an impact event). It expects a track of N steps to fire on step N of the play, as it would in a `Sequence`.

That is not the case at `06d51b4be`:

- **Branches start one step late.** The `Parallel` starts each branch with `CoroutineManager.StartCoroutine`, then waits on each handle (`CutsceneActionCoroutineFactory.cs:743-768`). `StartCoroutine` queues the coroutine (`CoroutineManager.cs:38-50`), and `Update` runs only the coroutines that were active when it began (`:133-138`). A director on a game-driven clock runs one `Update` per `Step()` (`CutsceneDirector.cs:86-111`). So a branch started during step k first runs on step k + 1.
- **The join is one step late too.** The parent sits before its branches in the active list, so it checks their handles before they run in the same `Update`. It sees their end one step later.
- A game measured the effect: every action whose root is a `Parallel` played one step late compared to the same content in a `Sequence`, and it had to prime each play with an extra `Step()`.

Unity's `PlayableDirector` in `DirectorUpdateMode.Manual` is advanced by the game (https://docs.unity3d.com/ScriptReference/Playables.DirectorUpdateMode.Manual.html), and `PlayableDirector.Evaluate` evaluates the whole playable graph of the timeline at the director's time in one call (https://docs.unity3d.com/ScriptReference/Playables.PlayableDirector.Evaluate.html). Tracks that start together are evaluated together. The game-driven clock should give the same guarantee.

## Decision

- **D1. Game-driven clocks only.** A director that the world advances keeps its behaviour exactly.
- **D2. Measured in steps.** In a `Parallel`, an `Event` at the head of a branch is raised on the `Parallel`'s first step, and an `At` of N / rate seconds in a branch on step N of the `Parallel`, as in a `Sequence`.
- **D3. No allocation per step.**
- **D4. An endless `Repeat` lap that takes no step fails.** On a game-driven clock, a lap passes a step only when the director's step count has advanced during it. A lap that is a `Parallel` whose branches all end on the step they start then fails like a `Sequence` lap, with the same message, and `Step()` always returns. Today such a lap plays one lap every two steps: that behaviour changes.
- **P1 (a). Start and end.** The branches start on the step the `Parallel` starts, and the `Parallel` ends on the step its last branch ends.
- **P2 (a). Same-step coroutines.** The `CoroutineManager` of a game-driven director runs, inside one `Update`:
  1. the coroutines active when the update began, once each, in order;
  2. then the coroutines started during the update, once each, in the order they were started, until none is left;
  3. then again, once, any coroutine waiting on a handle that ended during the update, and so on until no coroutine moves.

  An instruction such as `WaitForFrames` is still checked once per update, so waits keep their step counts. The world's manager is unchanged. The `PlayClip` with `wait: "none"` waits one step before its first posing step, so that step k is still posed on step k.
- **P3 (a). A `Play` during a step starts on the next step.** A play started by an event or `Ended` handler while its own director is stepping runs from the next step, as today.
- **P4 (a). Demo numbers.** The steps of the demo are measured again and written down.

## Consequences

- A `Parallel` is transparent in steps: its tracks fire on the steps written in the asset. A game no longer needs a priming step.
- Plays that hold a `Parallel` end earlier, by one step at each `Parallel` that another action follows. Step counts measured on the old behaviour (the demo's `arrived`, `hit`, `done`) change.
- An endless `Repeat` whose lap takes no step now fails on a game-driven clock instead of playing every other step (D4).
- The world's director keeps the one-update delay of its `Parallel` branches. Changing it is separate work.
