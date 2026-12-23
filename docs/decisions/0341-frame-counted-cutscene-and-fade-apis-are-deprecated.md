# ADR-0341: Frame-counted cutscene and fade APIs are deprecated

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: this chantier: [seconds-fades-mask-transitions-and-cutscene-signals-tasks.md](../tasks/seconds-fades-mask-transitions-and-cutscene-signals-tasks.md), branch `chantier/seconds-fades-mask-transitions-and-cutscene-signals` (points P1 to P18 approved by the author with their recommendations on 2026-12-22), points P16, P17 and P18. Replaces, on the point of the unit of duration, ADR-0088 (`WaitFrames`, `FadeScreenFrames`, `StartFadeFrames`) and the frame unit of ADR-0172; those records are not edited.

## Context

- ADR-0088 added durations counted in game updates: the action `WaitFrames` (`frames`), the action `FadeScreenFrames` (`from`, `to`, `frames`, `layer`, `blend_mode`, and the wipe of ADR-0172) and the two overloads of `ScreenEffectService.StartFadeFrames`. A frame has no fixed duration: its length depends on the rate the game runs at.
- With ADR-0340 the action `FadeScreen` does everything `FadeScreenFrames` does, in seconds. `Wait` waits in seconds; on a clock the game advances it lasts an exact number of steps (`CutsceneDirector.StepsFor`, ADR-0304).
- Users in this repository at `main` = `521052afc` (search `rg "FadeScreenFrames|StartFadeFrames|WaitFrames|WaitForFrames"` outside `docs/`, definitions excluded): the cutscene runtime (factory, validator, serializer, action types, director, service), the cutscene editor services (`CutsceneActionCatalog`, `CutsceneActionDuration`, `CutsceneActionPropertyEditor`, `CutsceneActionSummary`, `CutsceneReadOnlyDocumentBuilder`, `CutsceneTimelineProjection`), `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs` (a `WaitFrames` of `int.MaxValue` that holds the loop), the two cutscenes of `Projects/TimedScreenSample` and their `README.md`, and about thirty test files of `CasaEngine.Tests`. Projects outside the repository may write these actions in their own `.cutscene` files; the engine cannot list them.

How modern engines do it: Unity, Unreal and Godot express gameplay and sequence durations in seconds (`Time.deltaTime`, `DeltaSeconds`, `delta`); a frame counter exists for diagnostics (`Time.frameCount`, `Engine.get_process_frames()`), not as the unit of a sequence. Deprecation goes through `[System.Obsolete]` before a removal in a later major version, the .NET practice Unity follows for its own APIs.

## Decision

- **Step 1, deprecation.** `ScreenEffectService.StartFadeFrames` (both overloads), `WaitFramesCutsceneActionData` and `FadeScreenFramesCutsceneActionData` carry `[Obsolete]` (a warning, not an error) whose message names the replacement in seconds and this record. The validator adds a warning to each `WaitFrames` and `FadeScreenFrames` action, naming its replacement; the play goes on (P17). The cutscene editor no longer offers the two actions in its add menu; an existing action stays editable. The engine's own reading, writing and running of these actions suppress the warning locally (`#pragma warning disable CS0618`), and nothing else changes in their behaviour.
- **Step 2, migration of the engine's users.** The demos, samples and tests of this repository stop using the frame APIs, except the tests that prove the deprecated behaviour and its warning: a `WaitFrames` of `int.MaxValue` becomes a `WaitSignal` that no one signals (ADR-0344); a `WaitFrames` of N on a clock the game advances becomes a `Wait` of N / `StepsPerSecond` seconds, the same number of steps through `StepsFor`; elsewhere a `Wait` in seconds or a wait suited to the test.
- **Step 3, removal.** Once step 2 is done and the author confirms that the projects outside the repository have migrated, the three APIs and their branches are removed. `WaitFrames` and `FadeScreenFrames` then read as unknown action types, and the validation message points to the migration note (P18). This step is not taken by this record's chantier until that confirmation; its date will be recorded in a later record.
- **Kept (P16).** The coroutine instruction `WaitForFrames` stays: it is how a wait lasts an exact number of steps on a game-driven clock. `CutsceneDirector.PlayElapsedFrames` stays: it is a diagnostic counter.
- **Migration note.** `WaitFrames` of N becomes `Wait` of N / rate seconds; `FadeScreenFrames` becomes the explicit `FadeScreen` of ADR-0340 with the same `from`, `to`, `layer`, `blend_mode` and wipe keys, and `duration_seconds` = N / rate. The rate is the one the content was written for; no automatic converter is provided (P18), because a frame has no fixed duration and only the author of the content knows that rate.

## Consequences

- No unit frame remains in the public surface of cutscenes and screen fades once step 3 is done; until then, existing files load and play as before, with a validation warning.
- Code that calls the deprecated APIs gets a compiler warning (CS0618) and keeps working.
- The removal is a breaking change of the format and of the public API, announced by this record and by the warnings of step 1.

See also: ADR-0088, ADR-0172, ADR-0304, ADR-0340, ADR-0344.
