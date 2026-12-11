# ADR-0305: Cutscene clips may start at a given time

- **Status**: Proposed
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/sequence-clip-start-tasks.md` (decisions D1 to D3, choices P1 to P4 approved by the author on 2026-12-11)

## Context

A game that plays the idle loop of its characters through a cutscene may want to start that loop at a time of the clip that the game chooses when it starts the play. For example, each character resumes its loop shifted by a number of frames held in the game state, so that two identical characters do not move together.

Other engines offer this:

- Unity Timeline: `TimelineClip.clipIn`, the local offset time of a clip (https://docs.unity3d.com/Packages/com.unity.timeline@1.8/api/UnityEngine.Timeline.TimelineClip.html).
- Unreal Engine: the `InTimeToStartMontageAt` argument of `UAnimInstance::Montage_Play` (https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/UAnimInstance/Montage_Play).
- Godot: `AnimationPlayer.seek` after `play` (https://docs.godotengine.org/en/4.3/classes/class_animationplayer.html).

Facts of the code at `06d51b4be`:

- **A clip always starts at time 0.** `TryStartPlayClip` sets the speed, then calls `CrossFadeToAnimation` when `fade_seconds` > 0, else `PlayAnimation(clip, loop)` (`CutsceneActionCoroutineFactory.cs`). No field sets a start time.
- **Seek raises nothing.** `SkinnedMeshComponent.SeekAnimation(seconds)` only samples the pose: it raises no clip event (ADR-0304 P6).
- **Play parameters.** `MoveRelative.stop_distance_add` names a play parameter added to `stop_distance` (ADR-0303 P3). `CutsceneDirector.ReportMissingParameters` makes a play `Invalid` when a named parameter is not given.
- **Manual clock.** Under a director on a clock the game advances, step k of a clip shows `(k + 0.5) / rate × speed` (ADR-0304 P3).

## Decision

- **D1. Additive.** Without `start_seconds` and `start_seconds_add`, `PlayClip` keeps its behaviour and its written format. The two fields are written only when they differ from their default.
- **D2. Clip seconds.** The start time is in seconds of the clip, at speed 1: `start = start_seconds + parameter`. The speed then applies to the elapsed time.
- **D3. Manual clock.** Under a manual director, step k shows `start + (k + 0.5) / rate × speed` (ADR-0304 P3 shifted by `start`). A clip that does not loop ends on step `StepsFor((duration − start) / speed)`, at least 1.
- **P1. Two fields.** `start_seconds` is a number ≥ 0, default 0. `start_seconds_add` names a play parameter added to it, on the model of `stop_distance` and `stop_distance_add`. A missing parameter makes the play `Invalid` at `Play`, as for `stop_distance_add`.
- **P2. Start past the duration.** A looping clip starts at `start` modulo its duration. A clip that does not loop starts at its duration: it shows its last pose and ends on the first step (manual director) or the first update (world director). A negative or non-finite start, from the parameter, fails the action with a message that names it.
- **P3. No fade with a start.** The validator refuses a `PlayClip` that has both `fade_seconds` > 0 and a start time (`start_seconds` > 0 or `start_seconds_add`).
- **P4. Events before the start.** Event keyframes placed before `start` are not raised: the clip begins at `start`, like a clip-in. Only the keyframes it crosses afterwards are raised. Under a manual director, the dispatch of the first pose starts from `start`.

## Consequences

- A game starts a loop or a one-shot clip at any time of the clip, fixed in the asset or chosen at `Play` through a parameter.
- A start time and a fade cannot be combined; a later chantier may lift P3 if a need appears.
- A clip-out (end time) or a play range is not covered.
