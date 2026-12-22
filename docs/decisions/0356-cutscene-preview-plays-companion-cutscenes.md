# ADR-0356: Cutscene preview plays companion cutscenes

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: [Cutscene preview companions plan](../tasks/cutscene-preview-companions-tasks.md), P1–P11, O1–O10 and the facts recorded by T0.1

## Context

A camera cutscene often moves no actor itself: in the game, the host plays it together with the cutscene that moves the actors, each on its own director (ADR-0302). The editor preview could play only the opened cutscene, on the director of the world (`CutscenePreviewSession`), so the camera could not be seen following the motion.

Facts of the code at `a065f1ec1`:

- `CutsceneBindingComponent`, the editor-only binding of a demo world (ADR-0313), held `cutscene_asset_id`, `roles` and `parameters`, nothing else. No cutscene action plays another cutscene; `ExitOnInput.next_cutscene` is announced by the preview, never played.
- `WorldRuntimeSystems.CreateCutsceneDirector()` creates extra directors on the time of the world. The world creates its `CoroutineManager` with `RunsStartedCoroutinesInSameUpdate = false`; `PlayCore` starts the root coroutine with `StartCoroutineOnNextUpdate`, and `Update` appends started coroutines to the active list in the order they were started and advances that list in order. So directors without a clock of their own, played outside an update in a given order, advance their roots in that order from the next update on. The branches of a `Parallel` start one update later on this manager.
- `WorldRuntimeSystems.PoseCameraShots` poses the camera shots of the world director and of the extra directors after the entities, so a camera that follows a bone reads the bone of the same update whatever the order of the directors (ADR-0328 P7).
- `PlayCore` records the local pose of each bound entity once, at `Play`, for `RestoreTransform` (ADR-0303).
- `CutsceneDirector.Stop` stops the coroutines of the director and its movement and navigation requests, then raises `Ended`, which ends its camera shots and visual effects and forgets bindings, parameters and recorded poses. No entity is put back in a pose, and a clip it started goes on.
- `ICutsceneEffectHost` has only `Audio`, `ScreenEffects` and `AllowGameRequest`. The preview host (`CutscenePreviewEffectHost`) keeps a single armed input and arms it for every `ExitOnInput` it is given; an `ExitOnInput` the host refuses is skipped without arming anything.
- The preview steps by the frame time while playing and by fixed steps of `CutscenePreviewTransport.StepSeconds` (1/60 s) while seeking and frame stepping. `PreviewWorldDriver.Clear` stops the extra directors of the old world without releasing them.

## Decision

