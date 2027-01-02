# Cutscene sequential commands: async and coroutine

> **Status:** Partial
> **Verified against:** `6ddade01d` (runtime); durations in seconds, the version 2 format, the upgrade of version 1 files and driven camera tracks in seconds (ADR-0392, ADR-0393) against `5a4351c74`; render-time camera tracks against `310f333eb`; the eye relative to the focus and the orbit of `CameraShot` (ADR-0387) against `a5ca1ae53`; the `WaitSignal` action against `e7625543e`; the `FollowPath` action against `773dafcc7`, its `shape`, `ease` and `turn_seconds` (ADR-0638) against the change `cutscene-movement-editing`; the random branches and delays (ADR-0544) against `a533e0905`; `SetTextureFlipbook` against `d3107dd65 with the change add-held-flipbook-image`; the effect parameters (ADR-0657) against `b261046c0` + this change (tests, demo, editor)
> **Verification:** manual check missing
> **Summary:** Data-driven cutscenes: a typed action tree in a `.cutscene` asset (version 2, durations in seconds; a version 1 file is upgraded on load), validated, then played by `CutsceneDirector` on the world coroutine manager. Lists the 46 actions (the camera shot and the visual effect included), their JSON, roles that bind one asset to different entities, demo worlds that bind them for the editor preview, play parameters, the `Event` action, the `WaitSignal` action that the game releases, the dialogue boxes (`ShowDialogue`, `CloseDialogue`), the entity gestures (clip, turn, approach, step, return to the start pose, sound at an entity, show or hide an entity, fade it), the timed path `FollowPath` with events on its points, extra directors, directors on a game-driven clock, failures, events and limits.
> **Code:** `CasaEngine/Framework/Scene/World/DemoWorldFlag.cs`, `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs`, `CasaEngine/Framework/Cutscenes/` (`CutsceneDirector`, `CutsceneAsset`, `CutsceneActionData`, `CutsceneValidator`, `CutsceneRoles`, `CutscenePlayParameters`, `EventCutsceneActionData`, `WaitSignalCutsceneActionData`, `PlayClipCutsceneActionData`, `FaceEntityCutsceneActionData`, `MoveRelativeCutsceneActionData`, `MoveByCutsceneActionData`, `RestoreTransformCutsceneActionData`, `SetVisibleCutsceneActionData`, `FadeEntityCutsceneActionData`, `PlayEffectCutsceneActionData`, `FollowPathCutsceneActionData`, `FollowPathPoint`), `CasaEngine/Framework/Effects/VisualEffectRuntime.cs`, `CutsceneAssetJsonSerializer`, `WorldRuntimeSystems`, `World`

Not built, kept as design: a command-object model, gameplay commands (dialogue, camera, input lock, animation, quests), async/await runner, skip with `CompleteImmediately`, state restoration, a stable entity binding, a C# script builder. They are in [cutscene_commandes_sequentielles_async_coroutine-design-notes.md](cutscene_commandes_sequentielles_async_coroutine-design-notes.md). Decisions: [ADR-0020](../decisions/0020-cutscenes-v1-on-the-world-coroutine-manager.md) and the later cutscene ADRs quoted below, the entity gestures in [ADR-0303](../decisions/0303-cutscenes-drive-entity-gestures.md), the game-driven clock in [ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md), its parallel branches in [ADR-0306](../decisions/0306-parallel-branches-start-on-the-step-of-a-game-driven-clock.md), the start time of a clip in [ADR-0305](../decisions/0305-cutscene-clips-may-start-at-a-given-time.md), the presence of an entity in [ADR-0346](../decisions/0346-a-cutscene-may-show-hide-and-fade-an-entity.md), the visual effects the `PlayEffect` action plays in [ADR-0351](../decisions/0351-visual-effect-assets.md) (format and live effects in [visual-effects.md](visual-effects.md)), the timed path in [ADR-0401](../decisions/0401-a-cutscene-can-move-an-entity-along-a-timed-path.md). The editor is described in [../editor/cutscene-editor.md](../editor/cutscene-editor.md). This page is the detailed reference of the actions and of the director; the entry point for a game is [cutscenes.md](cutscenes.md), and the internals are in [../architecture/cutscenes.md](../architecture/cutscenes.md).

## Architecture

```text
CutsceneAsset (.cutscene)  ->  World.CutsceneDirector  ->  World.CoroutineManager  ->  one coroutine per action
```

- `CutsceneDirector` is a facade owned by the world (`WorldRuntimeSystems.CutsceneDirector`, also `World.CutsceneDirector`). It has no `Update` of its own: the world coroutine manager advances the play (see [coroutines_specifications.md](coroutines_specifications.md)).
- `WorldRuntimeSystems.Update` runs, in this order: `CoroutineManager.Update`, `CutsceneDirector.AdvancePlayClock`, `CharacterMotion.Update`. `WorldRuntimeSystems.Clear` (called by `World.Clear`) stops the director.
- Gameplay systems that do not exist in the engine (`InputManager`, `DialogueSystem`, `CameraManager`, `QuestSystem`, `Animator`) are not addressed by any action.
- A world can start a cutscene when its play begins: key `startup_cutscene_asset_id` of the `.world` (`World.StartupCutsceneAssetId`, read by `World.Load`; started by `World.BeginPlay` through `StartStartupCutscene` and `AssetContentManager.LoadCopy<CutsceneAsset>`). Absent means none. `BeginPlay` does nothing under an execution policy that does not run it (`GameplayExecutionPolicies.EditorPreview` and `EditorLivePreview`; `Runtime` and `EditorSimulation` run it), and the cutscene is not started when a callback of `BeginPlay` throws. An invalid startup cutscene is not played and the validation messages are logged; a cutscene that cannot be loaded makes `World.BeginPlay` throw an `InvalidOperationException` that names the world and the asset id. See [ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md) and [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene).
- A world can be a demo world: key `"demo_world": true` of the `.world`, written only when true (`World.IsDemoWorld`, `DemoWorldFlag`). The game refuses to load it; the editor opens, saves and plays it. Its entities may carry a `CutsceneBindingComponent` that binds the roles and play parameters of one cutscene for the editor preview. See "Demo worlds and bound previews" below and [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md).

## Asset and format

`CutsceneAsset` derives from `ObjectBase` and has `Version` (default `CutsceneAsset.CurrentVersion` = 2), `RootAction` and `Roles` (an ordered list of names). It is a catalogued asset: extension `.cutscene` (`Constants.FileNameExtensions.Cutscene`), loaded by `CutsceneAssetLoader` registered in `AssetLoaderRegistry`. `asset_type` `cutscene` can be inferred from the extension. `CutsceneAsset.Validate()` calls `CutsceneValidator`.

`CutsceneAssetJsonWriter` (`CasaEngine.EditorServices`) writes `id`, `name`, `type` (`CutsceneAsset`), `version`, `schema_version`, `roles` (only when the asset declares a role, see "Roles") and `root_action`; every action is an object with a `type` discriminator and snake_case fields. An unrecognised `type` loads as `UnknownCutsceneActionData`, which the validator refuses, so an engine without an action type rejects the cutscene instead of playing it wrongly.

```json
{
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "IntroWait",
    "type": "CutsceneAsset",
    "version": 2,
    "schema_version": 2,
    "root_action": {
        "type": "Sequence",
        "actions": [
            { "type": "At", "seconds": 0.5, "actions": [
                { "type": "Parallel", "actions": [
                    { "type": "Wait", "seconds": 1.0 },
                    { "type": "Wait", "seconds": 0.25 } ] } ] }
        ]
    }
}
```

### Version 2 and the upgrade of version 1 files (ADR-0392)

Every duration of a cutscene is in seconds; no action counts frames. The version is read from `version`, else from `schema_version`, else it is 1 (`CutsceneAssetUpgrader.ReadVersion`); `schema_version` is written equal to `version` and has no other role. A version above `CutsceneAsset.CurrentVersion`, or below 1, throws `InvalidOperationException` on load.

