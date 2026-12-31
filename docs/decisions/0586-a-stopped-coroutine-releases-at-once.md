# ADR-0586: A stopped coroutine releases what it holds at once

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [the plan](../../openspec/changes/repair-world-and-entity-state/design.md), D13 and D14, approved by the author on 2026-12-31 (findings S07-D1 and S07-D5 of the retrodocumentation)

## Context

`StopCoroutine` only marked a coroutine. Its `finally` blocks waited for the next update of the manager, which never comes when a cleared world is dropped, for the editor's script reload for instance. A `WaitForSeconds` kept and yielded again did not wait.

## Decision

- The `finally` blocks run during the call that stops the coroutine.
- A coroutine that stops itself runs them at its next return to the manager, in the same update.
- An error thrown by a `finally` block is logged and does not keep the other blocks or coroutines from being released.
- The slot is released after the traversal in progress, as before.
- A `WaitForSeconds` that has ended takes its whole duration again when it is yielded again. Shared by two coroutines at the same time, it stays wrong; `WaitForSecondsRealtime` and `WaitForFrames` are not changed.

## Consequences

- A `finally` block reads the state of the world at the time of the stop.
- Code that stopped coroutines and then used what their `finally` blocks give back must do that work first: `CutsceneDirector` finishes its screen fades and cancels its navigation agents before it stops them.