- **Where the link lives (option A).** A binding lists its **companions**: other cutscenes that the preview of the bound cutscene plays with it. The link is editor data of the demo world, like the rest of the binding; the `.cutscene` format, the validator, the runtime and the directors do not change, and the game never reads it.
- **P1, format.** `CutsceneBindingComponent.Companions`, an ordered list of `{ "cutscene_asset_id": "<guid>", "start_seconds": <number> }` saved under `"companions"` only when not empty; `start_seconds` is written only when not 0. An entry that is not an object, has an empty or unreadable id, names the bound cutscene or a cutscene already listed, or has a start that is not finite is left out at load with a warning that names the component and the index. Additive API: `Companions`, `AddCompanion`, `SetCompanionCutscene`, `SetCompanionStart`, `RemoveCompanionAt`, `MoveCompanion`, which throw on the same cases.
- **P2, which companions.** Those of the binding the preview already uses for the opened cutscene, the first in entity order (ADR-0313). One level only: the companions of a companion's binding are not played, and the status line says so (O9).
- **P3, binding of a companion.** Its own binding in the same world, found by the same rule (`CutscenePreviewBindings.Resolve`). Without one it plays without roles or parameters, and is `Invalid` if it declares any (ADR-0302).
- **P4, directors and host.** The opened cutscene stays on the director of the world. Each companion gets a director from `CreateCutsceneDirector()`, created at every launch after the world is loaded and released with `ReleaseCutsceneDirector` before every rebuild, when the preview stops and at `Dispose`. Each companion gets a wrapping host (`CutscenePreviewCompanionHost`) that reads `Audio` and `ScreenEffects` from the preview host at each call and passes `AllowGameRequest` to it, except an `ExitOnInput`, which it records and refuses, so nothing is armed (O5). A `ChangeWorld` of a companion ends the preview as one of the opened cutscene does.
- **P5, start.** `start_seconds` is the instant of the clock of the opened cutscene where the companion starts. At 0 the companion is played at the launch. A positive start plays the companion **at its instant**: before each step, the preview walks a kept array of the companions not yet launched and plays those whose start is reached (clock ≥ start − 1/120 s), without allocation, LINQ or closure. So the pose recorded for `RestoreTransform` is the one of that instant, as with a game host. Wrapping the companion in `Sequence [Wait, root]` was rejected: it would record the pose of instant 0.
- **O2, negative start.** A pre-roll: at every launch, before the opened cutscene is played, the preview makes N = round(|most negative start| / `StepSeconds`) calls to its own `Step(StepSeconds)`, the step of the seek path, without sound and not counted in the play time; at step k the companion clock is (k − N) × `StepSeconds` and the companions due are played by the same rule as P5. The timeline keeps its 0.
- **P6, order at the same instant (O10).** Companions are played before the opened cutscene, in the order of the list; by the facts above their roots advance in that order within an update. Two cutscenes that drive the same entity are not arbitrated (ADR-0302).
- **P7, transport.** Play, pause, frame steps, speed, seeks and Restart act on the whole set, since all advance with the world; every replay from the start replays the companions.
- **P8, end (O3).** The state, the time and the end of the preview are those of the opened cutscene. When its play ends, whatever its state, the companions still running are stopped with `Stop`: their entities keep the pose of that instant.
- **P9, failures (O4).** A missing or unreadable asset, a binding in error, or an `Invalid` or `Failed` play of a companion does not stop the opened cutscene. The status line reads `Companions: '<name>' from <start> s, <state>` for each companion, with the message of a failure, the note that its `ExitOnInput` is not armed and the count of its own companions that are not played.
- **P10, timeline (O7).** Only the opened cutscene has rows and measured durations.
- **P11, Inspector.** A "Companions" category of `CutsceneBindingComponentEditor`: one group per companion (cutscene from the catalogue, `Start seconds`, Up, Down, Remove) and "Add companion". Each change replaces the whole list in one history entry, and is refused while the history is suspended.
- **O8, framing.** The 3D framing of the preview is unchanged: the entities bound to the opened cutscene.
- **O6, clock.** The preview plays on the time of the world; a preview on the steps of a game clock is out of scope (author's answer, 2026-12-22: the captures are there to see the camera follow the motion, not to be compared frame by frame with the game; a separate plan will add step accuracy if needed).

## Consequences

- The preview of a camera cutscene shows the camera following actors moved by another cutscene, with the same pose of the bone at each update as a host that plays both on two directors (tests in `CutscenePreviewCompanionSetTests`). `Projects/SkinnedAnimationSample` shows it with `Cutscenes/ApproachCamera.cutscene` and its companion `Approach`.
- A world without companions saves and plays exactly as before; no extra director is created.
- The pre-roll of a negative start runs at once at every launch, without the per-frame budget of a seek: its cost grows with the offset. A start is rounded to the step: at most 1/120 s off.
- A stopped companion is not put back; the pose of its entities depends on when the opened cutscene ended.
- A companion's `ExitOnInput` is never armed in the preview; its next cutscene is not announced.
- The gap with a game clock (O6), compared with a cutscene played in the game on a stepped director (ADR-0304):
  1. The body shows `(k + 0.5) / rate` on a stepped director, and with `sampleClipAnchorPoses` (ADR-0333) the camera anchor is read at `k / rate`, with interpolated drawing (ADR-0323); the preview samples continuously. The camera may be up to half a game step off what it follows in the game (33 ms at 15 steps per second).
  2. In the game a duration ends on a whole step, `max(1, ceil(s × rate − 0.001))` (ADR-0304 P2); in the preview at the float remainder of `WaitForSeconds`. A start may move by one game step (67 ms at 15 steps per second).
  3. `damp` halves the gap per step exactly in the game (ADR-0328 P3); in the preview the law is applied to the frame time: a close but not identical curve.
  4. An action that follows the time of the world is refused in the game under a stepped director (ADR-0304 P4); the preview plays it without notice.
  
  The preview is therefore not a measuring tool, and a capture of it is not compared frame by frame with the game.
- Deferred: an action that plays another cutscene in the game (option B), rows of the companions in the timeline, a preview on a game clock.

## Alternatives considered

- **B. An action that plays a sub-cutscene** (`PlayCutscene`): the form of the three engines below and useful in a game, but it changes the format, the validator, the runtime and the rules of the game clock; for this need the camera cutscene would play in the game a second time the cutscene the host already plays, and an enclosing cutscene would be needed for the preview.
- **C. Extra directors chosen in the preview** and remembered in `.casaeditor/cutscene-preview.editor.json`: a local preference, neither shared with the project nor written by a tool, that duplicates the binding of the demo world.
- **D. Play every cutscene the demo world binds**: implicit, without start or choice, and plays unrelated cutscenes.
- For a positive start, wrapping the companion in `Sequence [Wait, root]`: no per-step cost, but the pose recorded for `RestoreTransform` would be the one of instant 0.

## Modern equivalents

Each page was opened on 2026-12-22.

- **Unity Timeline.** A Timeline instance is nested in another through a Control track: the Control clip of the nested Timeline "is set to the same size" as it, and its duration is changed on the Control clip of the main Timeline ([Create a Sub-Timeline instance](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/wf-subtimeline.html)). A Control clip "controls a nested Timeline instance, Particle System, Prefab instance, or ITimeControl Script" ([Control clip common properties](https://docs.unity3d.com/Packages/com.unity.timeline@1.2/manual/insp_clp_ctrl_com.html)). The link is content of the main Timeline.
- **Unreal Sequencer.** The Subsequences track lets "additional sequence assets … be contained within the same sequence"; its sections are moved and trimmed like other sections, and "all subsequences will evaluate when played at the same time" ([Subsequences track](https://dev.epicgames.com/documentation/en-us/unreal-engine/cinematic-subscequences-track-in-unreal-engine)); shots are added to a Level Sequence by the Shots track ([Sequences, Shots and Takes](https://dev.epicgames.com/documentation/unreal-engine/sequences-shots-and-takes-in-unreal-engine)). Bound actors can be replaced at runtime from Blueprints ([Actor rebinding](https://dev.epicgames.com/documentation/unreal-engine/change-cinematic-track-bindings-in-unreal-engine)). Unknown: whether the bindings of the parent pass to its subsequences; the subsequences page says only that Hierarchical Bias arbitrates an actor referenced by both.
- **Godot.** An Animation Playback track lets "sequence the animations of other animation player nodes in a scene", "for example … to animate several characters in a cut-scene" ([Animation track types](https://docs.godotengine.org/en/stable/tutorials/animation/animation_track_types.html)); `TYPE_ANIMATION` tracks "play animations in other AnimationPlayer nodes" ([Animation](https://docs.godotengine.org/en/stable/classes/class_animation.html)).
- **Common principle**: a sequence holds others placed on its time, and the editor plays them together.
- **Assumed gap**: in CasaEngine the link is not in the cutscene but in the editor-only binding of the demo world, because in the game the host already plays both cutscenes on two directors; a sub-cutscene written in the camera cutscene would play the actors' cutscene twice. Option B remains possible for a game that wants nested cutscenes.