- **Upgrade on load.** `CutsceneAssetJsonSerializer.Load` turns a version 1 file into version 2 JSON before it reads it (`CutsceneAssetUpgrader.Upgrade`, a deep copy; the source is not changed), for the runtime and the editor alike. In `root_action` and in every `actions` list, at any depth, `WaitFrames` N becomes a `Wait` of N / R seconds, and `FadeScreenFrames` becomes the explicit `FadeScreen` with the same keys (`from`, `to`, `layer`, `blend_mode`, `wipe_edge`, `wipe_from`, `wipe_to`) and `duration_seconds` = N / R. The seconds are the `float` the loader reads. A key that the version 2 action reads but the version 1 action ignored is dropped, before or after `frames`: `seconds` on a `WaitFrames`; `duration_seconds`, `r`, `g`, `b`, `sort_order` and the `mask` keys on a `FadeScreenFrames`. The converted duration always wins, and the upgrade writes no `sort_order`; a key neither version reads is kept. A `FadeScreen` already in seconds in a version 1 file is not changed, its `sort_order` included.
- **The rate R.** `CutsceneAsset.Version1FramesPerSecond` (60), unless the version 1 file declares another rate with the root key `frames_per_second` (a finite number above 0). A `frames_per_second` that is not such a number is a validation error, and no frame action is converted. In a version 2 file `frames_per_second` is a validation error. A file written for a director at another rate than 60 steps per second changes duration by that ratio once upgraded, unless it declares `frames_per_second`.
- **Actions that are not converted.** A frame action that the version 1 validator refused (a missing or negative `frames`; for `FadeScreenFrames` also a missing or malformed `from`, `to`, `layer` or `blend_mode`, or an inconsistent wipe) is left as it is: it reads as an unknown type, and the validator adds, at its path, the cause and the conversion it would have had (`CutsceneUpgradeReport.NotConverted`). No error becomes a valid action.
- **What the asset keeps.** `CutsceneAsset.UpgradedFrom` (1) and `UpgradeReport` (rate, its source, the number of converted actions, those left as they were); neither is saved, and nothing is logged at run time. A save writes version 2. The editor opens such a file as modified, with a notice: see [Save](../editor/cutscene-editor.md#save).
- **A frame action in version 2.** `WaitFrames` and `FadeScreenFrames` read as unknown types; the error names the replacement in seconds and the version 1 upgrade.

#### Migrating a project that has version 1 files

1. **Declare the rate.** A version 1 `.cutscene` written for another rate than 60 (a director at 15 or 30 steps per second, for example) needs the root key `frames_per_second`; without it its frames are converted at 60, and its durations change by that ratio.
2. **Or write version 2.** `WaitFrames` N becomes `{ "type": "Wait", "seconds": N / R }`; `FadeScreenFrames` becomes the explicit `FadeScreen` with the same keys and `duration_seconds` = N / R. A version 2 file has no `frames_per_second`, which is a validation error there.
3. **Check the keys version 1 ignored.** `seconds` on a `WaitFrames`, `duration_seconds`, `r`, `g`, `b`, `sort_order` or a `mask` key on a `FadeScreenFrames` are dropped by the upgrade. If one of them was meant, write it on the version 2 action.
4. **Endless waits.** A huge `WaitFrames` used to wait without end becomes a huge `Wait`; a `WaitSignal` says what it waits for.
5. **Durations on a game-driven director.** Each duration is rounded up to a whole step (see "Durations: rounding and drift" in [Game-driven clock](#game-driven-clock-adr-0304-adr-0306)): choose multiples of 1 / rate, or place the actions with `At` in a `Parallel`.
6. **Time scale and game-driven directors.** `Wait` counts the scaled time of the world (a time scale of 0 holds it); on a game-driven director `FadeScreen` is posed at the steps (see Screen fades) and some actions are refused (see Refused actions).
7. **Camera tracks.** Run the editor command `camera_track.upgrade`, or write version 2: `time_seconds` = frame / rate, `duration_seconds` = (last frame + 1) / rate, tangents multiplied by the rate ([ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md)). A track played on a video clock follows the video's time, whatever the video's frame rate.
8. **Game code.** `ScreenEffectService.StartFadeFrames(n)` becomes `StartFade(…, n / rate, …)`; `CameraTrackAsset.TrySample` becomes `TrySampleAt`, `LastFrame` becomes `DurationSeconds`, `CameraTrackKey.Frame` becomes `TimeSeconds`, `FrameRateNumerator` and `FrameRateDenominator` become `DisplayFrameRate`; the frame action classes are gone.
9. **Rewriting the files.** There is no bulk tool for `.cutscene` files: each loads upgraded, and the editor writes version 2 when the author saves it.

## Actions

Names are in `CutsceneActionTypes`; each has a `<Name>CutsceneActionData` class. "Waits" says whether the next action of a `Sequence` runs only after the action has finished its duration.

| Action | JSON fields | Waits | Behaviour |
|---|---|---|---|
| `Wait` | `seconds`, `random_extra_seconds` (0, see "RandomChoice and random_extra_seconds") | yes | `WaitForSeconds` (scaled game time); nothing if `seconds` is 0 or less and nothing is added at random; the validator refuses a negative value. To delay the next action, write `At` ([Writing delays](cutscenes.md#writing-delays)) |
| `WaitSignal` | `name` (required), `timeout_seconds` (optional, above 0) | yes | waits until the game calls `CutsceneDirector.Signal(name)`, or until the delay ends; see "WaitSignal" |
| `ShowDialogue` | `box` (required), `text`, or `dialogue` and `line`; `x`, `y`, `width`, `height` (together, whole pixels of the design resolution); `accepts_input` (true), `blocks_player` (true), `characters_per_second` (0 or more) | with `accepts_input` | shows a line in the box of that name; see "ShowDialogue and CloseDialogue" |
| `CloseDialogue` | `box` (required) | no | closes the box the play opened under that name; same section |
| `MoveTo` | `entity`, `destination` {x,y,z}, `stopping_distance` (default 0.1), `timeout_seconds` (default 0) | yes | see "MoveTo" |
| `NavigateTo` | same four fields | yes | see "NavigateTo" |
| `Sequence` | `actions` | yes | children one after the other; an empty list is a validation warning |
| `Parallel` | `actions` | until all end | each child starts as its own coroutine (owner = the director, name `Cutscene.Parallel[i]`), the parent waits for every handle in order; an empty list ends at once, with a warning |
| `At` | `seconds`, `random_extra_seconds` (0), `actions` | yes | see "At" below |
| `RandomChoice` | `actions`, with an optional `weight` (1) on each child | yes, the picked child | plays one child, picked by weight; see "RandomChoice and random_extra_seconds" |
| `Repeat` | `count`, `actions` | yes | see "Repeat" below |
| `PlaySound` | `sound_asset_id`, `volume` (0..1, default 1), `bus_name` (default empty, keeps the asset bus), `entity` (optional), `bone` (optional), `follow` (false), `lifetime` (`World`), `name` (optional) | no | plays the `.sound` asset on the audio service, volume = asset volume times `volume`; the asset handle is acquired for the action only (ADR-0037). With `entity`, the sound starts at the position of that entity, or of its `bone`, and moves with it with `follow`: see "Entity gestures". With `name`, it is a held sound: see "Held sounds" |
| `StopSound` | `name` (required), `fade_out_seconds` (0) | no | stops the held sounds of that name; see "Held sounds" |
| `PlayMusic` | `sound_asset_id`, `fade_in_seconds`, `crossfade` (default true) | no | streams the track; with `crossfade` the previous tracks fade out over `fade_in_seconds` |
| `StopMusic` | `fade_out_seconds` | no | `Music.StopAll(fade)` |
| `FadeMusic` | `target_volume` (0..1), `duration_seconds` | yes | ramps the Music bus volume; a duration of 0 applies the target at once |
| `FadeScreen` | `r`, `g`, `b`, `duration_seconds`, `blend_mode`; explicit form: `from`, `to`, `layer`, `sort_order`, `wipe_edge`, `wipe_from`, `wipe_to`, `mask`, `mask_from`, `mask_to`, `mask_softness`, `mask_invert` | yes | colour-only form: ramps the screen effect overlay from its current colour, starting one update later; explicit form ([ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md)): ramps from `from` to `to` (alpha included) on `layer` (`BelowUI` by default) at `sort_order` among the screen-space layers of the view ([ADR-0391](../decisions/0391-a-views-screen-space-layers-are-drawn-in-an-explicit-order.md), null when absent: the order derived from `layer`), optionally as a wipe or through a mask texture ([ADR-0343](../decisions/0343-screen-fades-can-reveal-through-a-mask-texture.md)), from the update it is reached, and ends with the service's ramp; `blend_mode` defaults to `Additive` when absent or unparsable. The colour-only form sets neither `layer` nor `sort_order`: it keeps those a previous explicit fade left ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). Details in [screen-effects.md](screen-effects.md) §5.0 and §5.0.1 |
| `OpenScreen` | `target` (screen id or name) | no | opens a data-driven screen on the active UI view |
| `PlayVideo` | `target` (screen id or name) | yes | opens a screen with `Video` elements, waits until none plays, removes it; fails if the screen has no `Video` element |
| `Event` | `name` (required), `payload` (optional text) | no | raises `CutsceneDirector.EventRaised` at once and goes on in the same update; see "Event" |
| `PlayClip` | `entity`, `clip` (both required), `loop` (false), `wait` (`end` or `none`, default `end`), `hold` (false), `speed` (1, above 0), `fade_seconds` (0), `start_seconds` (0), `start_seconds_add` (optional parameter name) | with `wait: "end"` | plays a named clip of a skinned mesh; see "Entity gestures" |
| `FaceEntity` | `entity`, `toward` (both required), `seconds` (0), `yaw_offset_degrees` (0) | yes, `seconds` | turns an entity about the vertical axis so that its front points at another entity |
| `MoveRelative` | `entity`, `toward` (both required), `stop_distance` (0), `stop_distance_add` (optional parameter name), `seconds` (0), `keep_height` (true) | yes, `seconds` | moves an entity in a straight line toward another, up to a stop distance |
| `MoveBy` | `entity` (required), `offset` {x,y,z} (zero), `seconds` (0), `turn_degrees` (0) | yes, `seconds` | moves an entity by an offset in its own frame, turning it about the vertical axis meanwhile |
| `AnimateTransform` | `entity`, `tracks` (both required), `axes` (`entity`), `at_end` (`keep`) | yes, until the last key | animates the position, the rotation and the scale of an entity from keyed tracks; see "AnimateTransform" |
| `RestoreTransform` | `entity` (a `$role`), `position` (true), `rotation` (true), `seconds` (0) | yes, `seconds` | returns an entity to the pose it had when the play started |
| `SetVisible` | `entity` or `group`, `visible` (required) | no | shows or hides an entity or a render group at once; see "Presence of an entity" |
| `FadeEntity` | `entity`, `opacity` (both required), `seconds` (0), `blend` (`Alpha`), `layering` (`NearestLayer`) | yes, `seconds` | fades the skinned mesh of an entity to an opacity; see "Presence of an entity" |
| `SetTextureFlipbook` | `entity`, `texture`, then `image` or `play: true` (one of the two) | no | holds a named image of a texture flipbook, or lets its sequence play again; see "SetTextureFlipbook" |
| `FollowPath` | `entity` (required), `points` (`time`, `position` {x,y,z}, optional `event` {`name`, `payload`}), `seconds` (optional, default the last time), `orient` (`None` or `Path`, optional), `yaw_offset_degrees` (optional), `shape`, `ease`, `turn_seconds` (optional) | yes, `seconds` | moves an entity through points reached at given times, raising the events of the points; see "FollowPath" |
| `TintGroup` | `group` (required), `color`, `amount`, `seconds` (0), `interpolation` (`linear`) | yes, `seconds` | tints a render group of the world; see "TintGroup" |
| `ChangeWorld` | `target` (world file name) | no | asks the game to load another world at the next update |
| `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `ScrollLayer`, `Repeat`, `ExitOnInput` | see "Sprite, repeat and exit-on-input actions" | | |
| `PlayVideoSprite`, `StartVideoSprite` | `entity` | see their sections | |
| `PlayCameraTrack`, `StartCameraTrack` | `entity` (required), `track` (optional), `follow` and `bone` (`PlayCameraTrack` only, optional) | `PlayCameraTrack`, until the track ends | play a camera track; see "PlayCameraTrack and StartCameraTrack" |
| `CameraShot` | `entity` (required), `eye`, `focus` (points, at least one), `wait` (true) | with `wait: true`, until the longest transition ends | aims a virtual camera: an eye and a focus point, each with its own transition; see "CameraShot" |
| `CameraShake` | `entity`, `seconds`, `frequency` (all three required), `position_amplitude`, `rotation_amplitude_degrees`, `waveform` (`noise`), `seed` (0), `fade_in_seconds` (0), `half_life_seconds`, `fade_out_seconds` (0), `wait` (true) | with `wait: true`, until the end of the shake | shakes the view of a camera without moving it; see "CameraShake" |
| `PlayEffect` | `effect` (required, a `.vfx` asset), `entity`, `bone`, `offset`, `follow` (true), `wait` (true) | with `wait: true`, until the effect ends | plays a visual effect at an anchor; see "PlayEffect" |

`OpenScreen`, `PlayVideo`, `ChangeWorld` and `ExitOnInput` address the running game: without a running game (`World.Game` null) the play fails, and the effect host (below) can refuse them. Their details are in [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene). Under external view management (the editor) `OpenScreen` and `PlayVideo` open nothing and end at once. The `from` and `to` colours of the explicit `FadeScreen` use the array form described under "Fields".

### MoveTo

Finds the first entity of `World.Entities` whose `Name` equals `entity` exactly, requires a `CharacterControllerComponent`, and requests the move through `World.RuntimeSystems.CharacterMotion.MoveTo` with `CharacterControlMode.Cutscene`, `StoppingDistance`, `TimeoutSeconds` and the director as owner. The action waits, one frame at a time, while the motion handle is active. It fails the play when the entity is not found, has no `CharacterControllerComponent`, or when the handle has timed out (message `MoveTo action timed out for entity '<name>'.`). `Stop` cancels the motions owned by the director (`CharacterMotion.CancelOwner`). A `MoveTo` goes straight to the destination in world coordinates; it does not use pathfinding.

### NavigateTo

Same fields as `MoveTo`, but the entity is driven through the navigation stack. Preconditions, each a failure of the play when missing: the entity exists and has a `NavigationAgentComponent` whose `NavigationMap` is set (injected by the scene or the demo), a `CharacterControllerNavigationDriverComponent` and a `CharacterControllerComponent`. The action sets `StoppingDistance`, calls `NavigationAgentComponent.MoveTo(destination)` then `RequestPath()`; no path found is a failure. It then waits on an instruction that completes when the agent has reached its destination, or the agent no longer has a destination, path or pending request (state `Cancelled`), or `timeout_seconds` (when above 0) has elapsed (state `TimedOut`, the agent is cancelled). Anything but reaching the destination fails the play, with the stop reason (`Cancelled`, `Timeout`) in the debug snapshot. The active agents are cancelled when the play is stopped.

### Validation

`CutsceneValidator.Validate` returns messages with a path (`root_action.actions[2]`) and a severity (`Error`, `Warning`). It refuses: a missing `root_action`; unknown action types; a negative `Wait.seconds`, `stopping_distance` or `timeout_seconds` (`MoveTo`, `NavigateTo`), `PlayMusic.fade_in_seconds`, `StopMusic.fade_out_seconds`, `FadeMusic.duration_seconds`, `FadeScreen.duration_seconds`, `At.seconds`; `MoveTo` or `NavigateTo` without `entity`; `PlaySound` or `PlayMusic` with an empty `sound_asset_id`; `PlaySound.volume` or `FadeMusic.target_volume` outside 0..1; `PlaySound.bone` or `PlaySound.follow` without `entity`; a blank `PlaySound.name`, or a `name` with the `Game` lifetime; a `StopSound` without `name`, with a `name` that no `PlaySound` of the file gives, or with a `fade_out_seconds` that is negative or not finite; a missing `target` for `OpenScreen`, `PlayVideo`, `ChangeWorld`; and the field rules of the sprite, repeat and exit actions below. With roles (below), it also refuses an `Event` without `name`, an empty, duplicated or non-identifier role name, and an `entity` of the form `$name` whose role the asset does not declare. The rules of the entity gestures are in "Entity gestures". The rules of `RandomChoice`, `weight` and `random_extra_seconds` are in "RandomChoice and random_extra_seconds". Empty `Sequence`, `Parallel`, `Repeat`, `At` and `RandomChoice` are warnings, and so is a named `PlaySound` in a `Repeat` of more than one lap that holds no `StopSound` of that name. `WaitFrames` and `FadeScreenFrames`, removed by [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md), are unknown types in version 2: the error names the replacement in seconds, `frames / rate`, and the version 1 upgrade. A `frames_per_second` key in version 2, or one that is not a finite number above 0 in version 1, is an error, and so is a frame action that the version 1 upgrade could not convert (see "Version 2 and the upgrade of version 1 files").

## CutsceneDirector

Public API: `Play(CutsceneAsset)`, `Play(CutsceneAsset, IReadOnlyDictionary<string, Entity>)` (roles, below), `Play(CutsceneAsset, IReadOnlyDictionary<string, Entity>, IReadOnlyDictionary<string, float>)` (roles and play parameters, see "Entity gestures"), `Stop()`, `IsPlaying`, `Signal(name)` and `IsWaitingForSignal(name)` (see "WaitSignal"), `GetDebugSnapshot()`, events `Ended`, `ActionStarted`, `ActionEnded`, `EventRaised`, properties `PlayElapsedSeconds`, `PlayElapsedFrames`, `EffectHost`, `RandomSeed`, `PlayRandomSeed`.

- **States** (`CutsceneRuntimeState`): `Idle`, `Playing`, `Completed`, `Stopped`, `Invalid`, `Failed`.
- **Play.** A null asset throws `ArgumentNullException`. It stops the play in progress, validates the asset (an invalid asset goes to `Invalid`, starts nothing and raises no `Ended`), then starts one coroutine owned by the director and named `Cutscene:<asset name>` on `World.CoroutineManager`.
- **Stop.** Stops every coroutine owned by the director, cancels the character motions it requested and the active navigation agents, goes to `Stopped` (a play that had already failed keeps `Failed`) and raises `Ended`.
- **`Ended`** (`CutsceneEndedEventArgs`: `State`, `Asset`): raised at most once per started play, with `Completed`, `Stopped` or `Failed`, including when `World.Clear` or a replacing `Play` stops it. A handler exception is logged with its context and does not interrupt the director (rethrown only when `CoroutineManager.ThrowCoroutineExceptionsInDebug` is set). A handler may call `Play`: the play it starts stands. A `Play` made by a handler during `World.Clear` does not run: the clear stops every coroutine, no `Ended` is raised for it and the director stays `Playing` with `IsPlaying` false until a later `Stop` raises `Stopped`. A failed play raises `Failed` once it has unwound, after every branch it still runs is stopped. A `Parallel` waits for its branches in order: when one fails, an action still running in an earlier branch is waited for if it has a time of its own (`Wait`, `MoveTo`, a clip, an effect, a film, a camera shot), and ends where it is at the next update if it follows the play (a gesture, `FollowPath`, `AnimateTransform`, `TintGroup`, a camera track on a game-driven clock) or waits for a signal.
- **`ActionStarted` / `ActionEnded`** (`CutsceneActionNotification`: `Action`, `ElapsedSeconds`, `ElapsedFrames`): raised when the code of an action starts and ends, containers included, only while the play is neither failed, superseded nor stopped. `ActionEnded` is not raised for a failing action nor for the running actions of a stopped, failed or replaced play; for `MoveSprite` and `TintSprite` it follows `ActionStarted` at once (the effect outlasts the action). Without a subscriber nothing is done; handler exceptions are handled like those of `Ended`.
- **Play clock.** `PlayElapsedSeconds` (scaled frame delta) and `PlayElapsedFrames` are zero at each `Play` and advance after the coroutine update of every update that leaves the same play running, so the first step of a play sees 0.
- **`ICutsceneEffectHost`** (`EffectHost`): lets the caller supply `Audio` (`AudioService`) and `ScreenEffects` (`ScreenEffectService`) for the play, and `AllowGameRequest(action)`, asked before `ChangeWorld`, `OpenScreen`, `PlayVideo` and `ExitOnInput`; returning false skips the action and the play carries on. `GetDialogueReadSeconds(action)` (null by default) answers a `ShowDialogue` in place of the player. With no host the services of the world's game are used. A host with a null service plays no sound and makes fades end at once (it never falls back on the game's service). The editor preview uses it (`CutscenePreviewEffectHost`).
- **Debug snapshot** (`CutsceneDebugSnapshot`): `State`, `AssetId`, `AssetName`, `AssetFileName`, `ActiveHandle`, `ValidationMessages`, `ActiveCoroutines` (the coroutines owned by the director, from `CoroutineManager.GetActiveCoroutines`), and, for the navigation action, `ActiveActionType`, `ActiveActionEntityName`, `ActiveActionDestination`, `ActiveActionState`, `ActiveActionStopReason`, and for a `WaitSignal` the same type, state (`Waiting`, `Signalled`, `TimedOut`) and reason (`Signal`, `Timeout`) with `ActiveActionSignalName`. The editor shows it read-only (`CutsceneReadOnlyDocumentBuilder`, `CutsceneDetailsPanel`).

Entity binding: an `entity` field that does not start with `$` is an entity name: the action finds it by exact `Entity.Name` with a linear search in `World.Entities` and takes the first match, so two entities with one name are not told apart. A field of the form `$name` targets a role, which a play binds to one entity (next section). There is no binding to a camera or input system.

## Roles (ADR-0302)

A role lets one asset be played by different entities. The asset declares role names, its actions target a role, and each play binds every role to an entity.

- **Declaration.** `CutsceneAsset.Roles`, saved as `"roles": ["attacker", "target"]` and left out when empty. A role name is not empty, is unique in the asset and is made of ASCII letters, digits, `-` and `_`.
- **Reference.** An action targets a role with `$name` in its `entity` field, for example `{ "type": "MoveTo", "entity": "$attacker", ... }`. The ten actions that had an `entity` field accept it: `MoveTo`, `NavigateTo`, `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack` and `StartCameraTrack`; so do the entity gestures (`entity`, and `toward` of `FaceEntity` and `MoveRelative`) and `PlaySound` when it has an `entity`; `PlayCameraTrack` also takes a role in its `follow` field (ADR-0347). A name without `$` stays an entity name, so an entity whose name begins with `$` can no longer be targeted by name.
- **Binding.** `CutsceneDirector.Play(asset, roles)` takes a dictionary from role name to `Entity`. The director copies it: changing the dictionary afterwards changes nothing, and the bindings are cleared when the play ends, before the `Ended` handlers run. A binding for a role the asset does not declare is ignored. `Play(asset, null)` throws `ArgumentNullException`; `Play(asset)` is the call without bindings.
- **Unbound role.** A declared role without a binding starts nothing: the state is `Invalid`, no `Ended` is raised, and the validation messages of the debug snapshot name the role (`roles[0]: Role 'attacker' of cutscene '<name>' is not bound to an entity.`). A role that no action uses must still be bound.
- **Resolution.** `$name` is resolved when the action starts, to the bound `Entity`, and that entity must still be in the world, which is checked by reference (never by name). An entity that left the world fails the play like an entity that is not found (`... target entity '$attacker' was not found.`). The `finally` blocks of `PlayVideoSprite` and `PlayCameraTrack` also check by reference, so two entities with the same name do not mix up.
- **Validation.** `$name` where `name` is not a declared role is an error of the action (`MoveTo.entity '$x' is not a declared role of the cutscene.`); so are an empty, duplicated or non-identifier role name, and a `roles` value that is not a list of strings.
- **The next cutscene of `ExitOnInput` has no bindings (O5).** The watch plays `next_cutscene` with `Play(asset)`. A next cutscene that declares a role is therefore `Invalid`: chain cutscenes that declare roles from game code with `Play(asset, roles)`, not with `ExitOnInput`.
- **Two plays on one entity.** Nothing arbitrates: two plays may drive the same entity, and the game decides which plays run.

## Demo worlds and bound previews (ADR-0313)

A cutscene that declares roles cannot be previewed without entities for them. A demo world gives them: a world that exists for the editor, whose entities stand in for the actors, and that names, for a cutscene, the entity of each role and the value of each play parameter.

- **The flag.** `"demo_world": true` at the top of the `.world` makes it a demo world (`World.IsDemoWorld`). The key is written only when true; any other value than a boolean fails the load with a message that names the world and the key. The editor has no field for it: like `startup_cutscene_asset_id`, it is typed in the file.
- **Only the game refuses.** The refusal is a member of the execution policy, `GameplayExecutionPolicy.RefusesDemoWorlds`, true only in `GameplayExecutionPolicies.Runtime` (see [world-execution-policy.md](world-execution-policy.md)). Under it, `GameManager` refuses a demo world given ready-made (`SetWorldToLoad(World)`) and one asked by file name: for the latter it reads the key from the file (`DemoWorldFlag.ReadFromFile`, a streaming read of the top level) before the current world is cleared. With a current world, the refusal logs an error that names the world and the current world stays; with no current world (the first world of a game), it throws an `InvalidOperationException` that names the world. The editor policies (`EditorPreview`, `EditorSimulation`, `EditorLivePreview`) load a demo world like any other, so the editor opens it, saves it and runs it with Play.
- **The binding.** `CutsceneBindingComponent` (shown as "Cutscene Binding") holds `cutscene_asset_id`, `roles` (role name to entity name) and `parameters` (parameter name to a finite number), both saved in ordinal order:

```json
{ "type": "CutsceneBindingComponent", "name": "Cutscene Binding", "id": "37e99eaf-76be-4ca4-b17f-6f1a04761a73",
  "cutscene_asset_id": "7ba387d1-2e79-4f2a-849d-ab04f4df9a81",
  "roles": { "self": "Hero", "target": "Enemy" },
  "parameters": { "reach": 0.5 } }
```

  A role or parameter name that is not valid (the rule of `CutsceneRoles.IsValidName`), an empty entity name and a value that is not a finite number are left out at load, with a warning. One component binds one cutscene; a world may hold several, for several cutscenes. The game never reads the component: the `.cutscene` stays generic, and the game binds its roles with `Play(asset, roles, parameters)` as before.
- **Companions (ADR-0383).** A binding may also list, under `companions`, other cutscenes that its preview plays along with the bound one, each with its own binding in the same world and a start on the clock of the bound cutscene, in seconds:

```json
  "companions": [ { "cutscene_asset_id": "7ba387d1-2e79-4f2a-849d-ab04f4df9a81" },
                  { "cutscene_asset_id": "58ea7a95-48d2-5cb4-8f32-961f1a65db5a", "start_seconds": -1.0 } ]
```

  The key is written only when the list is not empty, and `start_seconds` only when it is not 0; the order of the list is kept. An entry that is not an object, has an empty or unreadable id, names the bound cutscene itself or a cutscene already listed, or has a start that is not a finite number is left out at load, with a warning that names the component and the index. The API (`Companions`, `AddCompanion`, `SetCompanionCutscene`, `SetCompanionStart`, `RemoveCompanionAt`, `MoveCompanion`) throws on the same cases. Like the rest of the component, the game never reads it.
- **What the editor does with it.** The cutscene preview plays the cutscene with the first binding of that cutscene in the preview world (entities first, then their children, in the order of the world), each entity name resolved to the first entity of that name, and plays the companions of that binding; see [../editor/cutscene-editor.md](../editor/cutscene-editor.md#preview).


## Event (ADR-0302)

`Event` tells the game that something happens at this point of the cutscene, for example an impact. It has a required `name` and an optional `payload` (any text, empty included), and takes no time: the next action of the `Sequence` runs in the same update.

- **`CutsceneDirector.EventRaised`** is a `CutsceneEventHandler`: `void (in CutsceneEventNotification notification)`. The notification holds `Name`, `Payload` (null when the asset gives none), `Action` (the `EventCutsceneActionData`), `ElapsedSeconds` and `ElapsedFrames` (the play clock at that moment). The engine gives no meaning to the name: the game decides.
- A failed, stopped or replaced play raises nothing. A handler exception is logged with its context and does not interrupt the play, like the one of `ActionStarted` (rethrown only when `CoroutineManager.ThrowCoroutineExceptionsInDebug` is set).
- **A handler may act on the director.** If it calls `Stop`, nothing more of that play runs in the same update (a stopped play counts as aborted for the code of its actions that is still on the stack); if it calls `Play`, the new play stands and the old one ends `Stopped` without running anything more. This is the same rule as for `Ended`.
- The editor preview ignores the event (nobody subscribes); the timeline shows an `Event` as a marker on the Flow row.

## WaitSignal (ADR-0344)

`WaitSignal` holds a sequence until the game says it may go on: a choice made, a dialogue line read, a door opened. It is the answer to `Event`: the cutscene tells the game with an `Event`, then waits with `WaitSignal`, and the game releases it with `CutsceneDirector.Signal`. The decision is [ADR-0344](../decisions/0344-a-cutscene-can-wait-for-a-signal-from-the-game.md).

```json
{ "type": "Event", "name": "ask" },
{ "type": "WaitSignal", "name": "answered", "timeout_seconds": 10 }
```

```csharp
director.EventRaised += (in CutsceneEventNotification notification) =>
{
    if (notification.Name == "ask") { ShowTheQuestion(); }
};
// later, when the player has answered:
director.Signal("answered");
```

- **Fields.** `name` is required (`WaitSignal.name is required.`); `timeout_seconds` is optional and, when given, above 0 (`WaitSignal.timeout_seconds must be greater than zero, but is X.`). Without it the action waits until the play ends or fails.
- **`Signal(name)`.** Throws `ArgumentException` for a null, empty or blank name. It does nothing when no play is in progress (idle, ended, stopped, failed). Names compare ordinally. It may be called from a handler of `EventRaised`, and from any code of the game between updates.
- **Kept until consumed.** A signal is a count per name. The first `WaitSignal` of that name that waits, or that is reached later in the same play, consumes one signal: a signal sent before the action is reached lets it go on in the update it is reached, without waiting. Signals nobody consumed are forgotten when the play ends, is stopped or is replaced by another `Play`. Send a signal only when the game knows the play waits for it, or accept that an early one will release the next wait of that name.
- **When the sequence goes on.** A waiting action checks its signal at each coroutine update: a signal sent between two updates releases it at the next update of its director, and the next action runs in that update.
- **Delay.** At the end of `timeout_seconds` the action ends without a signal and the play goes on; it does not fail. The delay follows the clock of the director: scaled game time under the world's director, steps by the P2 rule on a game-driven clock (below).
- **`IsWaitingForSignal(name)`.** True while a `WaitSignal` of the play in progress waits for that name. A game can poll it instead of listening to an `Event`.
- **Game-driven clock.** `WaitSignal` is allowed: it follows the steps the game advances, and a signal sent between two `Step()` calls releases it on the next step.
- **Limits.** The director has no pause (P7): a waiting `WaitSignal` holds its own sequence only. A `Parallel` branch that does not wait, a sprite movement or tint, a camera track or a music fade started before goes on. A signal carries no value: give the answer through game state, or use several names.

The `CutsceneRolesDemo` demo raises `ask` when each cube arrives, shows `Press Enter to continue` and signals `answered` to the plays that asked when the `Cutscene.Answer` action is pressed.

## ShowDialogue and CloseDialogue (ADR-0569)

A cutscene shows its lines in the [named boxes of the world](dialogue-and-fonts.md) (`World.DialogueBoxes`, [ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)). Several boxes can stand at once, each at its place.

```json
{ "type": "ShowDialogue", "box": "left", "text": "[value=clock format=time/] left.",
  "x": 8, "y": 8, "width": 140, "height": 48, "accepts_input": false, "blocks_player": false },
{ "type": "ShowDialogue", "box": "right", "dialogue": "bridge", "line": "line:hurry" },
{ "type": "CloseDialogue", "box": "left" }
```

- **The line.** `text`, or the line `line` of the `.dialogue` asset `dialogue` (its name or its id), never both. The markup is the one of the dialogues: speaker, `speed`, `pause`, live values. A line of an asset that takes substitutions (`{0}`) shows them as they are written.
- **The place.** The four place fields go together. Without them the box has the place of `World.DialogueBoxes.DefaultOptions`, the bottom of the screen at first. Without `characters_per_second` the speed comes from there too, 0 at first: the line shows at once. A box that is already open keeps nothing of its previous line.
- **The wait.** With `accepts_input` the first press shows the whole line and the next one ends the action. Without it the action ends at once. When two boxes wait in a `Parallel`, a press is for one of them, the last one opened first.
- **After the action** the box stays open and takes no key, until `CloseDialogue`, another line for the same box, or the end of the play. While it is open, `blocks_player` keeps the player from moving.
- **The box belongs to the play.** The end, a stop, a failure or a cutscene started by `ExitOnInput` closes the boxes of the play and no other. A play never takes the box of a script or of another play: both actions then fail the play (`ShowDialogue: the box 'left' is open and was not opened by this play.`). `CloseDialogue` without an open box logs a warning and goes on.
- **A line that goes away ends its action**: the game closes the box or shows another line in it, another branch takes the box, or the view goes away because the world sleeps. The cutscene goes on.
- **`UIInputMapping`.** A line that waits for the player fails the play in a project without it, since no key would ever continue it. A line that does not wait is shown.
- **Clocks.** Both actions work on the clock of the world and on a game-driven clock. The typing follows the time of the interface.
- **Failures.** A dialogue asset that is missing or cannot be read, a line it does not have, and an invalid markup in it fail the play. The editor reports them before.

## Extra directors (ADR-0302)

A director plays one cutscene at a time, and `Play` replaces the play in progress. To play two cutscenes in one world at once, ask the world for another director:

```csharp
var director = world.RuntimeSystems.CreateCutsceneDirector();
director.Ended += OnEnded;
director.EventRaised += OnEvent;
director.Play(asset, new Dictionary<string, Entity> { ["attacker"] = hero });
// ...
world.RuntimeSystems.ReleaseCutsceneDirector(director);
```

- Each extra director has the guarantees of one play of `World.CutsceneDirector`: its own state, play clock, coroutines and motion requests. `WorldRuntimeSystems.Update` advances the clock of each one after the coroutine update, and `WorldRuntimeSystems.Clear` stops each one (each play ends `Stopped`); the directors stay registered after a `Clear`.
- `ReleaseCutsceneDirector` stops the director and unregisters it; the director cannot play afterwards (`Play` throws `InvalidOperationException`). Releasing the world's own director, an unknown director or one that is already released throws `ArgumentException`.
- **Calls during a pass.** A handler of `Ended` or `EventRaised` runs inside `Update` or `Clear` and may create or release a director. `Update` and `Clear` walk the list by index up to the count read when they start, so a director created during a pass is neither advanced nor stopped by it, and a director released during a pass is stopped at once and removed when the outermost pass ends.
- **Limit: the debug snapshot.** `GetDebugSnapshot().ActiveCoroutines` selects the coroutines whose owner is named `CutsceneDirector`, and every director has that name: with extra directors the list holds the coroutines of all of them.
- **Limit: one world.** The extra directors belong to the world that created them; nothing moves a play from one world to another.


## Game-driven clock (ADR-0304, ADR-0306)

A game that simulates its time in fixed steps can play cutscenes on exact steps, like Unity's `PlayableDirector` in `DirectorUpdateMode.Manual`. Ask the world for a director with a number of steps per second, and advance it yourself:

```csharp
var director = world.RuntimeSystems.CreateCutsceneDirector(15); // 15 steps per second
director.Play(asset, roles, parameters);
// once per step of the game's simulation:
director.Step();
// ...
world.RuntimeSystems.ReleaseCutsceneDirector(director);
```

- **Only `Step()` advances it.** The world never does: `World.Update` skips it, whatever its deltas. Its coroutines run on a coroutine manager of its own, updated by `Step()` with a delta of 1 / rate. `IsManualClock` and `StepsPerSecond` tell which kind a director is. `Step()` on another director, or from a handler during a step of the same director, throws `InvalidOperationException`; a rate that is not positive throws `ArgumentOutOfRangeException`. `Clear` and `ReleaseCutsceneDirector` treat it as any extra director. `Step()` allocates nothing.
- **Play clock.** `PlayElapsedFrames` counts the steps; `PlayElapsedSeconds` is steps / rate, computed, never accumulated.
- **End step of a duration (P2).** A `Wait`, an `At` and the four gestures (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) of `s` seconds, `s` > 0, end after `max(1, ceil(s × rate − ε))` steps, ε = 0.001 + s × rate × 2⁻²² (`CutsceneDirector.StepsFor`, amended by [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)), counted from the step on which they start. A duration of N steps stored as the `float` N / rate lasts exactly N steps up to 3 × 10⁶ steps at every rate; above, it can last one step fewer, and above 2²³ steps a `float` no longer tells two steps apart. An upgraded version 1 `WaitFrames` N lasts N steps at 60 steps per second, in that bound. Under the world's director `WaitForSeconds` keeps its remainder in `double` and ends within 10⁻⁶ s. A gesture ends on the same step as a `Wait` of the same duration: the one-update lag of the world's director does not exist here.
- **Clips (P3, P5).** `PlayClip` pauses the clip, so that the world never advances it, and poses it at each step: step k after the start shows `(k + 0.5) / rate × speed`, so with keys at `j / rate`, step k shows key k. The end step (P2 applied to duration / speed) shows the duration; before it, the pose stays just under the duration. `wait: "end"` ends on that step. With `wait: "none"` the director keeps posing the clip at each step while the play runs. Another caller that takes the component ends the posing, as under the world's director.
- **Clip start (ADR-0305).** A clip with a start time shows `start + (k + 0.5) / rate × speed` on step k, and a clip that is not looped ends on step `max(1, ceil((duration − start) / speed × rate − 0.001))`; a start at or past the duration ends it on the step it starts, on its last pose. The dispatch of the first pose starts from the start: the keyframes before it are not raised.
- **Clip events (P6).** At each pose, the event keyframes crossed since the previous pose are dispatched, and `AnimationLooped` and `AnimationFinished` are raised on the step that crosses them, as normal playback does (`SkinnedMeshComponent.DriveAnimation`, internal). `SeekAnimation` does none of that.
- **Parallel branches (ADR-0306).** A `Parallel` is transparent in steps: its branches start on the step the `Parallel` starts, and it ends on the step its last branch ends. An `Event` at the head of a branch is raised on the first step of the `Parallel`, an `At` of N / rate seconds in a branch on step N, as in a `Sequence`; nested `Parallel`s follow the same rule. The director's own coroutine manager runs, in one step, the coroutines started during it and resumes those whose awaited branch ended. A `Play` called by a handler during a step starts on the next step. An endless `Repeat` whose lap takes no step (for example a lap of `Parallel[Event]`) fails like a lap of `Sequence[Event]`, so `Step()` always returns. The world's director keeps the one-update delay of its branches.
- **Camera tracks (ADR-0352).** `PlayCameraTrack` runs on a director of steps: the track is driven by the director, which poses the camera at each of its steps, in a phase of `Step()` after the update of the coroutines and before the advance of the play clock. The rules:
  - **P1, after the other actions of the step.** The director poses every track it drives after all the `PlayClip` and `MoveBy` of that step, whatever the order of the branches of a `Parallel`. A camera that follows a bone (`follow` and `bone`, ADR-0347) reads the bone posed in the same step, with no lag of one update of the world. A model posed by another director of steps must be advanced first: call the `Step()` of that director before the one that poses the camera (D6).
  - **P2, the key of step k.** Step k, k being the steps since the step of the `Play` (0 at that step), shows the last key whose time t in seconds satisfies `t × rate ≤ k + 10⁻⁶` (`CameraTrackAsset.StepTolerance`), so a key at time t appears at step `max(0, ceil(t × rate − 10⁻⁶))` ([ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md)); computed from the count and never accumulated. A track keyed at the rate of the director shows its key k at step k; `step` shows the whole key, `linear` and `hermite` the exact value at the time k / rate.
  - **P3, the end.** A driven track ends on the step that shows its last key for the last time: at the phase of step k, if `k + 1 ≥ max(1, ceil(D × rate − 10⁻⁶))`, D being the `duration_seconds` of the track (`CameraTrackAsset.DurationSeconds`), it poses its last key and ends. A version 1 track upgraded on load ends on the same step as before, within the bound of ADR-0393. A following `PlayCameraTrack` of a `Sequence` poses its key 0 on step k + 1, so no step is lost between two pieces (the world's director ends one step later).
  - **P4, nothing between two steps.** A driven play poses nothing in the updates of the world and does not read the followed source there: only the director poses it.
  - **P5.** `StartCameraTrack` stays refused (see the refused actions).
  - **P6, no video clock.** A `PlayCameraTrack` whose `CameraTrackComponent` has a `clock` (a video) fails when it starts on a director of steps, with a message that names the action, the entity and the reason: a video plays on its own time.
  - **P7, render interpolation.** Unchanged: the owner of the clock attaches the camera root (a director attaches the models it poses, never a camera). The start of a piece is a cut: when the camera root is on the clock of the director, its interpolation is reset at the step of the `Play`, after the first pose of the piece. The commit of the clock can be made right after the `Step()` calls, with no dependency on the update of the world.
  - **Limits.** The pose goes through `CameraTrackComponent.SetPose` and the sampling of `CameraTrackAsset`, the same as the world's director. The play is not previewed by the editor, which plays on the world's director. Demo: `CutsceneDrivenCameraDemo`.
- **Refused actions (P4).** A play whose tree holds an action that follows the world's time is `Invalid` before anything starts, with one message per action, path and reason: `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite`, `StartCameraTrack`, `MoveSprite`, `TintSprite`, `ExitOnInput`, `ScrollLayer` with `duration` > 0, and `PlayClip` with `fade_seconds` > 0. `StartCameraTrack` is refused because the track outlives the cutscene, so only the world's updates, not the steps of the director, would advance it (ADR-0352 P5); `PlayCameraTrack` is allowed (see "Camera tracks" below). `PlaySound`, `StopSound`, `PlayMusic` and `StopMusic` only start something on a step and are allowed; `FadeMusic` follows the steps and ends on the whole step of its duration (P2); `FadeScreen` is evaluated at the steps (see "Screen fades" below).
- **Screen fades (ADR-0434).** [ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md). `FadeScreen`, in all its forms, starts no ramp of the screen effect service: the director poses the value of each step with `ScreenEffectService.PoseFade`. With F = `StepsFor(duration_seconds)`, step k of the action poses k / F of the way, step F the exact target, and the next action runs on step F + 1; a duration of 0 poses the target and the next action runs on the same step. These are the values the world's director draws: `from` itself is never drawn, and the target is reached one step before a gesture or an effect key of the same duration. Between two steps nothing moves. A play that ends before the last step poses the target at once. Without a screen effect service the action still lasts its steps. At the end the overlay stays active on its target; clearing it is left to the game. A flash in two fades, and the choice between `FadeScreen` and the `screen_veil` element of an effect: [screen-effects.md](screen-effects.md#503-on-a-game-driven-clock-adr-0434).
- **Drawn interpolated (ADR-0350).** `director.RenderInterpolationClock = clock` (a `RenderInterpolationClock`; only a director on a game-driven clock takes one, a world director throws `InvalidOperationException`) draws the entities it poses between their two last steps. The root of an entity is attached to the clock before an action first writes its transform (the four gestures) or poses its clip, unless it is already on a clock, or carries a render projection that cannot follow it (a warning is logged once per play, the entity is drawn at its steps). The roots the director attached are detached at the first `Step()` after the end of a play that no other play follows, so that the last step is still drawn interpolated; at once when the clock is changed (the actions that start after attach to the new one) and when the world releases the director. Then they are drawn at their logic state. A posed clip gives its mesh the render time `start + k / rate × speed` (wrapped in the loop period, clamped to the duration otherwise), so the pose drawn at step k is key k; the state keeps `(k + 0.5) / rate × speed`, and events, signals and end steps do not change. A gesture of no duration on an entity of the director's clock is a placement: its transform is drawn at its new place without interpolating the jump (its clip keeps its render pose). The director does not commit the clock: the game commits it once per frame in which steps ran, after all the `Step()` calls of that frame, dated by the remainder of its accumulator; a frame without a step commits nothing:

```csharp
var clock = world.RuntimeSystems.CreateRenderInterpolationClock(1d / 15);
director.RenderInterpolationClock = clock;
// each frame in which steps ran: run the whole steps of the accumulator, then
clock.Commit(accumulatorRemainderSeconds);
```
- **Durations: rounding and drift.** On a game-driven director, each duration is rounded up to a whole step, action by action (P2 above; ADR-0392, D17). A `Sequence` of durations that are multiples of 1 / rate ends on the step of their sum; otherwise the rounding adds up: 600 `Wait`s of 0.1 s at 15 steps per second last 2 steps each, 80 s instead of 60 s. On the world's director, each `Wait` ends on the first update at which its deltas reach its duration, and what that update passes beyond it is not carried to the next action: a long chain of waits drifts by up to one update per wait, more with irregular deltas. To keep a long sequence on time, place its actions with `At` in a `Parallel`: every `At` counts from the start of the `Parallel`, so the rounding happens once per action and does not add up (on a game-driven director an `At` of N / rate seconds in a branch starts on step N).
- **Differences with the world's director (D1).** The refused actions above, a camera track posed by the director at its steps (P1 to P4 of ADR-0352) instead of by the component at each update; a screen fade posed at the steps instead of ramped by the service; a duration ends on a whole step by P2; a clip posed by the director stops on its last pose when the play ends, even a looping one.
- **Limits.** The editor preview plays on the world's director. Other systems (physics, particles, sprites) keep the world's time.


## Entity gestures (ADR-0303)

Five actions act on an entity: play a skeletal clip, turn toward another entity, approach it, step by an offset and return to the start pose. `PlaySound` can also play where an entity stands. They are generic: they do not know what an attack is. The game answers them with `Event` (for example it plays a reaction clip on the target at an impact `Event`). Units are seconds, world metres and, for the angle written in an asset, degrees. Like the other actions, they name an entity or a `$role`, which is how one asset can serve any pair of actors.

| Action | Fields (default) | What it does |
|---|---|---|
| `PlayClip` | `entity`, `clip`, `loop` (false), `wait` (`"end"` or `"none"`, default `"end"`), `hold` (false), `speed` (1), `fade_seconds` (0), `start_seconds` (0), `start_seconds_add` (a parameter name, optional) | Plays the clip on the root `SkinnedMeshComponent` of the entity, or else the first one among its components. With `fade_seconds` above 0 the clip is cross-faded in. `speed` is applied to `AnimationPlaybackSpeed`. With `wait: "end"` the action ends when the clip ends (after `duration / speed`, and, with a fade, after the fade); with `wait: "none"` it ends at once and the clip carries on. With `start_seconds` and the value of the play parameter `start_seconds_add`, the clip starts at that time of the clip, in seconds at speed 1 (ADR-0305): a looping clip at that time modulo its cycle, a clip that is not looped at most at its duration, where it shows its last pose and ends at the next update. The event keyframes before the start, and one exactly at the start, are not raised, as for a clip that starts at 0. A start cannot be combined with a fade (validator). A missing parameter makes the play `Invalid` at `Play`; a negative or non-finite start (once the parameter is added) fails the play. |
| `FaceEntity` | `entity`, `toward`, `seconds` (0), `yaw_offset_degrees` (0) | Turns the entity about the vertical axis of the world until its front, `Forward` (-Z of the component), turned by the offset, points at `toward`. It takes the shortest way, over `seconds`, and writes the exact final rotation. The other axes of its orientation are kept. |
| `MoveRelative` | `entity`, `toward`, `stop_distance` (0), `stop_distance_add` (a parameter name, optional), `seconds` (0), `keep_height` (true) | Moves the entity in a straight line, over `seconds`, to the point on the line that joins it to `toward`, at the distance `stop_distance` plus the value of the named play parameter. With `keep_height`, the distance is measured in the plane perpendicular to the vertical axis, and the entity keeps its own height. An entity already that close, or at the same point, does not move, and the action still lasts `seconds`. A distance that is negative or not a finite number fails the play. The final position is exact. |
| `MoveBy` | `entity`, `offset` {x,y,z} (zero), `seconds` (0), `turn_degrees` (0) | Moves the entity by `offset`, expressed in its own frame as it is when the action starts (so a step back is the positive Z of an entity that faces -Z), and turns it by `turn_degrees` while it moves (see below). The final position is exact. |
| `RestoreTransform` | `entity` (a `$role` only), `position` (true), `rotation` (true), `seconds` (0) | Returns the entity to the position and/or the rotation it had when the play started, over `seconds`. The validator refuses a plain entity name, and an action where `position` and `rotation` are both false. |
| `PlaySound` | `entity` (optional), `bone` (optional), `follow` (false) | With `entity`, the sound is played at the position of the entity's root when the action starts, with the spatial setting of the sound asset. With `bone`, it starts at the origin of that joint instead, in the current pose of the mesh `PlayClip` would use (ADR-0317). With `follow`, the voice then moves with its source on each update of the director. Without `entity`, nothing changes, and `bone` and `follow` are refused. Each field is written only when it is given. |

```json
{ "type": "Sequence", "actions": [
    { "type": "FaceEntity", "entity": "$attacker", "toward": "$target", "seconds": 0.3 },
    { "type": "Parallel", "actions": [
        { "type": "MoveRelative", "entity": "$attacker", "toward": "$target", "stop_distance": 1.0, "stop_distance_add": "reach", "seconds": 0.6 },
        { "type": "PlayClip", "entity": "$attacker", "clip": "Walk", "loop": true, "wait": "none" } ] },
    { "type": "PlayClip", "entity": "$attacker", "clip": "Run", "wait": "end" },
    { "type": "Event", "name": "hit" },
    { "type": "PlaySound", "sound_asset_id": "b41f0a6c-2d58-4a19-9f73-0c5e8a91d2b4", "entity": "$target" },
    { "type": "MoveBy", "entity": "$attacker", "offset": { "x": 0, "y": 0, "z": 0.8 }, "seconds": 0.4 },
    { "type": "RestoreTransform", "entity": "$attacker", "seconds": 0.4 } ] }
```

**`MoveBy` with `turn_degrees` (ADR-0354).** The optional number `turn_degrees` turns the entity during the move, about the up axis of the world (the one `FaceEntity` uses: the physics up axis, else +Y). A positive angle is counter-clockwise seen from above (right-hand rule, like `yaw_offset_degrees`); a negative one is clockwise. The orientation written at progress `p` is the orientation at the start, turned by `turn_degrees × p`, so the direction and turns of 360 degrees and more are kept (450 degrees over 1 s is 225 degrees halfway), and the final orientation is the exact value for `p = 1`. The orientation is written only when the angle is not zero, so a `MoveBy` that does not turn leaves a rotation made by another action alone. The offset is still computed once, in the orientation the entity has when the action starts, whatever the turn. With `seconds` 0 the entity jumps and turns at once; the move and the turn are then a placement for the render interpolation (a jump is not drawn as a slide). The key is saved only when it is not zero, and it has no bound; a value that is not a number is a format error named by its key. An engine without the key moves the entity without turning it. Example, a jump to the right that leaves the entity facing that way: `{ "type": "MoveBy", "entity": "$attacker", "offset": { "x": 3, "y": 0, "z": 0 }, "turn_degrees": -90 }`.

### Play parameters

`CutsceneDirector.Play(asset, roles, parameters)` also takes named numbers, `IReadOnlyDictionary<string, float>`. These fields read one: the `scale_by` of a track of `AnimateTransform`, whose value multiplies the track, `MoveRelative.stop_distance_add`, whose value is added to `stop_distance` (the game computes it per play, for example from the size of the target), and `PlayClip.start_seconds_add`, whose value is added to `start_seconds` (for example a phase that shifts the idle loop of each actor, ADR-0305).

```csharp
director.Play(asset,
    new Dictionary<string, Entity> { ["attacker"] = a, ["target"] = t },
    new Dictionary<string, float> { ["reach"] = 1.5f });
```

- The dictionary is copied. Like the role bindings, it is cleared when the play ends (before the `Ended` handlers run), after an invalid play and at each new `Play`. A null `roles` or `parameters` throws `ArgumentNullException`: an asset without a role passes an empty dictionary. The other `Play` overloads pass no parameter.
- A parameter name follows the rule of role names: ASCII letters, digits, `-` and `_`. An empty name means "no parameter".
- A parameter that an action names and that is not supplied makes the play `Invalid`, before anything starts, with one message per action that reads it: `Play parameter 'reach' of cutscene 'x' is not supplied, and MoveRelative reads it.` (or `PlayClip`) A parameter that nothing reads is ignored. Two directors can play the same asset with different values, as in `CutsceneGesturesDemo`.

### The pose that `RestoreTransform` returns to

`Play` records, for each role it binds to an entity that has a root component, the **local** position and orientation of that component (`LocalPosition`, `LocalOrientation`). It does so at `Play`, not when the first gesture runs, and only for a valid play. The pose is cleared like the bindings. `RestoreTransform` interpolates the current local pose to the recorded one and writes the exact values at the end, only the components it is asked to restore. It writes the local pose, so a root component that has a parent returns exactly to where it was.

### Time and who drives the transform

- A gesture that takes `seconds` follows the play clock (`PlayElapsedSeconds`) and writes the exact final value when it ends. Because that clock advances after the coroutines, a gesture lags `Wait` by one update (D5).
- A gesture fails when it starts, naming the entity and the reason, if the entity has a dynamic physics body or a `CharacterControllerComponent`: those systems write the transform every update, and the engine has no rule to suspend them. A kinematic or static body is allowed. A gesture needs a root component: an entity without one fails the action. A play that is stopped leaves the entity where it is.
- The calculations use the vertical axis of the world: `world.PhysicsWorld?.SpacePolicy?.Up`, else `Vector3.Up`.

### AnimateTransform (ADR-0437)

`AnimateTransform` animates the local transform of the root component of an entity from keyed tracks ([ADR-0437](../decisions/0437-cutscenes-animate-entity-transforms-from-keyed-tracks.md)): a jump, a spin of several turns about any axis, a squash, an entity that grows. `MoveBy` and `FaceEntity` stay the short form of a straight move and of a turn.

| Field | Meaning | Default |
|---|---|---|
| `entity` | an entity name or a `$role` | required |
| `tracks` | `position`, `rotation`, `scale`: one at least | required |
| `axes` | the axes of the position offset: `entity` (those of the entity when the action starts, like `MoveBy`) or `parent` (those of its parent, of the world without one) | `entity` |
| `at_end` | `keep`: the entity stays where the action, or the stop of the play, leaves it; `restore`: it gets its start pose back | `keep` |

```json
{ "type": "AnimateTransform", "entity": "$actor", "tracks": {
    "position": { "scale_by": "height", "keys": [
        { "t": 0, "v": { "x": 0, "y": 0, "z": 0 }, "interpolation": "decelerate" },
        { "t": 0.4, "v": { "x": 0, "y": 1, "z": 0 }, "interpolation": "accelerate" },
        { "t": 0.8, "v": { "x": 0, "y": 0, "z": 0 } } ] },
    "rotation": { "keys": [ { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 0.8, "v": { "x": -360, "y": 0, "z": 0 } } ] },
    "scale": { "keys": [ { "t": 0, "v": 0.5 }, { "t": 0.8, "v": 1 } ] } } }
```

- **Tracks.** They have the format of the tracks of a [`.vfx` effect](visual-effects.md): `keys` in seconds, `interpolation` for the track or for the segment a key opens, `scale_by` (a play parameter), `min` and `max`. A cutscene also takes the curve `smooth`, which a `.vfx` refuses ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md)): a monotone cubic through the keys, whose speed does not jump between two smooth segments and whose components stay between the values of the two keys; next to a segment with another curve, its slope is that of its own edge segment. The action lasts until the last key of its tracks. Without a key at 0, the value of the first key holds from the start.
- **Relative values.** The start pose is the one the entity has when the action starts. `position` is an offset in metres; `rotation` is three angles in degrees applied in the axes of the entity (720 makes two turns); `scale` is a factor, one number or one per axis. An offset of 0, angles of 0 and a factor of 1 give the exact start pose.
- **Only what has a track is written.** A `scale` track plays beside a `MoveBy` in a `Parallel`. Two actions that write the same property are not arbitrated: the last writer wins.
- **Two `restore` that overlap.** Of several `AnimateTransform` of one play with `at_end: restore` on the same property, the last one to end gives back the pose the first one found, whatever the order in which they end; one that ends earlier leaves the property to those still running. A `keep` action, another gesture or another play is not part of it: the last writer wins.
- **`restore`.** The last key is posed on its step and the start pose comes back on the next one, without a glide: the action ends there, one step later than with `keep`. A play that is stopped, replaced or fails gives the pose back at once, and only the properties that have a track. An entity that left the world is not touched. `RestoreTransform` is something else: it returns to the pose of the start of the play, without the scale.
- **Clock.** Each step poses the value of its time, so the end is exact at any rate. On a director drawn on a render clock the entity is drawn interpolated; an action whose keys are all at 0 is a placement, drawn at its place at once. A `step` key inside a track glides over one step when it is drawn: chain two actions for a sharp cut.
- **Refused.** At validation: no track, a track without a key, a negative time, a scale key that is not above 0 (it has no inverse transform; hide an entity with `SetVisible` or `FadeEntity`). When the action starts: an entity that is not in the world, has no root component, or is moved by a dynamic body or a character controller, and a play parameter that makes the scale 0 or less. The play fails and the pose does not change.
- **Limits.** Collision shapes keep the size they were built with. A turn of more than 180 degrees in one step is drawn along the shortest path between the two steps; the logic stays exact.
- **Demo.** `EntityTransformTrackDemo` ([demos-check-notes.md](demos-check-notes.md#entity-transform-track)).

### Presence of an entity (ADR-0346)

Two actions show, hide and fade an entity. Like the gestures, they name an entity or a `$role`, and they fail with a message that names the entity when it is not in the world.

| Action | Fields (default) | What it does |
|---|---|---|
| `SetVisible` | `entity` or `group`, not both, and `visible` (required) | With `entity`, sets `Entity.IsVisible` at once and ends. A hidden entity, its children, its shadow and its lights are not drawn (`Entity.Draw` skips it). Visibility only affects rendering (ADR-0256): the entity still updates, animates its clips and plays its sounds, and other actions can still target it. |
| `FadeEntity` | `entity`, `opacity` (0 to 1, both required), `seconds` (0), `blend` (`Alpha`, `Additive` or `Subtractive`; `Alpha`), `layering` (`AllLayers` or `NearestLayer`; `NearestLayer`) | Moves `SkinnedMeshComponent.Opacity` linearly from its value when the action starts to `opacity`, over `seconds` of the play clock, and writes the exact final value. The mesh is the one `PlayClip` would use: the root `SkinnedMeshComponent`, or else the first one; an entity without one fails the action. `seconds` of 0 applies the opacity at once. |

```json
{ "type": "Sequence", "actions": [
    { "type": "SetVisible", "entity": "$actor", "visible": false },
    { "type": "At", "seconds": 1, "actions": [
        { "type": "SetVisible", "entity": "$actor", "visible": true },
        { "type": "FadeEntity", "entity": "$actor", "opacity": 0, "seconds": 2 },
        { "type": "FadeEntity", "entity": "$actor", "opacity": 1, "seconds": 2, "blend": "Additive", "layering": "AllLayers" } ] } ] }
```

- **Blending during a fade.** While a fade is in progress, and after one that ends below 1, the component is blended: `BlendModeOverride` is `blend` and `BlendLayering` is `layering` (ADR-0295, ADR-0316). `Opacity` has no effect on an opaque primitive without a blend mode, which is why the action sets one. `NearestLayer` keeps one intensity where the model covers itself; `AllLayers` stacks the layers, which an additive fade shows as a glow. A blended component casts no shadow and leaves the depth prepass (ADR-0295): the shadow of the entity goes when its first fade starts, not progressively.
- **A fade that ends at 1 gives back the blending.** The blend mode override and the layering that the component had before its first fade are kept, and a fade whose `opacity` is exactly 1 puts them back and forgets them, so no blend remains, the shadow is back and the entity draws as before. A fade that ends below 1 leaves the blend in place; a later fade, even a separate play, still finds what to give back. A play that is stopped mid-fade leaves the component blended at the opacity it reached.
- **Not arbitrated.** Two fades on the same entity are not arbitrated: the last writer wins, like the gestures. A fade does not hide the entity: at an opacity of 0 it is still drawn, invisibly; add a `SetVisible` to stop drawing it. The editor draws hidden entities in its world view; the preview of the game view hides them.
- **A whole group ([ADR-0463](../decisions/0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md)).** `{ "type": "SetVisible", "group": "scenery", "visible": false }` hides a [render group](render-groups.md#hide-a-group). An empty `entity` or `group` is an absent one. It writes nothing on the members, so showing the group gives each one its own visibility back, with what the game changed meanwhile; entities that enter the group meanwhile are hidden too. A play holds one hide per group: hiding twice counts once, and showing does not touch the hide of another play or of the game. The hide ends with the play, unlike the visibility of an entity: after its last step was drawn when it completes, at once when it is stopped, fails, is replaced or the world is cleared. A game that wants the group to stay hidden, or hidden across two plays, holds its own hide. A group no entity is in gives one warning.
- **Drawn with its step ([ADR-0463](../decisions/0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md)).** On a director with a render clock, `SetVisible`, `ShowSprite` and `HideSprite` attach the visibility of their entity to the clock until the first step after the play, and `FadeEntity` the opacity and the blending of its mesh: the change appears on the same image as the poses, the tints and the effects of its step. Nothing else is attached: an entity the game moves or animates at each image is drawn at its place, without delay. A visibility the game changes meanwhile is drawn with the next step. An entity on another clock keeps it. The image, the colour, the blend mode and the place `ShowSprite` gives to a sprite that is already visible change at once. A film (`PlayVideoSprite`, `StartVideoSprite`) runs on its own time and shows at once.
- **Demo.** `CutsceneEntityPresenceDemo` ([demos-check-notes.md](demos-check-notes.md)).

### TintGroup (ADR-0436)

`TintGroup` brings the tint of a [render group](render-groups.md) of the world, for example its scenery, to a colour, an amount, or both ([ADR-0436](../decisions/0436-render-groups-carry-a-tint.md)).

| Field | Meaning | Default |
|---|---|---|
| `group` | the name of the render group, compared exactly | required |
| `color` | `[ red, green, blue ]`, a display colour, each component 0 or more; without it the colour stays | none |
| `amount` | 0 (no effect) to 1 (`texel x colour`); without it the amount stays | none |
| `seconds` | length of the ramp on the play clock; 0 applies the target at once | 0 |
| `interpolation` | `linear`, `ease` (slow at both ends), `accelerate` (slow at the start) or `decelerate` (slow at the end) | `linear` |

```json
{ "type": "Sequence", "actions": [
    { "type": "TintGroup", "group": "scenery", "color": [ 0, 0, 0 ], "amount": 0.8, "seconds": 0.5 },
    { "type": "At", "seconds": 2, "actions": [
        { "type": "TintGroup", "group": "scenery", "amount": 0, "seconds": 0.5 } ] } ] }
```

- **One tint per group and per play.** An action starts from the value the play reached, so a new target in the middle of a ramp does not jump. It takes over only the properties it gives: a new colour does not stop a ramp of the amount.
- **First action.** At the first action of a play on a group the amount starts at 0 and the colour takes its target at once; that action needs a `color`.
- **End.** The tint leaves the group when the play ends, however it ends: nothing has to be undone.
- **Refused at validation:** an empty `group`, neither `color` nor `amount`, a component below 0, an amount outside 0..1, a negative `seconds`. A group that no entity names gives one warning, and the play goes on.
- **Demo.** `RenderGroupTintDemo` ([demos-check-notes.md](demos-check-notes.md#render-group-tint)).

### Limits of the entity gestures

- **A clip keeps playing when the play stops (P2).** `Stop` and a replacing `Play` do not stop a clip that `PlayClip` started, like `MoveSprite` leaves its sprite: the pose it reached stays. A `wait: "end"` action never blocks a play: if another caller replaces the clip (another `PlayAnimation`, a `PlayClip`, `StopAnimation`, a graph, `PauseAnimation`, or a change of `AnimationPlaybackSpeed`), the action ends at the update where it sees it, and if the entity leaves the world it fails. The check reads `SkinnedMeshComponent.AnimationPlayGeneration`, which rises at each of those calls.
- **Where a sound plays, and whether it follows (P6, ADR-0317).** Without `follow`, `PlaySound` with `entity` reads the position once, when it starts, and the voice stays there. With `follow`, a coroutine detached from the director moves the voice to its source (the bone, else the root) on each update, from the step the sound starts on. It stops at the first of: the play is stopped or replaced, the voice ends, the entity leaves the world, or the source can no longer be read (the mesh lost its pose or changed skeleton, or the entity lost its root component). The voice then keeps its last position and plays on. A sound that should follow its source beyond the play is the job of `SoundEmitterComponent`, which follows a scene component, not a bone. A missing bone, an entity without a `SkinnedMeshComponent` and a mesh without a pose fail the play, naming the entity and the bone. A sound asset whose spatial mode is `None` plays as without `entity`.
- **A driven entity is refused (P8).** An entity with a dynamic body or a character controller fails `FaceEntity`, `MoveRelative`, `MoveBy`, `AnimateTransform` and `RestoreTransform`. `FollowPath` accepts a character controller (see "FollowPath"). A kinematic one is allowed. Root motion of a clip is neither enabled nor consumed by `PlayClip`.
- **One update behind `Wait` (D5).** See above.
- **World-pose gestures and a parent (O6).** `FaceEntity`, `MoveRelative`, `MoveBy` and `FollowPath` read and write the world pose of the root component, and `SceneComponent.Position` and `Orientation` compose the parent like the drawing does ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)); the orientation is the rotation of the world matrix ([ADR-0428](../decisions/0428-the-world-orientation-of-a-scene-component-is-the-rotation-of-its-world-matrix.md)). `RestoreTransform` and `AnimateTransform` write the local pose and are exact either way.
- **`speed` stays on the component.** `PlayClip` always sets `AnimationPlaybackSpeed`, even to 1, and does not restore it afterwards: the next clips of that component play at that speed.
- **`hold: false` is the same as `hold: true`.** The animation controller keeps the last pose of a clip that is not looped after its end, whatever `hold` says; the field is read, validated and saved, but adds no behaviour.
- **A target of a name and a role.** `toward` and `entity` resolve like any `entity` field. A `$role` that is not declared is refused by the validator in `toward` too.
- **A gesture does not arbitrate.** Two plays that move or animate the same entity are not arbitrated: the last writer wins.

## FollowPath (ADR-0401)

`FollowPath` moves an entity through a list of points, each reached at its own time, and can raise an event when a point is reached: a scripted walk whose steps are heard where they land. The decision is [ADR-0401](../decisions/0401-a-cutscene-can-move-an-entity-along-a-timed-path.md).

```json
{ "type": "FollowPath", "entity": "$walker", "orient": "Path",
  "points": [
    { "time": 0,   "position": { "x": 0, "y": 0, "z": 0 } },
    { "time": 0.5, "position": { "x": 1, "y": 0, "z": 0 }, "event": { "name": "step", "payload": "left" } },
    { "time": 1.0, "position": { "x": 2, "y": 0, "z": 0 }, "event": { "name": "step", "payload": "right" } },
    { "time": 2.0, "position": { "x": 2, "y": 0, "z": -2 } } ] }
```

```csharp
director.EventRaised += (in CutsceneEventNotification notification) =>
{
    if (notification.Name == "step") { PlayFootstep(notification.Payload); }
};
```

- **Fields.** `entity` is a name or a `$role`. `points` holds at least one point; each has `time`, seconds since the start of the action, finite, not negative and greater than the time of the point before it, and `position`, in world coordinates. `event` is optional and is read and checked like an `Event` action (`name` required, `payload` optional text). `seconds` is optional: the action lasts until the time of the last point, or `seconds` when given, which must be at least that time. `orient` is `None` (default) or `Path`; `yaw_offset_degrees` defaults to 0. `shape` is `Linear` (default) or `Smooth`, `ease` is `None` (default), `In`, `Out` or `InOut`, and `turn_seconds`, finite and not negative, defaults to 0; these three are not written at their default ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md)). Another field that is not given is not written back. The validator names the point of a wrong field, for example `FollowPath.points[1].time (1) must be greater than the time of the point before it (1): the times of the points must increase strictly.` on the path `root_action.points[1]`.
- **Position.** At time `t` of the play clock since the start of the action, with `shape` `Linear` and `ease` `None`, the entity is at the linear interpolation of the two points around `t` (the other cases: next three points); before the first time it is on the first point, after the last time on the last point, and the last point is written exactly at the end. The whole position is imposed, height included. The result at a time does not depend on the rate of the updates, and the time scale applies through the play clock. Like the other gestures, the action poses the time the play clock read when the update began.
- **Smooth shape.** `shape` `Smooth` joins the points with a curve that passes through each of them with no angle: a centripetal Catmull-Rom in the horizontal plane, and a height that stays, on each segment, between the heights of its two points. The first and the last segment leave and arrive straight, so a path of two points is a straight line. A segment with no horizontal length is vertical, and the entity stops turning next to it. Two consecutive points at the same place are a wait. The curve may leave the straight line between two points sideways, so it can graze a wall; between two points its height does not follow the ground.
- **Speed.** With `shape` `Smooth` or an `ease`, the distance along the path is a monotone cubic of the time: the entity is on each point at its time, the speed does not jump and it never goes back. Times that are proportional to the distances give a constant speed. `ease` `In` starts at rest, `Out` ends at rest, `InOut` both. The clip of a walk keeps its own speed while the entity accelerates.
- **Turn time.** With `orient` `Path` and `turn_seconds` above 0, the orientation is the average of the direction of the path over that time, centred on the instant, angles taken the shortest way (an exact half turn goes counter-clockwise seen from above): a right angle at a point reached at 1 s, with 0.5, has turned 0° at 0.75 s, 45° at 1 s and 90° at 1.25 s. During a wait or a vertical segment the direction is that of before. At the end of the action the entity faces the last segment.
- **Events.** The event of a point is raised through `CutsceneDirector.EventRaised` at the update where the time of the action reaches the time of the point, after the pose of that update, once, in the order of the points, even when one update crosses several points. `notification.Action` is the `EventCutsceneActionData` of the point. A point at time 0 raises its event in the first update of the action. If a handler stops the play, no more event of the path is raised and the entity is not moved again.
- **Character controller.** An entity with a `CharacterControllerComponent` is accepted. While the path runs, the controller is set to `CharacterControlMode.Disabled`, so that its own update, after the coroutines, applies no gravity, ground snap or move; it is posed by `Teleport` at each update, which keeps its triangle and clears its intent and velocity, and the whole position of the path is written after it (the heading mode puts the root on the plane of its triangle). At the end, on a failure or when the play is stopped, it gets back the mode it had at the start, unless another caller set a mode meanwhile. Paths that overlap on one controller (a play that replaces another during its path, two paths of a `Parallel`) are counted: the first keeps the mode, and only the last one to end gives it back, so the controller stays `Disabled` through the whole of the last path. An entity with a dynamic physics body fails the action at its start, naming the entity and the body.
- **Orientation.** With `orient` `Path`, the entity turns about the vertical axis of the world so that its forward axis plus `yaw_offset_degrees` follows the horizontal direction of the segment it is on, by the rule of `FaceEntity`, at once on each segment when `turn_seconds` is 0 (a smooth path follows the direction of its curve at every instant). Before the first time it faces the first segment, after the last time the last one. A segment with no horizontal length, or a path of one point, keeps the orientation. A forward axis parallel to the vertical fails the action at its start.
- **Clocks.** On a clock the game advances (ADR-0304), the time is the elapsed steps over the steps per second, and the action ends on the step P2 gives for its duration: a path of one second at 60 steps per second is on its last point 60 steps after its start. The event of a point is raised on the step P2 gives for its time: a point at 0.1 s raises it on step 6 at 60 steps per second.
- **Stopped play.** The entity stays where it is and no remaining event is raised.
- **Limits.** The controller publishes no velocity during the path: `Velocity` reads zero, so a walk clip is played by `PlayClip` alongside. An event is raised at the update that reaches its point, not at the exact time of the point (`ElapsedSeconds` gives the play clock). The controller of a stopped play gets its mode back when the coroutine is released, at the next update of the coroutines of its director; a director on a game-driven clock that is stopped and never stepped again leaves it `Disabled`. The interpolation is linear only; there is no path by distance or speed, no loop, no smoothed turn and no list of actions on a point.

## Sprite, repeat and exit-on-input actions (ADR-0129)

Six actions let a `.cutscene` play a 2D sprite sequence from data alone: `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `Repeat` and `ExitOnInput`. The decision is [ADR-0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md), the working example is `Projects/SpriteCutsceneSample` (its README lists the controls and the files), and the sprite component they drive is described in [static-sprite-component.md](static-sprite-component.md). Fields are snake_case, like the other actions.

### Fields

Types read by the loader: `x`, `y`, `speed` and `duration` are JSON numbers, integer or decimal, read as `float`, and must be finite (`NaN`, an infinity or a literal out of the `float` range such as `1e39` is a format error naming the key). `count` is a JSON integer; a decimal such as `2.5`, a string or a boolean is refused. `entity`, `sprite`, `mapping`, `next_cutscene` and every element of `inputs` are strings that are not blank: an empty or whitespace-only string is refused.

`color` in an action (`ShowSprite`, `TintSprite`) follows the cutscene convention of the `from` and `to` colours of the explicit `FadeScreen`: an array `[r, g, b]` (alpha 255) or `[r, g, b, a]`, each an integer from 0 to 255. An object such as `{"r": ...}`, an array of 2 or 5 entries, a decimal or a value out of 0..255 is refused. The saver always writes four entries, so a `[r, g, b]` that is read and saved comes back as `[r, g, b, 255]`. This differs from the `color` of a sprite component in a `.world`, which is an object (see the component doc).

| Action | Field | Required | Meaning |
|---|---|---|---|
| `ShowSprite` | `entity` | yes | Name of a world entity whose root component is a `StaticSpriteComponent`. |
| | `sprite` | no | Name of a catalogued `.sprite` asset to load into the component. |
| | `x`, `y` | no, together | World position of the sprite. `x` without `y`, or the opposite, is a validation error. Z is kept. |
| | `color` | no | Tint, array form above. |
| | `blend_mode` | no | Exact name of `SpriteBlendMode`: `Opaque`, `AlphaBlend`, `Additive` or `Subtractive`. Any other value is a format error. |
| `HideSprite` | `entity` | yes | |
| `MoveSprite` | `entity`, `x`, `y`, `speed` | yes | Target position, and speed in world units (pixels) per second. `speed` must be greater than 0. |
| `TintSprite` | `entity`, `color`, `duration` | yes | Target colour, and duration in seconds. `duration` must be at least 0. |
| `ScrollLayer` | `entity`, `speed` | yes | An entity with a `ParallaxLayerComponent` ([parallax-layers.md](parallax-layers.md)), and the speed its layer goes to: an object `{x, y}` in world units per second, along the axes of the sprite. |
| | `duration` | no | Seconds to reach the speed, in a straight line; 0, the default, for at once. A negative value is an error. |
| `Repeat` | `count`, `actions` | `count` yes | Integer of at least 0; 0 repeats without end. `actions` is a list, like the one of `Sequence`. |
| `ExitOnInput` | `mapping`, `inputs`, `next_cutscene` | yes | Name or id of a catalogued `.buttonsMapping`; a list of entry names of that mapping, at least one; name or id of a catalogued cutscene. |

An absent `ShowSprite` field keeps the value the sprite has. `ShowSprite` makes the entity visible (`Entity.IsVisible`) and stops the motion and the tint in progress; `HideSprite` makes it invisible and stops both too.

Example, the sprite actions of one lap:

```json
{ "type": "Repeat", "count": 0, "actions": [
  { "type": "ShowSprite", "entity": "orb-left", "sprite": "orb", "x": -200, "y": 35, "color": [128, 128, 128], "blend_mode": "Additive" },
  { "type": "MoveSprite", "entity": "orb-left", "x": -60, "y": 35, "speed": 120 },
  { "type": "TintSprite", "entity": "orb-left", "color": [255, 255, 255], "duration": 1 },
  { "type": "At", "seconds": 1.2, "actions": [
    { "type": "HideSprite", "entity": "orb-left" } ] }
] }
```

### Time rule

- Motion and tint are counted in seconds and pixels per second, not in frames. A consumer that counts frames converts them.
- The four sprite actions are instantaneous: they start the motion or the tint (or change the sprite) and the sequence continues in the same frame. Waiting is up to a following action such as `Wait`.
- The state lives on the `StaticSpriteComponent` and advances in its `Update`, with the time the entity update receives (the scaled game time, like `Wait`). In `World.Update` the runtime systems, coroutines included, run before the entity loop. An action started in frame U therefore already advances in the entity update of the same frame U. A motion or tint advances only while the entity is updated.
- A move follows the straight line to the target at constant speed and sets the target exactly on arrival; only X and Y change. A tint is linear per channel, rounded to the nearest integer, and sets the target exactly at the end; a duration 0 sets it at once. A new `MoveSprite` or `TintSprite` replaces the one in progress.
- `ScrollLayer` ([ADR-0612](../decisions/0612-a-parallax-layer-component-moves-the-sprite-of-its-entity-for-each-view.md)) is instantaneous too: the layer changes its speed in its own `Update`, never jumps, and keeps the speed after the cutscene. An entity without a layer fails the play, with its name.

### Repeat

- Each lap plays the children in sequence. `count` N plays N laps; 0 plays without end until the cutscene stops. A finite `count` with an empty list ends at once. An empty list is a validation warning, as for `Sequence`.
- **Zero-frame guard.** A lap of an endless `Repeat` that ends without any frame passing (only instant children, or an empty list) fails the play (`Failed`, the message names `Repeat`) instead of freezing the game. Add a `Wait` or another action that takes time.
- A finite `Repeat` has no such guard: a huge `count` with only instant children plays every lap inside one update.
- A child that fails, or a play that is replaced, ends the `Repeat`. Stopping the cutscene during a lap runs nothing more.

### At

- `{ "type": "At", "seconds": 1.5, "actions": [ ... ] }` waits `seconds` from the moment it starts, then plays its children in sequence. It is the same as `Sequence[Wait(seconds), ...]`, with the delay kept as one explicit number.
- **Placement in a `Parallel`.** All the branches of a `Parallel` start together, so the `At` actions of a `Parallel` are clips placed at their own times: `seconds` is the time of the clip in that block. The branches of a `Parallel` start one update after the `Parallel` itself.
- `seconds` is a JSON number, integer or decimal, and must be finite; a missing key reads as 0. A negative value, or a value that is not a number, is a validation error naming `At.seconds`. An empty `actions` list is a validation warning, as for `Sequence`. A 0 or absent delay does not wait and loses no frame compared with a `Sequence`.
- The saver writes `seconds`, then `actions`. The schema version does not change: an engine without `At` loads it as an unknown type and refuses the cutscene with an error, instead of playing it wrongly.
- Observation: `ActionStarted` is raised for the `At` when it starts, then for each child as it starts, and `ActionEnded` for the `At` after its last child ended. Stopping the cutscene during the wait, or during a child, runs nothing more. A child that fails ends the `At`.
- The editor edits `seconds` in the Inspector and the timeline shows the children of an `At` at `start + seconds` ([ADR-0141](../decisions/0141-the-cutscene-format-gains-an-at-action-and-the-timeline-places-actions-in-time.md)).

### RandomChoice and random_extra_seconds

The decision is [ADR-0544](../decisions/0544-cutscenes-draw-branches-and-delays-from-the-seed-of-the-play.md); a worked example is in [Random branches and delays](cutscenes.md#random-branches-and-delays).

- **`RandomChoice`** picks one child each time it runs, then plays it as a `Sequence` of that child alone: a stop, a failure, and a `Parallel` that waits for it behave the same. The other children do not start and raise no notification. An empty list ends at once, with a validation warning.
- **`weight`** is read on the direct children of a `RandomChoice` only: a finite number of at least 0, 1 when it is absent. The chance of a child is its weight over the sum of the weights. A list whose weights are all 0 is a validation error. The saver writes a weight other than 1, right after `type`.
- **`random_extra_seconds`** of a `Wait` or an `At` is a finite number of at least 0. Each run lasts `seconds` plus a time drawn evenly above 0 and up to this value; on a game-driven clock the total is then rounded up to whole steps, like any duration. The saver writes it only when it is not 0.
- **Draws.** `value = f(seed of the play, rank of the action among those that draw in tree order, number of its run)`. Nothing is shared between two actions, so two loops of a `Parallel` do not disturb each other, and the values are the same at any update rate.
- **Seed.** `CutsceneDirector.RandomSeed` (null by default: a new seed at each play) and `CutsceneDirector.PlayRandomSeed` (the one in use). It also gives the seeds of the visual effects with `random_seed` that `PlayEffect` starts. The next cutscene of an `ExitOnInput` is a play like another: it takes a new seed, or the given one again.
- **Endless loops.** The validator refuses an endless `Repeat` when a branch that can be picked makes a lap of actions that are all known to be instant. A `Parallel` that is not empty never counts as instant. On a game-driven clock such a lap can still take no step: it then fails the play, as for any `Repeat`.
- **Older versions.** The format stays version 2. An engine without `RandomChoice` refuses the file as an unknown type, but ignores `random_extra_seconds`, and an editor without it erases the key when it saves.

### ExitOnInput

- The action is instantaneous. It arms a watch (a coroutine owned by the director) for the rest of the play; a new `ExitOnInput` replaces the watch in progress.
- The watch keeps its own `InputMappingManager`, limited to the listed entries, so it does not collide with the mappings of the game. It updates it once per frame with the keyboard, mouse and game pad managers of the game's `InputComponent`, and reacts to the press of the frame (`Pressed` and not `PressedPreviousFrame`), not to a held input.
- **Arming rule.** The first update of the watch only records the state of the inputs and cannot trigger it. A key held when the watch is armed triggers only after a release and a new press, so the key that left a cutscene does not skip the next one.
- On a press, the watch asks the director to play `next_cutscene`. `Play` first stops the play in progress (`Ended` with `Stopped`), the watch included, then starts the next cutscene.
- **Lifetime.** The director keeps the handle of the watch and stops it before it raises `Ended`, on every end of a play: `Completed`, `Failed`, `Stopped`, and replacement by a new `Play`. No watch survives its play: a press after a `Completed` cutscene plays nothing.
- **Frame order, measured** (`ExitOnInputCutsceneActionTests`). In `CasaEngineGame.Update` the UI update (`UINavigationInput` included) runs first, then `GameManager.UpdateWorld` (`World.Update`: coroutines, then entities), then the game components through `base.Update`, `InputComponent` among them. The watch therefore reads the device state of the previous frame. With the `InputComponent` reading the press in frame P, the cutscene stops in P+1 and the first step of the next cutscene runs in P+2. An action that arms in frame U has its watch's first step, which only records, in U+1.

### Failures

- **Validation.** A cutscene with a validation error does not play: the director goes to the `Invalid` state and no `Ended` is raised for it. The validator refuses a missing required field, a field of a wrong type (see Fields), `speed` not above 0, a negative `duration` or `count`, a `color` that is not 3 or 4 integers of 0..255, `x` without `y` (or the opposite), an unknown `blend_mode`, and an empty `inputs` list. Each message names the action and the field.
- **At run time** the play ends `Failed` (`Ended` raised once, the reason logged with the action and, when there is one, the field and the value, like `OpenScreen`; the no-running-game case names only the action) when the entity is not found in the world, its root component is not a `StaticSpriteComponent`, the `sprite` is not in the asset catalogue, a mapping, an input of the mapping or a cutscene cannot be found, or the world has no running game for `ExitOnInput`.
- **Catalogue entries and loading (`ShowSprite`).** A `sprite` whose catalogue entry is not a sprite asset fails the play, and the message gives the type it is catalogued as. A sprite that cannot be loaded also fails the play, and the entity keeps its current sprite: the component builds the new sprite before it gives the old one back. `ShowSprite` checks the entity, the component and the catalogue entry before it changes anything.

### Limits

- **Motion and tint outlive the cutscene (O2).** Their state is on the component: when the cutscene stops, a move or tint in progress continues until it ends. Nothing freezes them.
- **The same press can reach the UI navigation (O4).** The watch reads the devices on its own and does not consume the press, so a screen that binds the same key, a skippable video for example, sees it too.
- **The game pad is read without window focus (O5).** The engine reads the game pad even when the window has no focus, so a press in another application can trigger an `ExitOnInput` (seen at the Launcher with the sample).
- **A finite `Repeat` with a huge `count` and only instant children** plays every lap in one update.
- **The blend applies to the whole sprite (O1),** not per texel: the per-texel semi-transparency of `SpriteData.PsxSemiTransparency` ([sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md)) is not tied to the `blend_mode` of an action.

## PlayVideoSprite (ADR-0130)

`PlayVideoSprite` plays a film that is drawn as a sprite of the world, so other sprites can be shown over it (for example a `ShowSprite` that fades in above the film, in a `Parallel`). The decision is [ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md), the component, its JSON, its creation failures and the depth rule are in [video.md](video.md#9-the-world-video-component), and the working example is `Projects/VideoSpriteSample`.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `PlayVideoSprite` | `entity` | yes | Name of a world entity whose root component is a `VideoSpriteComponent`. A string that is not blank. |

```json
{ "type": "PlayVideoSprite", "entity": "clip" }
```

- **Wait.** The entity is made visible (`Entity.IsVisible`), the film starts from picture 0, and the action ends when the film has ended. The entity is then hidden. The wait is paced by the scaled game time, like the sprite actions.
- **Cleanup.** If the play stops before the film ends (stop, replacement by `ExitOnInput`, failure), the film is stopped and the entity hidden, except when the component was already disposed or the entity removed from the world (the world is cleared). The cleanup of an interrupted play runs at the next update of the coroutine manager, one game frame later.
- **Failures.** The play ends `Failed` (message naming the entity) when the entity is not in the world, when its root component is not a `VideoSpriteComponent`, or when the component has no player (it was never initialised in a world: an entity listed in the world before its `InitializeWithWorld` failed, as the editor's immediate entity reference `World.AddEntityReferenceImmediate` can leave it). An entity whose video could not be created is not in the world (see video.md, creation failures), so it fails as an unknown entity. The validator refuses a missing or blank `entity`.
- **Measured frames** (`CasaEngine.Tests`, a film of 3 pictures at 10 pictures per second, so a step of 0.1 s; one game frame is the coroutines, then the `Update` of the entities). The film starts on picture 0 in the coroutine update of game frame 1, then the component `Update` of the same game frame advances it: it is on picture 1 at the end of game frame 1. The wait ends, and the entity is hidden, in game frame 4, the turn after the last picture of the film: the entity is visible during 3 game frames.
- **Limits.** The only way out of the film is leaving the cut-scene, with `ExitOnInput`.

## PlaySound and PlayMusic: the `lifetime` option (ADR-0161)

`ChangeWorld` clears the world it leaves, and the clear stops every voice that world owns. By default `PlaySound` and `PlayMusic` give the voice to the current world, so it stops at the world change. `"lifetime": "Game"` gives it no owner: the voice survives `ChangeWorld` and goes on in the next world.

| Field | Values | Default | Meaning |
|---|---|---|---|
| `lifetime` | `World`, `Game` (case-sensitive) | `World` | who owns the voice; written in the file only when it is `Game` |

- **Stopping a `Game` voice.** `StopMusic` stops every track whatever its lifetime, and so does a `PlayMusic` with `crossfade` true. A sound of an exclusion group is stopped by the group (ADR-0083). `StopSound` only stops a held sound, which cannot have the `Game` lifetime: a looped `Game` sound cannot otherwise be stopped by a cut-scene.
- **Scope.** Only the sounds and the music started by these two actions. Sounds of a `SoundEmitterComponent` and of UI screens keep their owner.
- **Errors.** An unknown value keeps `World` and the validator reports `PlaySound.lifetime must be one of World, Game, but is ...` (same for `PlayMusic`).
- **Example.** `Projects/CutsceneAudioLifetimeSample`: music with `Game`, a looped sound with the default, then `ChangeWorld`. The data is tested; the sound has not been checked by listening.

## Held sounds: PlaySound with a name, and StopSound (ADR-0419)

A sound that must last as long as something else, such as a charge that hums until the blow lands, needs two things: a loop, and an end. The loop is in the `.sound` asset (`is_looped`, and `loop_start_sample` for an attack that plays once, see [audio-system.md](audio-system.md) section 3). The end is the job of the cut-scene: `name` makes the sound a **held sound**, which belongs to its play, and `StopSound` stops it. The decision is [ADR-0419](../decisions/0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md).

```json
{ "type": "PlaySound", "sound_asset_id": "...", "entity": "$caster", "name": "charge" },
{ "type": "WaitSignal", "name": "impact" },
{ "type": "StopSound", "name": "charge", "fade_out_seconds": 0.3 }
```

**The name.** It is known only in its play: two directors that play the same file stop their own sounds. It compares with case. Several sounds may share a name: they add up, and one `StopSound` stops them all.

**The end.** A held sound stops at the first of these:

| Cause | How it stops |
|---|---|
| `StopSound` | with its fade |
| the play completes | short fade; the fade of a `StopSound` in progress goes on to its end |
| the play is stopped, fails or is replaced | short fade, which also cuts a fade in progress |
| the entity it is played at leaves the world | short fade, at the next update of the world or step of the director |
| the world is cleared (`ChangeWorld`) | at once |

The short fade lasts 10 ms, so that cutting a loop does not click. `StopSound` with `fade_out_seconds` 0 uses it too. A voice that is paused is silent already and stops at once. A sound that must finish by itself, such as a short impact at the end of a cut-scene, takes no `name`.

**The pause.** On the clock of the world, held sounds pause while the time scale is 0, and go on from where they were; a slow time scale does not change them. They also pause while their world sleeps (`World.Sleep`), until its first update after it wakes. A sound that starts during such a pause waits silently at its beginning. On a [game-driven clock](#game-driven-clock-adr-0304-adr-0306) the time scale is ignored: a game that pauses calls `AudioService.PauseAllExceptBus`, then `ResumeAllExceptBus`, and stops calling `Step`, because a sound started after `PauseAllExceptBus` is not paused by it. These reasons add up with a call to `AudioService.Pause`: the sound plays again when none is left.

**Limits.**

- A fade follows the real time of the audio service, like the one of `StopMusic`: a pause does not hold it.
- There is no release tail in the asset. Start a second sound, without a name, next to the `StopSound`.
- An exclusion group, a sound of higher priority that needs the voice, and the end of a play session of the editor also cut a held sound.
- Only a resident sound can be held: `PlaySound` refuses a streamed one (`is_streaming`), which `PlayMusic` and `StopMusic` handle.
- Sounds without a name keep playing through a time scale of 0, as before.

## StartVideoSprite (ADR-0132)

`StartVideoSprite` starts the film of a world video entity and returns at once. The film then belongs to its component, like a sprite movement or tint (ADR-0129): it runs to its end whatever happens to the cut-scene, and the component hides the entity in the update where it ends. Use it when leaving the cut-scene (for example with `ExitOnInput`) must let the film run on under the exit fade. The decision is [ADR-0132](../decisions/0132-a-world-video-can-run-to-its-end-after-its-cutscene.md), the component side is in [video.md](video.md#95-the-startvideosprite-cut-scene-action), and the working example is `Projects/VideoSpriteExitSample`.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `StartVideoSprite` | `entity` | yes | Name of a world entity whose root component is a `VideoSpriteComponent`. A string that is not blank. |

```json
{ "type": "StartVideoSprite", "entity": "clip" }
```

- **No wait.** The entity is made visible, the film starts from picture 0 with `Play(hideWhenEnded: true)`, and the action ends in the same update: it yields no frame, so the next action of a `Sequence` runs at once. In an endless `Repeat`, a lap that holds only this action lets no frame pass and fails the play: add a `Wait` (for example as long as the film, or longer).
- **No cleanup.** Nothing of the cut-scene stays with the film: a stop, a replacement by another play (`ExitOnInput` among them), a failure or the normal end of the play leaves it running. Only clearing the world stops it.
- **End.** The component hides the entity in the update where the film ends (a picture that cannot be decoded ends it too). The last picture is drawn exactly its duration, one game frame less than with `PlayVideoSprite`.
- **Restart.** Another `StartVideoSprite` on the same entity, for example at the next lap of a `Repeat`, starts the film again from picture 0, even before its end, and shows the entity.
- **With `PlayVideoSprite`.** A `StartVideoSprite` on a film a `PlayVideoSprite` waits for takes it over: the older action ends without stopping or hiding it. A `PlayVideoSprite` on a film started by `StartVideoSprite` owns it, and its cleanup applies.
- **Failures.** Same as `PlayVideoSprite`, with messages that begin with `StartVideoSprite:`. The validator refuses a missing or blank `entity`.
- **Measured frames** (`CasaEngine.Tests`, same film and steps as `PlayVideoSprite` above). Started in game frame 1, the film of 3 pictures ends, and the entity is hidden, in game frame 3: the entity is visible during 2 game frames.
- **Limits.** No action stops or hides a film started this way from another cut-scene.

## PlayCameraTrack and StartCameraTrack (ADR-0266)

`PlayCameraTrack` and `StartCameraTrack` play the camera track of a world entity: a `CameraTrackComponent` that poses the camera from a `.cameratrack` asset, on the clock of a video of the world. The decision is [ADR-0266](../decisions/0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md); the component, the asset and their JSON are in [camera-behaviour-components.md](camera-behaviour-components.md#cameratrackcomponent). Together with a video drawn as the background of the 3D view ([video.md](video.md#97-the-film-as-the-background-of-the-3d-view)), they make a film played behind a 3D scene with the camera following its pictures.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `PlayCameraTrack` | `entity` | yes | Name of a world entity that has a `CameraTrackComponent`. A string that is not blank. |
| `PlayCameraTrack` | `track` | no | A `.cameratrack` of the catalogue, by name or by GUID, that the camera plays for this play instead of its own track (ADR-0353). Left out when not given. |
| `PlayCameraTrack` | `follow` | no | An entity to follow (ADR-0347): its name, or `$role`. The camera is then placed relative to it (see below). Left out when not given. |
| `PlayCameraTrack` | `bone` | no | A bone of the entity that `follow` names, found as `PlayClip` finds its mesh (ADR-0317). Needs `follow`. Left out when not given. |
| `StartCameraTrack` | `entity` | yes | Same as `PlayCameraTrack.entity`. It has no `follow`. |
| `StartCameraTrack` | `track` | no | Same as `PlayCameraTrack.track`. |

```json
{
  "type": "Parallel",
  "actions": [
    { "type": "StartVideoSprite", "entity": "film" },
    { "type": "PlayCameraTrack", "entity": "camera" }
  ]
}
```

- **`PlayCameraTrack` waits.** It calls `Play()` and waits until the track is no longer playing: the end of the video that clocks it, or, without a clock, its own time reaching the `duration_seconds` of the track (ADR-0393). If the play stops first (stop, replacement by `ExitOnInput`, failure), it stops the track, unless a later `Play()` of the same component took the track over or the world was cleared.
- **A track chosen by the action (ADR-0353).** With `track`, the camera plays that `.cameratrack` for this play instead of the track of its `CameraTrackComponent`, so one camera plays several tracks one after the other (three `PlayCameraTrack` in a `Sequence`, each with its own `track`). The value is a catalogue name or a GUID, the rule of the component's own `track`. It is resolved when the action starts: the catalogue, then the asset type (`cameratrack`), then a synchronous load shared by the asset cache. A failure makes the action fail, with a message that begins with the action name and gives the value. The track is held by the component for this play and given back at the next `Play`, at `Stop`, at `Detach` and at `Dispose`: a `Play` without `track` plays the track of the component again, and a track that ends by itself stays held until one of those. The own track of the component is optional: a `CameraTrackComponent` with a blank `track` plays only by a `track` key, and a play with no track at all fails with a message. The key is saved only when given; a value that is not a text is a format error named by its key (the validator does not read the catalogue). An engine without the key plays the track of the component. In the editor the `track` row of both actions is a list of the `.cameratrack` of the catalogue. `StartCameraTrack` with `track` leaves the given track on the component after the cutscene, given back by the same events.
- **On a director on a game-driven clock (ADR-0352).** `PlayCameraTrack` is played by the director at its steps (P1 to P7 in "Game-driven clock"): the camera is posed at each step, after the model of that step, and the key shown at step k is the last key whose time is at or before k / rate (within 10⁻⁶ step), so the key k of a track keyed at the rate of the director. `StartCameraTrack` is refused there, and a track with a video `clock` fails at the start.
- **A track that follows an entity or a bone (ADR-0347).** With `follow`, the position of each key becomes an **offset, in world axes**, added to the current world position of the followed entity (its root), or of its `bone` (the origin of the joint in the current pose of its skinned mesh). The orientation, the field of view and the depth range of the key are not changed, and the offset is not turned with the entity. Without `follow` the track plays exactly as before. The track is sampled as before (`step`, `linear`, `hermite`); only the position is shifted. The offset is added again at each update of the camera, so a `step` track, or a track on the clock of a video, follows its source between two pictures.
  - **Resolution.** `follow` is resolved when the action starts (a name, or `$role`, ADR-0302). The play ends `Failed`, with a message that begins with `PlayCameraTrack` and names the entity and the bone, when the entity is not in the world, is the camera of the track itself (its position would drift with each pose), has no root component, has no usable bone (no skinned mesh, no pose, or no such bone: the same three failures as `PlaySound`), or its position cannot be read at the start. The track does not start then.
  - **End of the follow.** If the entity leaves the world during the play, or the bone can no longer be read (the mesh lost its pose or changed skeleton), the follow ends without failing the track: the camera keeps the last offset it added, the track goes on, and one warning is logged with the entity, the bone and the track (never one per frame).
  - **Validation.** `bone` without `follow` is refused (`PlayCameraTrack.bone needs follow.`); `follow` or `bone` that is not a non-empty string is a format error named by its key; a `$role` that is not declared is refused like the one of `entity`.
  - **Roles.** `follow` counts as a use of a role, like `entity` and `toward`: in the editor a rename rewrites it with the others in one history entry and a removal is refused while it uses the role.
  - **Rendered with render interpolation (ADR-0350, ADR-0369).** Logic reads the exact logic pose of the bone. Attach the
    mesh root and the camera root to the same `RenderInterpolationClock`; the director attaches the models it poses, not
    the camera. The owner commits after all the writes of the step, including the camera: after `World.Update` for a
    track updated by the world, or after each `Step()` for a director that poses it. A commit before those writes
    captures a follower one step late. Choose synchronous skinned pose capture if the owner finalizes the pose before
    each commit, including when several steps run without drawing.
  - **Optional render-time follow (ADR-0369).** Enable `SampleCameraTrackAtRenderTime` on the perspective camera to
    draw a non-video track from the presented time and add its world-axis offset to the drawn root or joint. This
    does not change the logic pose, step count, events or audio follow. A new play cuts to its incoming pose and optics;
    a `CameraShot` takeover removes the old track without evaluating the shot again in `Draw`. See
    [render-interpolation.md](render-interpolation.md) and [the driven camera demo](demos-check-notes.md#cutscene-driven-camera-demo).
  - **Older engines.** The loader does not check unknown keys: an engine without `follow` and `bone` ignores them and plays the track without following.
- **`StartCameraTrack` does not wait.** It calls `Play()` and ends in the same update, like `StartVideoSprite`: nothing of the cut-scene stays with the track, which runs to its end whatever happens to the cut-scene. In an endless `Repeat`, add a `Wait` to the lap.
- **Order in a `Parallel`.** The coroutines of both children start in the same update, before the entities are updated. The camera is posed at `Play()` for the picture the clock shows and again in the update that changes the picture, so the first picture drawn has the pose of its key, whatever the order of the children.
- **Restart.** Another play of the same entity restarts the track and poses the camera for the picture the clock then shows.
- **Failures.** The play ends `Failed`, with a message that begins with the action name and names the entity, when the entity is not in the world, has no `CameraTrackComponent`, or its component is not initialised in a world. A clock or a camera that cannot be found is logged once by the component; the track then does not play and the action ends at once. The validator refuses a missing or blank `entity`.
- **No schema change.** These actions did not change `schema_version` (the version 2 of ADR-0392 is about durations); an engine without these actions reads them as unknown types and the validator refuses the cut-scene.
- **In the editor.** Category `Camera` of the add list; the summary shows the type and the entity, then `plays <track>` when `track` is given and `follows entity` or `follows entity:bone` when `follow` is given; the `entity`, `track` (a list of the `.cameratrack` of the catalogue), `follow` (an entity field, like `toward`) and `bone` fields are edited in the Inspector. On the timeline, `PlayCameraTrack` is a bar on the row of its entity, measured by a play (1 s estimated until then), and `StartCameraTrack` a marker on the same row ([cutscene-editor.md](../editor/cutscene-editor.md)). The keys of a track are not edited in the editor.
- **Limits.** The preview of the editor replays by steps of 1/60 s without sound and draws with its own 2D camera: the pose of the track is not seen there.

## CameraShake (ADR-0417)

`CameraShake` shakes the picture of the camera of a named entity ([ADR-0417](../decisions/0417-camera-shakes-offset-the-view.md)). It offsets the view and never the transform, so it goes on top of a track, a `CameraShot` that follows an entity, or the pose the game gives; the position and the target the next shot starts from never hold it. The law and what follows the shaken picture are in [cameras-and-views.md](cameras-and-views.md#camera-shakes-adr-0417).

```json
{ "type": "CameraShake", "entity": "$camera", "seconds": 0.8,
  "position_amplitude": { "x": 0, "y": 0.3, "z": 0 }, "rotation_amplitude_degrees": { "x": 0, "y": 0, "z": 1.5 },
  "frequency": 12, "half_life_seconds": 0.2, "fade_out_seconds": 0.1, "wait": false }
```

| Field | Meaning | Default |
|---|---|---|
| `entity` | the entity of a perspective camera, a name or a `$role` | required |
| `seconds` | how long the shake lasts, above 0 | required |
| `position_amplitude` | the largest offset on the right, up and back axes of the camera, in metres | 0 |
| `rotation_amplitude_degrees` | the largest pitch, yaw and roll, in degrees | 0 |
| `frequency` | cycles per second, above 0 | required |
| `waveform` | `noise` or `sine` | `noise` |
| `seed` | an integer that chooses the noise | 0 |
| `fade_in_seconds` | the strength goes up over that time | 0 |
| `half_life_seconds` | the strength is halved every that many seconds | none |
| `fade_out_seconds` | the strength goes down to 0 over the last seconds | 0 |
| `wait` | `true`: the sequence waits for the end of the shake; `false`: it goes on at once and the shake lasts | `true` |

- **Validation.** One amplitude at least is above 0 on an axis, none is negative, and the fades fit together in `seconds`. An entity without a `PerspectiveCameraComponent` fails the play.
- **Clock.** The shake is at the instant of the step the play poses. On a director drawn on a render clock the offset is drawn between its two last steps, like the camera; a held clock holds it. A cut of the camera does not touch it.
- **Frequency and steps.** On a game-driven clock the waveform is read at the steps. Near or above the rate of the steps the picture jumps from one step to the next, which is what a hard shake wants; use `noise` there, since a `sine` of exactly half the rate, or of the rate, is 0 at every step.
- **Several shakes add up.** Every end of the play removes its shakes: at once when it is stopped, replaced or fails; when it completes on a render clock, the way back to the still view is drawn over the last step.
- **Demo.** `CameraShakeDemo` ([demos-check-notes.md](demos-check-notes.md#camera-shake)).

## SetTextureFlipbook (ADR-0648)

```json
{ "type": "SetTextureFlipbook", "entity": "$actor", "texture": "Face", "image": "closed" }
{ "type": "SetTextureFlipbook", "entity": "$actor", "texture": "Face", "play": true }
```

`entity` is a name or a `$role`, resolved when the action starts; the mesh is the one `PlayClip` would use. `texture` names the flipbook. `image` holds that named image over the sequence; `play: true` removes it and lets the sequence play again. The action is instantaneous. The image **stays after the play**, whether it completes or is stopped: an expression is a state of the character, write the release in the cutscene when it must end. The play fails when the entity has no skinned mesh, when no flipbook has the texture or when the image is unknown. With a render clock, the change is drawn with its step. See [skinned-mesh-animation.md](skinned-mesh-animation.md#named-and-held-images).

## SetParticleParameter (ADR-0657)

```json
{ "type": "SetParticleParameter", "entity": "$torch", "parameter": "density", "value": 2.5, "duration": 1.5, "wait": false }
```

It takes a number [parameter](particles.md#parameters) of the particle component of an entity from its value when the action starts to `value`, linearly over `duration` seconds of the play (`duration` 0 or absent: at once). `wait` is true when absent. `entity` is a name or a `$role` and must have exactly one `ParticleSystemComponent`; the play fails otherwise, and when the effect has no number parameter of that name. A parameter renamed in the effect is therefore only reported when the action is played, not by the validator. Vectors and colours cannot be changed by a cutscene.

- A later `SetParticleParameter` on the same parameter of the same component takes over: the earlier change stops where it is.
- However the play ends (completed, stopped to skip it, failed, replaced), a change that has started takes its final value at once. An action not reached yet is not applied.
- The value stays after the play.

## CameraShot (ADR-0355)

`CameraShot` poses the eye (the camera position) and the focus (the point looked at) of the camera of a named entity, the way the virtual cameras of modern engines do. A point is anchored to a fixed position, an entity, a bone or the centre of several entities, with an offset, and reaches its new value through a transition law. The shot stays live after its transition: the camera follows its anchors until another shot, a camera track or the end of the play. The decision is [ADR-0355](../decisions/0355-cutscenes-drive-virtual-camera-shots.md). `.cameratrack` files and `PlayCameraTrack` do not change.

```json
{ "type": "CameraShot", "entity": "camera",
  "eye":   { "target": "$hero", "bone": "Head", "offset": { "x": 0.8, "y": 1.5, "z": 3.2 }, "follow": false,
             "blend": { "curve": "ease", "seconds": 2.0 } },
  "focus": { "target": "$hero", "bone": "Head", "blend": { "curve": "ease", "seconds": 2.0 } } }
```

| Field | Meaning |
|---|---|
| `entity` | Required. The camera entity, by name or `$role`. It has no parent and carries a `PerspectiveCameraComponent` (as for camera tracks). |
| `eye`, `focus` | Points. At least one is required; a point that is absent keeps its live value, so two sequences in a `Parallel` can move the eye and the focus at different rhythms. |
| `wait` | Default true: the action ends when the transitions are done (timed laws last their `seconds`; a damped law lasts until it is within its `tolerance`). `false` ends the action at once; the shot stays live. Not written when true. |

A point has exactly one source (`position`, `target`, `targets`, or for the eye `relative_to`, below) and optional adjustments:

| Key | Meaning |
|---|---|
| `position` | A fixed position `{x,y,z}` in world coordinates. |
| `target` | An entity, by name or `$role`; its root position is read. Optional `bone` reads the origin of that joint instead (same lookup and failures as `PlaySound` and `PlayCameraTrack.follow`; `bone` needs `target`). |
| `targets` | A list of entities; the point is the mean of their root positions. |
| `offset` | `{x,y,z}` added to the source, in world axes (not turned with the entity). |
| `follow` | Default true: the source is read at every step. `false` reads it once when the shot starts. Not written when true. A point that follows an entity for some steps and is then frozen is two shots: a followed one, then a read-once one on the same anchor (or one shot with `orbit.hold_at_end`, below). |
| `offset_scale` | Three play parameter names that multiply the offset axis by axis. |
| `offset_turn_degrees` | One play parameter name: degrees that turn the (scaled) offset about the world up axis. |
| `offset_add` | Three play parameter names whose values are added to the offset last. |
| `blend` | The transition: `curve`, `seconds`, `half_life_seconds`, `tolerance`. |

The three `offset_*` keys read [play parameters](#play-parameters) and apply in that order: scale, turn, add. The game computes them for the entities it binds to the roles. A parameter that is not supplied makes the play `Invalid` before anything starts, with a message that names the parameter and the cutscene.

**Transitions.** `curve` is one of:

- `cut` (default): the new value at once.
- `linear`: straight line over `seconds`.
- `ease`: half cosine, `0.5 - 0.5*cos(pi*t)`, slow at both ends, over `seconds`.
- `damp`: the gap to the (possibly moving) target is multiplied by `0.5^(dt / half_life_seconds)` at each step, so `half_life_seconds` is the time to halve it; the exact target is posed once the gap is under `tolerance` (default 0.001 unit). On a game-driven clock, a half-life of one step halves the gap exactly at each step. `half_life_seconds` must be above zero.

A transition goes from the live value of the point to its new value; a followed target that moves is chased by every law. Only non-default keys are written, so a file is saved back as it was read.

**Starting point.** The eye starts from the camera position. The focus starts from the last target posed on that camera, kept by `PerspectiveCameraComponent.KeptTarget` (see [perspective-camera-component.md](perspective-camera-component.md)), so a shot of a new play continues the target of the previous play. Without a kept target the focus starts from a point in front of the camera, at the distance of the new target. A shot that replaces a live shot starts from the live values, without repeating a step.

**Scenery in the way.** The focus is kept as `KeptTarget`, the aimed point of the camera occluders: scenery marked with a `CameraOccluderComponent` that stands between the eye and the focus, or that the near plane cuts, gives way in the views of that camera, hidden or faded ([camera-occluders.md](camera-occluders.md), ADR-0394).

**Orientation.** The camera looks from the eye to the focus with the world up (`ResolveUp(world)`), no roll; the field of view is unchanged. A focus at the eye or straight above or below it keeps the previous orientation and logs a single warning for the shot.

**When it is posed.** Like camera tracks: on a director on a game-driven clock, in `Step()` after the coroutines (so the pose of step k uses the bones of step k); under the director of the world, at the end of `World.Update`. The render interpolation restarts at a cut. A shot allocates nothing when it is posed. At the end of a play the camera keeps its last pose and last target; the last shot is posed one more time at that end, so a play chained by `Ended` does not lose it.

**Clip anchors at whole steps (ADR-0360).** Create the director that plays the clip with `world.RuntimeSystems.CreateCutsceneDirector(15, sampleClipAnchorPoses: true)`. Its `PlayClip` samples a separate bone pose at `start + step / rate * speed`, without seeking or changing playback. A `CameraShot` reads it for both the first bone anchor and a followed anchor; all other bone consumers keep reading `CurrentModelPose`. The existing overloads leave sampling off. Sampling does not require a render clock and does not change rendering. When clip and shot use different directors, advance the clip producer first.

The sample uses the clip's loop period, stays just below the duration until the end step, then takes the exact duration. It remains available when the director stops or is released while that clip stays frozen. A different animation, model, seek, resume, advance, or incompatible pose invalidates it. A later compatible driven step may sample again. Without a usable sample, including during a fade, graph, active animation layer, bone constraint, foot lock or `RootMotionMode.Apply`, the shot reads `CurrentModelPose`. In `Apply`, the entity's world position is not sampled at the anchor time. `CutsceneCameraShotDemo` alternates the option at each restart and displays the camera focus and current hand.

**Tracks.** A shot stops a camera track that plays on the same camera, and a `Play` of a track on that camera ends the live shot.

**Failures.** The play ends `Failed`, with a message that begins with `CameraShot:`, when the entity is missing, has no `PerspectiveCameraComponent` or has a parent, or when an anchor entity is missing, is the camera itself, has no root component or has no usable bone. A source that is lost while following (entity removed, bone no longer readable) keeps the last value of the point, with one warning. The validator refuses a missing `entity`, no `eye` and no `focus`, a point without exactly one of `position`, `target`, `targets` and `relative_to`, `bone` without `target`, `relative_to` on the focus, `anchor_height: false` with `position`, a negative `seconds` or `orbit.seconds`, a `damp` without a positive `half_life_seconds`, empty parameter names, values that are not finite, and an undeclared `$role`. Format errors (a value of the wrong type) are named by their key, for example `eye.follow` or `eye.orbit.degrees`.

**Eye relative to the focus and orbit (ADR-0387).** Three additive keys of a point, written only when they differ from their default:

| Key | Meaning |
|---|---|
| `relative_to` | `"focus"`: the source of the eye is the current focus of the same camera, read at the same pass after the focus is posed: the focus of the live shot once posed, else the target kept by the camera. Exclusive of `position`, `target` and `targets`; refused with `bone` (`eye.bone needs target`) and on the focus. |
| `anchor_height` | Default true. `false` removes the component along the world up axis (`ResolveUp`) from the anchor read, so that the offset and the orbit give a height of the world: x and z follow the anchor, the height does not. Refused with `position`. |
| `orbit` | `degrees`, `radius`, `height` (at the start of the shot), their rates `degrees_per_second`, `radius_per_second`, `height_per_second`, a duration `seconds` (zero or more) and `hold_at_end` (default false); an absent key is 0. At the time `u = min(t, d)` of the shot, the point is offset by `radius * turn(up, angle) * ref + height * up` around its current anchor, on top of `offset`. 0 degrees is the +Z side (the projection of +Z on the plane perpendicular to the up axis, +X when it is null), positive by the right-hand rule about the up axis, like `offset_turn_degrees`: with Y up the orbit offset is `(r sin a, h, r cos a)`. `d` is `seconds` rounded to whole steps by the rule of the transitions on a game-driven clock (0.11 s at 30 steps per second ends on step 4, at `degrees + degrees_per_second * 4/30`), and `seconds` under the director of the world. After `d` the orbit offset keeps its last value. |
| `orbit.hold_at_end` | `true`: the anchor is read a last time at the pass where the orbit ends, then no more; the point stops where it is (a `cut` point at once, a timed or damped point when its transition ends) while the anchor goes on moving. Without `seconds`, the point is frozen at its first pose. |

```json
{ "type": "CameraShot", "entity": "camera",
  "focus": { "target": "$hero", "bone": "Hand", "blend": { "curve": "linear", "seconds": 2.0 } },
  "eye":   { "relative_to": "focus", "anchor_height": false,
             "orbit": { "degrees": 0, "radius": 4, "height": 1.5, "degrees_per_second": 90,
                        "radius_per_second": -1, "height_per_second": 0.5, "seconds": 2, "hold_at_end": true } } }
```

**Pose order.** The focus is posed before the eye at every pass, so a relative eye turns around the focus of the same pass, transition included. When a shot replaces a relative eye, the old eye is advanced around the focus of the start pass (the old focus, which the new focus starts from), so the new eye starts from it without a step. Shots without a relative eye are unchanged. `wait: true` waits for the longest of the `linear` and `ease` transitions and of the orbits, then for the `damp` laws. A relative eye with no focus in its action, no live focus of the same play and no kept target fails the play: `CameraShot: the eye is relative to the focus, but camera 'X' has no focus.` A focus whose source is lost keeps its last value with one warning, and the relative eye stays still with it.

Limits: only the eye can be relative (no cycle between the points); the play parameters (`offset_*`) turn `offset`, not the orbit; the rates are constant (no curve per axis, no pitch, no sphere or rings of orbits); the angle is in world axes, not in a frame bound to the target; the centre is the focus of the live shot of the same camera in the same director (a focus posed by another director is seen only through the kept target, one pass late). An older engine refuses an eye that has only `relative_to`, and ignores `anchor_height` and `orbit` next to another source.

**In the editor.** Category `Camera`; the Inspector has one row per key (`eye.target`, `eye.bone`, `eye.relative_to`, `eye.offset`, `eye.anchor_height`, `eye.orbit.degrees`, ..., `eye.orbit.hold_at_end`, `eye.blend.curve`, ..., `focus.*`, `wait`); the focus has no `relative_to` row. A row creates its point when written, and a point set back to its defaults is removed, which is how the eye or the focus is deleted. The summary shows a relative eye as `eye around focus` and an orbit as `orbit 30° 90°/s 2 s`. Renaming or removing a role covers `target` and `targets`.

**Limits.**

- A direct write of the camera orientation by the game (`LocalOrientation`, or any code that turns the camera without `SetPositionAndTarget`) does not clear the kept target: the next shot starts its focus from the old target, not from where the camera now looks. Aim the camera with `SetPositionAndTarget` or play a camera track to reset it.
- No animated field of view or roll, no priority mixer of several virtual cameras, no camera collision. The orbit (ADR-0387) has constant rates and no pitch.
- The centre of `targets` is the mean of the roots, not a bounding box.
- The offset is in world axes; it follows the rotation of an entity only through the play parameters.
- Demo: `CutsceneCameraShotDemo` (cut, ease, a followed bone, a damped return to rest, then an eye relative to the focus that orbits it at a height of the world while the focus slides to a moving hand, and holds at the end of the orbit; on a clock the demo advances at 5 steps per second). Tests: `CameraShotBlendTests`, `CameraShotSerializationTests`, `CameraShotCutsceneActionTests` and `CameraShotEditorTests`.

---

## PlayEffect and live visual effects (ADR-0351)

`PlayEffect` plays a `.vfx` visual effect (elements: `mesh`, `particles`, `bound_meshes`; the asset, its tracks and its time laws are in [visual-effects.md](visual-effects.md), the decision in ADR-0351) from a cutscene. The anchor of the action (`entity` or `$role`, an optional `bone`, an `offset`, `follow`) is the anchor of the elements of the effect that have none of their own; without an `entity` the `offset` is a position of the world. `follow: true` reads the anchor at every step, `false` reads it once when the element starts. The play parameters of the cutscene are given to the effect: a parameter the effect declares and the play does not supply takes its default, and the parameter `seed` sets the seed of the random draws (the seed of an element is the seed of the effect plus its index).

```json
{ "type": "PlayEffect", "effect": "00000000-0000-0000-0000-000000000000", "entity": "$caster", "bone": "Hand", "offset": { "x": 0, "y": 0.5, "z": 0 }, "wait": true }
```

- **Clock.** On a game-driven clock an effect counts whole steps: it shows its step 0 when it starts, and each `Step()` shows the next one; an effect started during a `Step()` shows its step 0 after that step and its step 1 after the next one. Time is `step / rate`, an element lives from `start` inclusive to `end` exclusive, and the effect from 0 inclusive to its duration exclusive. Without a step clock the effect follows the time of the world, after the world update.
- **`wait`.** With `wait: true` the action ends on the step where a `Wait` of the duration of the effect would end; with `false` it ends at once and the effect goes on.
- **Ownership.** An effect started by the action belongs to the play: it stops when the play ends or is stopped. `CutsceneDirector.PlayEffect(asset, anchor, roles, parameters)` starts an effect that no play owns: it advances at every `Step()` even when the director plays nothing, survives a new `Play()` and the end of the play, and ends at its duration, by `StopEffect(id)` or by `StopEffects()`. It returns 0 and keeps the reason in `LastEffectFailure` when it cannot start.
- **Ending.** A stop destroys the entities of the `mesh` and `particles` elements and gives back the properties a `bound_meshes` element changed, except for an element marked `keep_at_end`.
- **Failures.** The play ends `Failed`, with a message that begins with `PlayEffect:`, when the effect cannot be loaded or is not valid, when an entity or a bone is missing, when an element has no anchor and the action gives none, or when a `bound_meshes` target has no skinned mesh. The validator refuses a missing `effect`, a `bone` without `entity` and an undeclared `$role`. A `bound_meshes` element does not take a `color` track: a skinned mesh has the base tint (`tint_color`, `tint_amount`), not a colour multiplier.
- Code: `CasaEngine/Framework/Effects/VisualEffectRuntime.cs`, `PlayEffectCutsceneActionData`. Tests: `VisualEffectRuntimeTests`, `PlayEffectSerializationTests`.

## Editor

Cutscenes are opened, edited (action tree, typed properties, timeline, preview in an isolated world), saved and previewed in the editor: see [../editor/cutscene-editor.md](../editor/cutscene-editor.md). The editor services are in `CasaEngine.EditorServices/Cutscenes/` (`CutsceneActionCatalog`, `CutsceneEditSession`, `CutsceneTimelineProjection`, `CutscenePreviewEffectHost`, ...) and the panels in `CasaEngine.Editor/Controls/Cutscene*Panel.cs`. The editor adds, renames and removes the roles of a cutscene and edits the `Event` and `WaitSignal` actions; its preview can send the signals a cutscene waits for; its preview binds the roles and the play parameters of the first `CutsceneBindingComponent` of the preview world that names the cutscene (`CutscenePreviewBindings.Resolve`, [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md)). Without such a binding it plays with no roles, so an unbound role or a missing parameter leaves the play `Invalid`; an entity name that the preview world lacks also leaves it `Invalid`, with an error. The entity gestures have catalogue entries, typed properties and declared durations in the editor (see the editor page).

## Limits

Defects of the [review of the cutscenes system](../audits/retrodoc-review-cutscenes.md) that touch what this page describes:

- **A `FadeScreen` with an unknown `blend_mode` loads as `Additive` (D1).** `CutsceneAssetJsonSerializer.ParseBlendMode` falls back to `SpriteBlendMode.Additive` and keeps no format error, unlike the other enumerations read by `ReadEnum`; no message is given.
- **A malformed value in the first actions fails the load of the whole asset (D2).** `Wait`, `MoveTo`, `NavigateTo`, `StopMusic`, `FadeMusic` and `FadeScreen`, plus `sound_asset_id`, `volume` and `bus_name` of `PlaySound` and `sound_asset_id`, `fade_in_seconds` and `crossfade` of `PlayMusic`, read their fields with `JsonHelper` (`GetSingle`, `GetByte`, `GetGuid`, `GetVector3`), which keep no format error: a bad value throws out of `CutsceneAsset.Load`, `CutsceneAssetLoader` logs it with the file name and returns null, and the validator never sees the asset. The format errors kept by key (and shown by the validator) exist for the fields added since.
- **An unknown action type is rewritten with its `type` only (D10).** `CutsceneAssetJsonWriter.SaveAction` writes nothing else for an `UnknownCutsceneActionData`. The editor refuses to save such a tree (`CutsceneSaveGuard`).
- **`FadeMusic` advances with the scaled delta (D7).** A time scale of 0 stops the fade; the comment of `FadeMusicBusInstruction` says it uses the real delta.
- **Version messages (D3, fixed).** A `version` above 2 is refused as "newer than supported"; a `version` of 0 or less is refused as invalid ("the first version is 1"). `schema_version` is written, and read only when `version` is absent (ADR-0392).
- **Silent tolerances (D4).** An element of `actions` that is not an object is dropped at load, and a `root_action` that is not an object reads as absent.
- **Allocations (D5).** A `Repeat` allocates a stack for each child of each lap and a `Parallel` allocates a list and a name per branch each time it starts.
- **A missing sound or a world without a game does not fail a play (D8).** `PlaySound` and `PlayMusic` log a sound asset that cannot be loaded and go on; without a game or an audio service they do nothing and log nothing.

Other limits:

- No `CompleteImmediately`: `Stop` cancels the play and applies no final state. At the end of a play the director cancels only what it owns (coroutines, character motions, navigation agents, the input watch).
- `MoveTo` and `NavigateTo` find the entity by exact name; `NavigateTo` needs the navigation map to be set by the scene.
- The state of sprite motion, sprite tint and `StartVideoSprite` lives on the component and outlives the play (see the limits above).
- **Not re-verified one by one in this pass.** The cutscene tests pass as a whole, and the director, the factory switch, the serializer entry points and the validator were read again. The frame counts marked "measured" and the sprite, video, camera-track and entity-gesture timings were not compared line by line with the code or with their tests; `manual check missing` stands for them. The statements of the "Editor" section were read against `CutsceneRoleEditing`, `CutsceneActionPropertyEditor`, `CutsceneActionCatalog` and `CutscenePreviewSession`; the editor statements of the camera-track part were read against `CutsceneActionCatalog` (category `Camera`), `CutsceneTimelineProjection` (measured bar for `PlayCameraTrack`, marker for `StartCameraTrack`) and `CutscenePreviewTransport.StepSeconds`.

## Samples and tests

- Demos: `CutsceneMoveToDemo` (`Content/Cutscenes/move_to_direct.cutscene`), `CutsceneNavigateToDemo` (`Content/Cutscenes/navigate_to_grid.cutscene`) and `CutsceneRolesDemo` (an asset built in code: one role, two cubes, two extra directors, an `Event` that flashes the cube, then an `Event` that asks and a `WaitSignal` that the demo releases with `Signal`) and `CutsceneGesturesDemo` (an asset built in code: two roles, a play parameter and the entity gestures, played on two pairs of skinned actors by the world's director and an extra one, with a reaction clip played by the demo on the `hit` event) and `CutsceneManualClockDemo` (the same attack on a director at 15 steps per second that the demo advances, with the step of each event), registered under the Cutscenes theme of `DemosGame`; `EffectAssetDemo` plays three visual effects with `CutsceneDirector.PlayEffect` on a director at 15 steps per second (see [visual-effects.md](visual-effects.md)).
- Sample projects with a README: `Projects/SpriteCutsceneSample`, `Projects/SpriteDrawOrderSample`, `Projects/TimedScreenSample`, `Projects/VideoSpriteSample`, `Projects/VideoSpriteExitSample`, `Projects/VideoSample`.
- Tests: `CasaEngine.Tests/Cutscenes/` (director, serializer, each action family, effect host, notifications, `Ended` handler exceptions, sample data) and `CasaEngine.Tests/EditorServices/Cutscenes/`.
