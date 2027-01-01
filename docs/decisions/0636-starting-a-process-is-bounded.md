# ADR-0636: Starting a process is bounded, in a project of its own

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: author's approval of 2027-01-01 of the fix proposed after Windows stopped creating new processes on the development PC; choice of the project accepted by the author the same day

## Context

On 2027-01-01 `Process.Start` did not return for programs Windows had not seen before: the caller waited in the kernel. A time limit or a cancellation given to a process only begins once the start has returned, so a publication waited without end and "Cancel" had no effect.

`ProcessLauncher` is in `CasaEngine.Shaders` and the other starts are in `CasaEngine.EditorServices`; neither referenced the other.

## Decision

- A new project without dependency, `CasaEngine.Processes`, referenced by `CasaEngine.Shaders` and `CasaEngine.EditorServices`. The runtime and published games do not reference it.
- `ProcessStarter.Start` starts the process on a thread of its own and waits 30 seconds at most, or until cancelled.
- While a start that was given up at the time limit has not returned, every later start is refused. A process it then gives is stopped, that one only.
- A start given up because it was cancelled is most often Windows being a little late: the next start waits for it for 2 seconds at most, then is refused with a message that asks to try again. Past the 30 seconds it is treated as the other case.
- Only the start is bounded. A compilation or a build keeps the time limits it had, and none where it had none.

## Consequences

- A caller gets a `ProcessStartTimeoutException` (a `TimeoutException`) where it used to freeze.
- The stuck thread cannot be freed, and a program that ends while it is stuck may stay in the process list until Windows answers.
- The state is per program: the editor, `casa-publish` and any other process each have their own.
- The wait also blocks the caller: a start on the game thread can still freeze the window for 30 seconds.
- Other starts of the repository keep calling `Process.Start` until they are moved to `ProcessStarter`.
