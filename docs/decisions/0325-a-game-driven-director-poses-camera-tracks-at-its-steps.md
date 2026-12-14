# ADR-0325: A game-driven director poses camera tracks at its steps

- **Status**: Proposed
- **Date**: 2026-12-14
- **Source**: this chantier: `docs/tasks/cutscene-driven-camera-tasks.md` (decisions D1 to D6, choices P1 to P7 approved by the author on 2026-12-14). Amends [ADR-0304](0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md) P4, [ADR-0266](0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md) P6 and [ADR-0320](0320-a-camera-track-may-follow-an-entity-or-a-bone.md) (its Context and its last Consequences line).

## Context

A game that advances its sequences at its own fixed rate (`CreateCutsceneDirector(rate)` and `Step()`, ADR-0304) wants a camera that is exact at that rate and that follows a model animated by the same steps. Engines in wide use sample a camera clip at the time of the sequence that plays it (a Cinemachine clip driven by its Timeline, a camera track of an Unreal Level Sequence), not at a time of its own.

Facts of the code at `2336c4484`:

- A director on a clock driven by the game refuses `PlayCameraTrack` and `StartCameraTrack`: "the camera track advances on the world's updates" (`CutsceneDirector.GetWorldTimeReason`, ADR-0304 P4). `ReportWorldTimeActions` walks the tree and the error makes the play `Invalid`. ADR-0320 Context states the refusal and plays a followed track on a director of the world.
- `Step()` detaches the pending roots, updates its coroutines once (`delta = 1 / StepsPerSecond`), counts the step, then advances the play clock (`AdvancePlayClock`, the seconds are computed from the count, ADR-0304 D2). There is no phase after all the poses. The order of the coroutines inside one step is the order in which the branches started (ADR-0306 P2).
- `PlayClip` on a director of steps poses at once, post-processing included, so a bone read after the pose in the same step sees that step.
- `CameraTrackComponent` keeps its own clock: its `Update` adds the delta of the world to a time, finds the frame, poses it by `SetPose` (the single entry, ADR-0320) and ends the play on the first update after the last frame, having posed the last key once more.
- `CameraTrackAsset` is immutable and shared by the asset cache.
- With render interpolation (ADR-0323) only the local transform of an attached root is interpolated, and a director never attaches a camera: its owner does (ADR-0320 D8).

## Decision

- **D1. A camera track played by a director of steps is driven.** `PlayCameraTrack` is no longer refused on a clock driven by the game. The component keeps a driven play, internal, where its own `Update` reads neither the time of the world nor the followed source (P4), and a method called by the director poses the step it is given (P2, P3), at the position the component computes from the step count. The pose goes through `SetPose` and through the sampling of `CameraTrackAsset`: there is no second sampler. The world's director keeps its behaviour for both camera actions.
- **P1. The pose is made in a phase of `Step()`.** The phase comes after the update of the coroutines and the count of the step, before the advance of the clock. The director poses each track it drives, so after every `PlayClip` and `MoveBy` of that step, whatever the order of the branches. A camera that follows a bone (ADR-0320) reads the bone posed in that same step, with no lag of one update of the world. The camera reads its source at the phase of the director that drives it: a model posed by another director of steps must be advanced before, which is the order of the `Step()` calls of the game.
- **P2. The key shown at step k.** The position on the track is `k * (num / den) / rate`, where `k` is the number of steps since the step of the `Play` (0 at the step of the `Play`), computed from the count and never accumulated: a key is whole with `step` and exact with `linear` and `hermite`. A track at the rate of the director shows its key k at step k.
- **P3. A driven track ends on the step that shows its last key for the last time.** At the phase of step k, if the position of step k + 1 reaches `LastFrame + 1`, the track poses its last key and ends. A following `PlayCameraTrack` of a `Sequence` poses its key 0 at step k + 1: no step is lost between two pieces. The rule of the world (end on the first step that goes past, with the last key shown once more) would cost one step at each cut.
- **P4. Nothing between two steps.** A driven play poses nothing in the updates of the world: only the director poses it.
- **P5. `StartCameraTrack` stays refused on a clock driven by the game**, with a new reason: the track outlives the cutscene and only the director would advance it.
- **P6. A track with a video clock (`clock`) fails on a director of steps.** The `PlayCameraTrack` fails when it starts, with a message that names the action, the entity and the reason.
- **P7. Render interpolation is unchanged.** The owner attaches the camera (ADR-0320 D8). The start of a piece is a cut: when the camera (the component the track poses, the root of its entity) shares the clock of the director, its transform interpolation is reset at the step of the `Play`, after the first pose of the piece, as `ResetIfPlacement` does for a gesture of zero seconds.
- **D2. No allocation per step.** The director keeps one list of the driven plays, reused and cleared; the phase allocates nothing.

Rejected alternatives:

- **Pose in the coroutine of `PlayCameraTrack` (P1 b).** The order would depend on the order in which the branches started (ADR-0306 P2), so a camera could read the bone of the previous step.
- **Show the key of the middle of the step, (k + 1/2) / rate (P2 b), as the state time of a clip does (ADR-0304 P3).** A track at the rate of the director would no longer show its key k at step k.
- **End by the rule of the world (P3 b).** One step too many at each cut between two tracks.
- **Pose the followed source in each update of the world (P4 b).** The camera would move between two steps of the model.
- **Pose `StartCameraTrack` while the play of the director lasts, then freeze it (P5 b).** The track would stop in the middle after the cutscene ends.
- **Ignore the video clock (P6 b).** A track that plays differently from its file, without a word.
- **The director attaches the camera for the interpolation (P7 b).** It reverses ADR-0320 D8.

## Consequences

- A game on steps gets a camera exact at its rate, and a camera that follows a bone shows no gap with the model of the same step. The witness is the same scene on the director of the world, where the camera reads the bone of the previous update.
- Existing tests of the director of the world stay as they are. The theory of the refused actions of the director of steps loses `PlayCameraTrack`.
- A game must call the `Step()` of the director that poses the model before the one that poses the camera that follows it (D6 of the plan).
- `StartCameraTrack` does not follow (ADR-0320) and is still refused on a director of steps.
- The editor preview keeps playing on the director of the world (ADR-0313): the driven play is not previewed.
- Amends ADR-0304 P4 (the camera actions leave the list of refused actions), ADR-0266 P6 (a track may be driven by a director) and ADR-0320 (the director of steps now plays a followed track).
