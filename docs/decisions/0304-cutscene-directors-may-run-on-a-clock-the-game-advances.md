# ADR-0304: Cutscene directors may run on a clock the game advances

- **Status**: Accepted
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/sequence-manual-clock-tasks.md` (decisions D1 to D4, choices P1 to P6 approved by the author on 2026-12-11)

## Context

A game that simulates its time in fixed steps may want to play reusable action sequences (ADR-0302, ADR-0303) in exact steps. One example is a game whose logic counts frames, draws its random numbers every frame and must replay a session identically. Its sequences must then raise their events, and end their clips and gestures, on steps known in advance, whatever the frame rate of the machine. Unity offers this with `PlayableDirector` in `DirectorUpdateMode.Manual`, advanced by `Evaluate` (https://docs.unity3d.com/ScriptReference/Playables.DirectorUpdateMode.Manual.html).

Facts of the code at `7a023b7ba`:

- **The director runs on the world.** A `CutsceneDirector` starts its coroutines on the world's `CoroutineManager` (`CutsceneDirector.cs:204`, `CutsceneActionCoroutineFactory.cs:719`). `WorldRuntimeSystems.Update` advances the play clocks with the variable frame delta (`WorldRuntimeSystems.cs:81-90`).
- **Waits drift in `float`.** `Wait` and `At` count down a `float` remainder that ends below 1e-6 s (`WaitForSeconds.cs`). With a remainder of `(float)(N/15)` and steps of `(float)(1/15)`, 195 values of N from 1 to 400 end one step late, the first at N = 59.
- **Clips advance with the entity.** A clip advances in `SkinnedMeshComponent.Update` with the entity's delta (`SkinnedMeshComponent.cs:378-387`). `AnimationController.Seek` only samples the pose: it raises no clip event and no finished or looped signal (`AnimationController.cs:283-300`).

## Decision

- **D1. Additive.** The world's director, extra directors without a clock, the `.cutscene` format and the validator do not change. Actions keep their meaning under a manual director, with three differences:
  - actions that follow the world's time are refused (P4);
  - a duration ends on a whole step by P2, not on the 1e-6 s remainder of `WaitForSeconds`;
  - a clip posed by the director stops on its last pose when the play ends, even a looping one (P5).
- **D2. Steps.** The manual clock counts whole steps, at a rate fixed when the director is created: a positive integer number of steps per second. The time of a step is steps / rate, computed in `double` from the step count.
- **D3. Only the game advances it.** The world never advances a manual director: only `Step()` does. Its coroutines run on a `CoroutineManager` of its own, updated by `Step()`.
- **D4. Exact values.** Gestures still set their exact final value (ADR-0303 D4). P2 only changes the step on which they end.
- **P1. API.** `WorldRuntimeSystems.CreateCutsceneDirector(int stepsPerSecond)` overloads the method of ADR-0302. `CutsceneDirector.Step()` advances it one step. `IsManualClock` and `StepsPerSecond` can be read. `Step()` on a director without a clock throws `InvalidOperationException`. Release and `Clear` are those of ADR-0302.
- **P2. End step.** A wait or a gesture of `s` seconds, with `s` > 0, ends after `max(1, ceil(s × rate − 0.001))` steps. A positive duration lasts at least one step, as a positive wait lasts at least one world update.
- **P3. Clip time.** On the k-th step since `PlayClip` started the clip (k = 0 on its first step), the clip shows `(k + 0.5) / rate × speed`, clamped to its duration. With STEP keys at j / rate, step k shows key k.
- **P4. World-time actions.** A cutscene that holds an action following the world's time is refused at `Play` under a manual director. The director's state becomes `Invalid`, with one message per action that names it.
- **P5. Clips.** The director advances a clip started by `PlayClip`. It pauses the clip and poses it at each `Step()` through an internal drive of the animation controller (`SkinnedMeshComponent.DriveAnimation`), not through `SeekAnimation`, which raises no clip event (P6). These calls do not count as another caller. When the play ends or stops, the clip stays paused on its last pose (ADR-0303 P2).
- **P6. Clip events.** The director raises the clip's event keyframes, `AnimationLooped` and `AnimationFinished` on the step that crosses them, by the same dispatch as normal playback.

## Consequences

- A fixed-step game plays cutscenes whose events, waits, gestures and clip ends fall on exact steps. The same steps give the same results, whatever the frame rate and the world's deltas.
- The three differences of D1 are the price of exactness. A cutscene written for both kinds of director should avoid world-time actions.
- The editor preview keeps using the world's director: a step-by-step preview is separate work.
- Other systems (physics, particles, sprites) keep the world's time.

## Amendment (2027-01-01): FadeMusic ends on the step of P2

`FadeMusic` added the step deltas in `float`, so a fade of N steps could end on step N + 1 (seen with 59 and 100 steps at 15 steps per second). On a game-driven director it now counts its steps and ends on `StepsFor(duration_seconds)`, as the other durations do, and ramps by one of those steps at each of them (a duration of 4.5 steps lasts 5, each moving a fifth of the way); on the world's director it is unchanged. Test: `CasaEngine.Tests/Cutscenes/ManualClockMusicFadeTests.cs`.
