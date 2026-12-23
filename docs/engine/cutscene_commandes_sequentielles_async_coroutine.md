# Système de séquences scriptées avec commandes séquentielles async/coroutine

> **Status:** Partial
> **Verified against:** `773dafcc7`
> **Summary:** Data-driven cutscenes: a typed action tree in a `.cutscene` asset, validated, then played by `CutsceneDirector` on the world coroutine manager. Lists the 34 actions, their JSON, roles that bind one asset to different entities, demo worlds that bind them for the editor preview, play parameters, the `Event` action, the `WaitSignal` action that the game releases, the entity gestures (clip, turn, approach, step, return to the start pose, sound at an entity), the timed path `FollowPath` with events on its points, extra directors, directors on a game-driven clock, failures, events and limits.
> **Code:** `CasaEngine/Framework/Scene/World/DemoWorldFlag.cs`, `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs`, `CasaEngine/Framework/Cutscenes/` (`CutsceneDirector`, `CutsceneAsset`, `CutsceneActionData`, `CutsceneValidator`, `CutsceneRoles`, `CutscenePlayParameters`, `EventCutsceneActionData`, `WaitSignalCutsceneActionData`, `PlayClipCutsceneActionData`, `FaceEntityCutsceneActionData`, `MoveRelativeCutsceneActionData`, `MoveByCutsceneActionData`, `RestoreTransformCutsceneActionData`, `FollowPathCutsceneActionData`, `FollowPathPoint`), `CutsceneAssetJsonSerializer`, `WorldRuntimeSystems`, `World`

Not built, kept as design: a command-object model, gameplay commands (dialogue, camera, input lock, animation, quests), async/await runner, skip with `CompleteImmediately`, state restoration, a stable entity binding, a C# script builder. They are in [cutscene_commandes_sequentielles_async_coroutine-design-notes.md](cutscene_commandes_sequentielles_async_coroutine-design-notes.md). Decisions: [ADR-0020](../decisions/0020-cutscenes-v1-on-the-world-coroutine-manager.md) and the later cutscene ADRs quoted below, the entity gestures in [ADR-0303](../decisions/0303-cutscenes-drive-entity-gestures.md), the game-driven clock in [ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md), its parallel branches in [ADR-0306](../decisions/0306-parallel-branches-start-on-the-step-of-a-game-driven-clock.md), the start time of a clip in [ADR-0305](../decisions/0305-cutscene-clips-may-start-at-a-given-time.md), the timed path in [ADR-0355](../decisions/0355-a-cutscene-can-move-an-entity-along-a-timed-path.md). The editor is described in [../editor/cutscene-editor.md](../editor/cutscene-editor.md).

## Architecture

```text
CutsceneAsset (.cutscene)  ->  World.CutsceneDirector  ->  World.CoroutineManager  ->  one coroutine per action
```

- `CutsceneDirector` is a facade owned by the world (`WorldRuntimeSystems.CutsceneDirector`, also `World.CutsceneDirector`). It has no `Update` of its own: the world coroutine manager advances the play (see [coroutines_specifications.md](coroutines_specifications.md)).
- `WorldRuntimeSystems.Update` runs, in this order: `CoroutineManager.Update`, `CutsceneDirector.AdvancePlayClock`, `CharacterMotion.Update`. `WorldRuntimeSystems.Clear` (called by `World.Clear`) stops the director.
- Gameplay systems that do not exist in the engine (`InputManager`, `DialogueSystem`, `CameraManager`, `QuestSystem`, `Animator`) are not addressed by any action.
- A world can start a cutscene when it loads: key `startup_cutscene_asset_id` of the `.world` (`World.StartupCutsceneAssetId`, read by `World.Load`, played by `StartStartupCutscene` through `AssetContentManager.LoadCopy<CutsceneAsset>`). Absent means none. An invalid startup cutscene is not played and the validation messages are logged. See [ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md) and [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene).
- A world can be a demo world: key `"demo_world": true` of the `.world`, written only when true (`World.IsDemoWorld`, `DemoWorldFlag`). The game refuses to load it; the editor opens, saves and plays it. Its entities may carry a `CutsceneBindingComponent` that binds the roles and play parameters of one cutscene for the editor preview. See "Demo worlds and bound previews" below and [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md).

## Asset and format

`CutsceneAsset` derives from `ObjectBase` and has `Version` (default `CutsceneAsset.CurrentVersion` = 1), `RootAction` and `Roles` (an ordered list of names). It is a catalogued asset: extension `.cutscene` (`Constants.FileNameExtensions.Cutscene`), loaded by `CutsceneAssetLoader` registered in `AssetLoaderRegistry`. `asset_type` `cutscene` can be inferred from the extension. `CutsceneAsset.Validate()` calls `CutsceneValidator`.

`CutsceneAssetJsonSerializer` writes `id`, `name`, `type` (`CutsceneAsset`), `version`, `schema_version`, `roles` (only when the asset declares a role, see "Roles") and `root_action`; every action is an object with a `type` discriminator and snake_case fields. An unrecognised `type` loads as `UnknownCutsceneActionData`, which the validator refuses, so an engine without an action type rejects the cutscene instead of playing it wrongly.

```json
{
    "id": "00000000-0000-0000-0000-000000000000",
    "name": "IntroWait",
    "type": "CutsceneAsset",
    "version": 1,
    "schema_version": 1,
    "root_action": {
        "type": "Sequence",
        "actions": [
            { "type": "Wait", "seconds": 0.5 },
            { "type": "Parallel", "actions": [
                { "type": "Wait", "seconds": 1.0 },
                { "type": "Wait", "seconds": 0.25 } ] }
        ]
    }
}
```

## Actions

Names are in `CutsceneActionTypes`; each has a `<Name>CutsceneActionData` class. "Waits" says whether the next action of a `Sequence` runs only after the action has finished its duration.

| Action | JSON fields | Waits | Behaviour |
|---|---|---|---|
| `Wait` | `seconds` | yes | `WaitForSeconds` (scaled game time); nothing if `seconds` is 0 or less; the validator refuses a negative value |
| `WaitFrames` | `frames` (integer, required) | yes | deprecated ([ADR-0341](../decisions/0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md), a validation warning; use `Wait`): `WaitForFrames`, counts updates, ignores elapsed time and time scale; 0 ends at once; negative refused |
| `WaitSignal` | `name` (required), `timeout_seconds` (optional, above 0) | yes | waits until the game calls `CutsceneDirector.Signal(name)`, or until the delay ends; see "WaitSignal" |
| `MoveTo` | `entity`, `destination` {x,y,z}, `stopping_distance` (default 0.1), `timeout_seconds` (default 0) | yes | see "MoveTo" |
| `NavigateTo` | same four fields | yes | see "NavigateTo" |
| `Sequence` | `actions` | yes | children one after the other; an empty list is a validation warning |
| `Parallel` | `actions` | until all end | each child starts as its own coroutine (owner = the director, name `Cutscene.Parallel[i]`), the parent waits for every handle in order; an empty list ends at once, with a warning |
| `At` | `seconds`, `actions` | yes | see "At" below |
| `Repeat` | `count`, `actions` | yes | see "Repeat" below |
| `PlaySound` | `sound_asset_id`, `volume` (0..1, default 1), `bus_name` (default empty, keeps the asset bus), `entity` (optional), `bone` (optional), `follow` (false) | no | plays the `.sound` asset on the audio service, volume = asset volume times `volume`; the asset handle is acquired for the action only (ADR-0037). With `entity`, the sound starts at the position of that entity, or of its `bone`, and moves with it with `follow`: see "Entity gestures" |
| `PlayMusic` | `sound_asset_id`, `fade_in_seconds`, `crossfade` (default true) | no | streams the track; with `crossfade` the previous tracks fade out over `fade_in_seconds` |
| `StopMusic` | `fade_out_seconds` | no | `Music.StopAll(fade)` |
| `FadeMusic` | `target_volume` (0..1), `duration_seconds` | yes | ramps the Music bus volume; a duration of 0 applies the target at once |
| `FadeScreen` | `r`, `g`, `b`, `duration_seconds`, `blend_mode`; explicit form: `from`, `to`, `layer`, `wipe_edge`, `wipe_from`, `wipe_to`, `mask`, `mask_from`, `mask_to`, `mask_softness`, `mask_invert` | yes | colour-only form: ramps the screen effect overlay from its current colour, starting one update later; explicit form ([ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md)): ramps from `from` to `to` (alpha included) on `layer` (`BelowUI` by default), optionally as a wipe or through a mask texture ([ADR-0343](../decisions/0343-screen-fades-can-reveal-through-a-mask-texture.md)), from the update it is reached, and ends with the service's ramp; `blend_mode` defaults to `Additive` when absent or unparsable. Details in [screen-effects.md](screen-effects.md) §5.0 and §5.0.1 |
| `FadeScreenFrames` | `from`, `to` (colours), `frames`, `layer`, `blend_mode`, all required | yes | deprecated ([ADR-0341](../decisions/0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md), a validation warning; use the explicit `FadeScreen`): ramp counted in updates, from an explicit colour; frames 0 applies the target at once. Migration note in [screen-effects.md](screen-effects.md) §5.0.2 |
| `OpenScreen` | `target` (screen id or name) | no | opens a data-driven screen on the active UI view |
| `PlayVideo` | `target` (screen id or name) | yes | opens a screen with `Video` elements, waits until none plays, removes it; fails if the screen has no `Video` element |
| `Event` | `name` (required), `payload` (optional text) | no | raises `CutsceneDirector.EventRaised` at once and goes on in the same update; see "Event" |
| `PlayClip` | `entity`, `clip` (both required), `loop` (false), `wait` (`end` or `none`, default `end`), `hold` (false), `speed` (1, above 0), `fade_seconds` (0), `start_seconds` (0), `start_seconds_add` (optional parameter name) | with `wait: "end"` | plays a named clip of a skinned mesh; see "Entity gestures" |
| `FaceEntity` | `entity`, `toward` (both required), `seconds` (0), `yaw_offset_degrees` (0) | yes, `seconds` | turns an entity about the vertical axis so that its front points at another entity |
| `MoveRelative` | `entity`, `toward` (both required), `stop_distance` (0), `stop_distance_add` (optional parameter name), `seconds` (0), `keep_height` (true) | yes, `seconds` | moves an entity in a straight line toward another, up to a stop distance |
| `MoveBy` | `entity` (required), `offset` {x,y,z} (zero), `seconds` (0) | yes, `seconds` | moves an entity by an offset in its own frame |
| `RestoreTransform` | `entity` (a `$role`), `position` (true), `rotation` (true), `seconds` (0) | yes, `seconds` | returns an entity to the pose it had when the play started |
| `FollowPath` | `entity` (required), `points` (`time`, `position` {x,y,z}, optional `event` {`name`, `payload`}), `seconds` (optional, default the last time), `orient` (`None` or `Path`, optional), `yaw_offset_degrees` (optional) | yes, `seconds` | moves an entity through points reached at given times, raising the events of the points; see "FollowPath" |
| `ChangeWorld` | `target` (world file name) | no | asks the game to load another world at the next update |
| `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `Repeat`, `ExitOnInput` | see "Sprite, repeat and exit-on-input actions" | | |
| `PlayVideoSprite`, `StartVideoSprite` | `entity` | see their sections | |

`OpenScreen`, `PlayVideo`, `ChangeWorld` and `ExitOnInput` address the running game: without a running game (`World.Game` null) the play fails, and the effect host (below) can refuse them. Their details are in [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene). Under external view management (the editor) `OpenScreen` and `PlayVideo` open nothing and end at once. The colours of `FadeScreenFrames` use the array form described under "Fields".

### MoveTo

Finds the first entity of `World.Entities` whose `Name` equals `entity` exactly, requires a `CharacterControllerComponent`, and requests the move through `World.RuntimeSystems.CharacterMotion.MoveTo` with `CharacterControlMode.Cutscene`, `StoppingDistance`, `TimeoutSeconds` and the director as owner. The action waits, one frame at a time, while the motion handle is active. It fails the play when the entity is not found, has no `CharacterControllerComponent`, or when the handle has timed out (message `MoveTo action timed out for entity '<name>'.`). `Stop` cancels the motions owned by the director (`CharacterMotion.CancelOwner`). A `MoveTo` goes straight to the destination in world coordinates; it does not use pathfinding.

### NavigateTo

Same fields as `MoveTo`, but the entity is driven through the navigation stack. Preconditions, each a failure of the play when missing: the entity exists and has a `NavigationAgentComponent` whose `NavigationMap` is set (injected by the scene or the demo), a `CharacterControllerNavigationDriverComponent` and a `CharacterControllerComponent`. The action sets `StoppingDistance`, calls `NavigationAgentComponent.MoveTo(destination)` then `RequestPath()`; no path found is a failure. It then waits on an instruction that completes when the agent has reached its destination, or the agent no longer has a destination, path or pending request (state `Cancelled`), or `timeout_seconds` (when above 0) has elapsed (state `TimedOut`, the agent is cancelled). Anything but reaching the destination fails the play, with the stop reason (`Cancelled`, `Timeout`) in the debug snapshot. The active agents are cancelled when the play is stopped.

### Validation

`CutsceneValidator.Validate` returns messages with a path (`root_action.actions[2]`) and a severity (`Error`, `Warning`). It refuses: a missing `root_action`; unknown action types; a negative `Wait.seconds`, `stopping_distance` or `timeout_seconds` (`MoveTo`, `NavigateTo`), `PlayMusic.fade_in_seconds`, `StopMusic.fade_out_seconds`, `FadeMusic.duration_seconds`, `FadeScreen.duration_seconds`, `At.seconds`; `MoveTo` or `NavigateTo` without `entity`; `PlaySound` or `PlayMusic` with an empty `sound_asset_id`; `PlaySound.volume` or `FadeMusic.target_volume` outside 0..1; `PlaySound.bone` or `PlaySound.follow` without `entity`; a missing or negative `frames`; a missing `target` for `OpenScreen`, `PlayVideo`, `ChangeWorld`; and the field rules of the sprite, repeat and exit actions below. With roles (below), it also refuses an `Event` without `name`, an empty, duplicated or non-identifier role name, and an `entity` of the form `$name` whose role the asset does not declare. The rules of the entity gestures are in "Entity gestures". Empty `Sequence`, `Parallel`, `Repeat` and `At` are warnings, and so is every `WaitFrames` and `FadeScreenFrames`, deprecated by ADR-0341: the warning names the replacement in seconds, `frames / rate`, with the example of 60 updates a second.

## CutsceneDirector

Public API: `Play(CutsceneAsset)`, `Play(CutsceneAsset, IReadOnlyDictionary<string, Entity>)` (roles, below), `Play(CutsceneAsset, IReadOnlyDictionary<string, Entity>, IReadOnlyDictionary<string, float>)` (roles and play parameters, see "Entity gestures"), `Stop()`, `IsPlaying`, `Signal(name)` and `IsWaitingForSignal(name)` (see "WaitSignal"), `GetDebugSnapshot()`, events `Ended`, `ActionStarted`, `ActionEnded`, `EventRaised`, properties `PlayElapsedSeconds`, `PlayElapsedFrames`, `EffectHost`.

- **States** (`CutsceneRuntimeState`): `Idle`, `Playing`, `Completed`, `Stopped`, `Invalid`, `Failed`.
- **Play.** A null asset throws `ArgumentNullException`. It stops the play in progress, validates the asset (an invalid asset goes to `Invalid`, starts nothing and raises no `Ended`), then starts one coroutine owned by the director and named `Cutscene:<asset name>` on `World.CoroutineManager`.
- **Stop.** Stops every coroutine owned by the director, cancels the character motions it requested and the active navigation agents, goes to `Stopped` (a play that had already failed keeps `Failed`) and raises `Ended`.
- **`Ended`** (`CutsceneEndedEventArgs`: `State`, `Asset`): raised at most once per started play, with `Completed`, `Stopped` or `Failed`, including when `World.Clear` or a replacing `Play` stops it. A handler exception is logged with its context and does not interrupt the director (rethrown only when `CoroutineManager.ThrowCoroutineExceptionsInDebug` is set). A handler may call `Play`: the play it starts stands. A `Play` made by a handler during `World.Clear` does not run: the clear stops every coroutine, no `Ended` is raised for it and the director stays `Playing` with `IsPlaying` false until a later `Stop` raises `Stopped`. A failed play raises `Failed` once it has unwound, after every branch it still runs is stopped.
- **`ActionStarted` / `ActionEnded`** (`CutsceneActionNotification`: `Action`, `ElapsedSeconds`, `ElapsedFrames`): raised when the code of an action starts and ends, containers included, only while the play is neither failed, superseded nor stopped. `ActionEnded` is not raised for a failing action nor for the running actions of a stopped, failed or replaced play; for `MoveSprite` and `TintSprite` it follows `ActionStarted` at once (the effect outlasts the action). Without a subscriber nothing is done; handler exceptions are handled like those of `Ended`.
- **Play clock.** `PlayElapsedSeconds` (scaled frame delta) and `PlayElapsedFrames` are zero at each `Play` and advance after the coroutine update of every update that leaves the same play running, so the first step of a play sees 0.
- **`ICutsceneEffectHost`** (`EffectHost`): lets the caller supply `Audio` (`AudioService`) and `ScreenEffects` (`ScreenEffectService`) for the play, and `AllowGameRequest(action)`, asked before `ChangeWorld`, `OpenScreen`, `PlayVideo` and `ExitOnInput`; returning false skips the action and the play carries on. With no host the services of the world's game are used. A host with a null service plays no sound and makes fades end at once (it never falls back on the game's service). The editor preview uses it (`CutscenePreviewEffectHost`).
- **Debug snapshot** (`CutsceneDebugSnapshot`): `State`, `AssetId`, `AssetName`, `AssetFileName`, `ActiveHandle`, `ValidationMessages`, `ActiveCoroutines` (the coroutines owned by the director, from `CoroutineManager.GetActiveCoroutines`), and, for the navigation action, `ActiveActionType`, `ActiveActionEntityName`, `ActiveActionDestination`, `ActiveActionState`, `ActiveActionStopReason`, and for a `WaitSignal` the same type, state (`Waiting`, `Signalled`, `TimedOut`) and reason (`Signal`, `Timeout`) with `ActiveActionSignalName`. The editor shows it read-only (`CutsceneReadOnlyDocumentBuilder`, `CutsceneDetailsPanel`).

Entity binding: an `entity` field that does not start with `$` is an entity name: the action finds it by exact `Entity.Name` with a linear search in `World.Entities` and takes the first match, so two entities with one name are not told apart. A field of the form `$name` targets a role, which a play binds to one entity (next section). There is no binding to a camera, dialogue or input system.

## Roles (ADR-0302)

A role lets one asset be played by different entities. The asset declares role names, its actions target a role, and each play binds every role to an entity.

- **Declaration.** `CutsceneAsset.Roles`, saved as `"roles": ["attacker", "target"]` and left out when empty. A role name is not empty, is unique in the asset and is made of ASCII letters, digits, `-` and `_`.
- **Reference.** An action targets a role with `$name` in its `entity` field, for example `{ "type": "MoveTo", "entity": "$attacker", ... }`. The ten actions that had an `entity` field accept it: `MoveTo`, `NavigateTo`, `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack` and `StartCameraTrack`; so do the entity gestures (`entity`, and `toward` of `FaceEntity` and `MoveRelative`) and `PlaySound` when it has an `entity`. A name without `$` stays an entity name, so an entity whose name begins with `$` can no longer be targeted by name.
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
- **What the editor does with it.** The cutscene preview plays the cutscene with the first binding of that cutscene in the preview world (entities first, then their children, in the order of the world), each entity name resolved to the first entity of that name; see [../editor/cutscene-editor.md](../editor/cutscene-editor.md#preview).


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

- **Fields.** `name` is required (`WaitSignal.name is required.`); `timeout_seconds` is optional and, when given, above 0 (`WaitSignal.timeout_seconds must be greater than zero, but is X.`). Without it the action waits until the play ends.
- **`Signal(name)`.** Throws `ArgumentException` for a null, empty or blank name. It does nothing when no play is in progress (idle, ended, stopped, failed). Names compare ordinally. It may be called from a handler of `EventRaised`, and from any code of the game between updates.
- **Kept until consumed.** A signal is a count per name. The first `WaitSignal` of that name that waits, or that is reached later in the same play, consumes one signal: a signal sent before the action is reached lets it go on in the update it is reached, without waiting. Signals nobody consumed are forgotten when the play ends, is stopped or is replaced by another `Play`. Send a signal only when the game knows the play waits for it, or accept that an early one will release the next wait of that name.
- **When the sequence goes on.** A waiting action checks its signal at each coroutine update: a signal sent between two updates releases it at the next update of its director, and the next action runs in that update.
- **Delay.** At the end of `timeout_seconds` the action ends without a signal and the play goes on; it does not fail. The delay follows the clock of the director: scaled game time under the world's director, steps by the P2 rule on a game-driven clock (below).
- **`IsWaitingForSignal(name)`.** True while a `WaitSignal` of the play in progress waits for that name. A game can poll it instead of listening to an `Event`.
- **Game-driven clock.** `WaitSignal` is allowed: it follows the steps the game advances, and a signal sent between two `Step()` calls releases it on the next step.
- **Limits.** The director has no pause (P7): a waiting `WaitSignal` holds its own sequence only. A `Parallel` branch that does not wait, a sprite movement or tint, a camera track or a music fade started before goes on. A signal carries no value: give the answer through game state, or use several names.

The `CutsceneRolesDemo` demo raises `ask` when each cube arrives, shows `Press Enter to continue` and signals `answered` to the plays that asked when the `Cutscene.Answer` action is pressed.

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
- **End step of a duration (P2).** A `Wait`, an `At` and the four gestures (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) of `s` seconds, `s` > 0, end after `max(1, ceil(s × rate − 0.001))` steps, counted from the step on which they start. `N / rate` seconds last exactly N steps; under the world's director the float remainder of `WaitForSeconds` can end such a wait one update late (from 59 steps of 1/15 s on). A gesture ends on the same step as a `Wait` of the same duration: the one-update lag of the world's director does not exist here. `WaitFrames` counts steps.
- **Clips (P3, P5).** `PlayClip` pauses the clip, so that the world never advances it, and poses it at each step: step k after the start shows `(k + 0.5) / rate × speed`, so with keys at `j / rate`, step k shows key k. The end step (P2 applied to duration / speed) shows the duration; before it, the pose stays just under the duration. `wait: "end"` ends on that step. With `wait: "none"` the director keeps posing the clip at each step while the play runs. Another caller that takes the component ends the posing, as under the world's director.
- **Clip start (ADR-0305).** A clip with a start time shows `start + (k + 0.5) / rate × speed` on step k, and a clip that is not looped ends on step `max(1, ceil((duration − start) / speed × rate − 0.001))`; a start at or past the duration ends it on the step it starts, on its last pose. The dispatch of the first pose starts from the start: the keyframes before it are not raised.
- **Clip events (P6).** At each pose, the event keyframes crossed since the previous pose are dispatched, and `AnimationLooped` and `AnimationFinished` are raised on the step that crosses them, as normal playback does (`SkinnedMeshComponent.DriveAnimation`, internal). `SeekAnimation` does none of that.
- **Parallel branches (ADR-0306).** A `Parallel` is transparent in steps: its branches start on the step the `Parallel` starts, and it ends on the step its last branch ends. An `Event` at the head of a branch is raised on the first step of the `Parallel`, an `At` of N / rate seconds in a branch on step N, as in a `Sequence`; nested `Parallel`s follow the same rule. The director's own coroutine manager runs, in one step, the coroutines started during it and resumes those whose awaited branch ended. A `Play` called by a handler during a step starts on the next step. An endless `Repeat` whose lap takes no step (for example a lap of `Parallel[Event]`) fails like a lap of `Sequence[Event]`, so `Step()` always returns. The world's director keeps the one-update delay of its branches.
- **Refused actions (P4).** A play whose tree holds an action that follows the world's time is `Invalid` before anything starts, with one message per action, path and reason: `MoveTo`, `NavigateTo`, `FadeScreen`, `FadeScreenFrames`, `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`, `StartCameraTrack`, `MoveSprite`, `TintSprite`, `ExitOnInput`, and `PlayClip` with `fade_seconds` > 0. `PlaySound`, `PlayMusic` and `StopMusic` only start something on a step and are allowed; `FadeMusic` follows the steps.
- **Differences with the world's director (D1).** The refused actions above; a duration ends on a whole step by P2; a clip posed by the director stops on its last pose when the play ends, even a looping one.
- **Limits.** `FadeMusic` adds the step deltas in `float`: a long fade can end one step late. The editor preview plays on the world's director. Other systems (physics, particles, sprites) keep the world's time.


## Entity gestures (ADR-0303)

Five actions act on an entity: play a skeletal clip, turn toward another entity, approach it, step by an offset and return to the start pose. `PlaySound` can also play where an entity stands. They are generic: they do not know what an attack is. The game answers them with `Event` (for example it plays a reaction clip on the target at an impact `Event`). Units are seconds, world metres and, for the angle written in an asset, degrees. Like the other actions, they name an entity or a `$role`, which is how one asset can serve any pair of actors.

| Action | Fields (default) | What it does |
|---|---|---|
| `PlayClip` | `entity`, `clip`, `loop` (false), `wait` (`"end"` or `"none"`, default `"end"`), `hold` (false), `speed` (1), `fade_seconds` (0), `start_seconds` (0), `start_seconds_add` (a parameter name, optional) | Plays the clip on the root `SkinnedMeshComponent` of the entity, or else the first one among its components. With `fade_seconds` above 0 the clip is cross-faded in. `speed` is applied to `AnimationPlaybackSpeed`. With `wait: "end"` the action ends when the clip ends (after `duration / speed`, and, with a fade, after the fade); with `wait: "none"` it ends at once and the clip carries on. With `start_seconds` and the value of the play parameter `start_seconds_add`, the clip starts at that time of the clip, in seconds at speed 1 (ADR-0305): a looping clip at that time modulo its cycle, a clip that is not looped at most at its duration, where it shows its last pose and ends at the next update. The event keyframes before the start, and one exactly at the start, are not raised, as for a clip that starts at 0. A start cannot be combined with a fade (validator). A missing parameter makes the play `Invalid` at `Play`; a negative or non-finite start (once the parameter is added) fails the play. |
| `FaceEntity` | `entity`, `toward`, `seconds` (0), `yaw_offset_degrees` (0) | Turns the entity about the vertical axis of the world until its front, `Forward` (-Z of the component), turned by the offset, points at `toward`. It takes the shortest way, over `seconds`, and writes the exact final rotation. The other axes of its orientation are kept. |
| `MoveRelative` | `entity`, `toward`, `stop_distance` (0), `stop_distance_add` (a parameter name, optional), `seconds` (0), `keep_height` (true) | Moves the entity in a straight line, over `seconds`, to the point on the line that joins it to `toward`, at the distance `stop_distance` plus the value of the named play parameter. With `keep_height`, the distance is measured in the plane perpendicular to the vertical axis, and the entity keeps its own height. An entity already that close, or at the same point, does not move, and the action still lasts `seconds`. A distance that is negative or not a finite number fails the play. The final position is exact. |
| `MoveBy` | `entity`, `offset` {x,y,z} (zero), `seconds` (0) | Moves the entity by `offset`, expressed in its own frame as it is when the action starts (so a step back is the positive Z of an entity that faces -Z). The final position is exact. |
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

### Play parameters

`CutsceneDirector.Play(asset, roles, parameters)` also takes named numbers, `IReadOnlyDictionary<string, float>`. Two fields read one: `MoveRelative.stop_distance_add`, whose value is added to `stop_distance` (the game computes it per play, for example from the size of the target), and `PlayClip.start_seconds_add`, whose value is added to `start_seconds` (for example a phase that shifts the idle loop of each actor, ADR-0305).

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

### Limits of the entity gestures

- **A clip keeps playing when the play stops (P2).** `Stop` and a replacing `Play` do not stop a clip that `PlayClip` started, like `MoveSprite` leaves its sprite: the pose it reached stays. A `wait: "end"` action never blocks a play: if another caller replaces the clip (another `PlayAnimation`, a `PlayClip`, `StopAnimation`, a graph, `PauseAnimation`, or a change of `AnimationPlaybackSpeed`), the action ends at the update where it sees it, and if the entity leaves the world it fails. The check reads `SkinnedMeshComponent.AnimationPlayGeneration`, which rises at each of those calls.
- **Where a sound plays, and whether it follows (P6, ADR-0317).** Without `follow`, `PlaySound` with `entity` reads the position once, when it starts, and the voice stays there. With `follow`, a coroutine detached from the director moves the voice to its source (the bone, else the root) on each update, from the step the sound starts on. It stops at the first of: the play is stopped or replaced, the voice ends, the entity leaves the world, or the source can no longer be read (the mesh lost its pose or changed skeleton, or the entity lost its root component). The voice then keeps its last position and plays on. A sound that should follow its source beyond the play is the job of `SoundEmitterComponent`, which follows a scene component, not a bone. A missing bone, an entity without a `SkinnedMeshComponent` and a mesh without a pose fail the play, naming the entity and the bone. A sound asset whose spatial mode is `None` plays as without `entity`.
- **A driven entity is refused (P8).** An entity with a dynamic body or a character controller fails `FaceEntity`, `MoveRelative`, `MoveBy` and `RestoreTransform`. `FollowPath` accepts a character controller (see "FollowPath"). A kinematic one is allowed. Root motion of a clip is neither enabled nor consumed by `PlayClip`.
- **One update behind `Wait` (D5).** See above.
- **World-pose gestures and a parent (O6).** `FaceEntity`, `MoveRelative` and `MoveBy` read and write the world pose of the root component. Since [ADR-0358](../decisions/0358-the-world-orientation-of-a-scene-component-is-the-rotation-of-its-world-matrix.md) `SceneComponent.Orientation` is the rotation of the world matrix, so the orientation they read and write composes the rotation of a parent entity. `SceneComponent.Position` still adds the parent positions without composing the rotations, and the gestures use it: the direction `FaceEntity` aims at (`toward.RootComponent.Position - root.Position`), the offset of `MoveBy` and the positions of `MoveRelative` and `FollowPath` are not exact for the root of a child entity under a turned or scaled parent entity, or toward such a root. They are exact for a root component whose entity has no parent. `RestoreTransform` writes the local pose and is exact either way.
- **`speed` stays on the component.** `PlayClip` always sets `AnimationPlaybackSpeed`, even to 1, and does not restore it afterwards: the next clips of that component play at that speed.
- **`hold: false` is the same as `hold: true`.** The animation controller keeps the last pose of a clip that is not looped after its end, whatever `hold` says; the field is read, validated and saved, but adds no behaviour.
- **A target of a name and a role.** `toward` and `entity` resolve like any `entity` field. A `$role` that is not declared is refused by the validator in `toward` too.
- **A gesture does not arbitrate.** Two plays that move or animate the same entity are not arbitrated: the last writer wins.

## FollowPath (ADR-0355)

`FollowPath` moves an entity through a list of points, each reached at its own time, and can raise an event when a point is reached: a scripted walk whose steps are heard where they land. The decision is [ADR-0355](../decisions/0355-a-cutscene-can-move-an-entity-along-a-timed-path.md).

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

- **Fields.** `entity` is a name or a `$role`. `points` holds at least one point; each has `time`, seconds since the start of the action, finite, not negative and greater than the time of the point before it, and `position`, in world coordinates. `event` is optional and is read and checked like an `Event` action (`name` required, `payload` optional text). `seconds` is optional: the action lasts until the time of the last point, or `seconds` when given, which must be at least that time. `orient` is `None` (default) or `Path`; `yaw_offset_degrees` defaults to 0. A field that is not given is not written back. The validator names the point of a wrong field, for example `FollowPath.points[1].time (1) must be greater than the time of the point before it (1): the times of the points must increase strictly.` on the path `root_action.points[1]`.
- **Position.** At time `t` of the play clock since the start of the action, the entity is at the linear interpolation of the two points around `t`; before the first time it is on the first point, after the last time on the last point, and the last point is written exactly at the end. The whole position is imposed, height included. The result at a time does not depend on the rate of the updates, and the time scale applies through the play clock. Like the other gestures, the action poses the time the play clock read when the update began.
- **Events.** The event of a point is raised through `CutsceneDirector.EventRaised` at the update where the time of the action reaches the time of the point, after the pose of that update, once, in the order of the points, even when one update crosses several points. `notification.Action` is the `EventCutsceneActionData` of the point. A point at time 0 raises its event in the first update of the action. If a handler stops the play, no more event of the path is raised and the entity is not moved again.
- **Character controller.** An entity with a `CharacterControllerComponent` is accepted. While the path runs, the controller is set to `CharacterControlMode.Disabled`, so that its own update, after the coroutines, applies no gravity, ground snap or move; it is posed by `Teleport` at each update, which keeps its triangle and clears its intent and velocity, and the whole position of the path is written after it (the heading mode puts the root on the plane of its triangle). At the end, on a failure or when the play is stopped, it gets back the mode it had at the start, unless another caller set a mode meanwhile. Paths that overlap on one controller (a play that replaces another during its path, two paths of a `Parallel`) are counted: the first keeps the mode, and only the last one to end gives it back, so the controller stays `Disabled` through the whole of the last path. An entity with a dynamic physics body fails the action at its start, naming the entity and the body.
- **Orientation.** With `orient` `Path`, the entity turns about the vertical axis of the world so that its forward axis plus `yaw_offset_degrees` follows the horizontal direction of the segment it is on, by the rule of `FaceEntity`, at once on each segment. Before the first time it faces the first segment, after the last time the last one. A segment with no horizontal length, or a path of one point, keeps the orientation. A forward axis parallel to the vertical fails the action at its start.
- **Clocks.** On a clock the game advances (ADR-0304), the time is the elapsed steps over the steps per second, and the action ends on the step P2 gives for its duration: a path of one second at 60 steps per second is on its last point 60 steps after its start. The event of a point is raised on the step P2 gives for its time: a point at 0.1 s raises it on step 6 at 60 steps per second.
- **Stopped play.** The entity stays where it is and no remaining event is raised.
- **Limits.** The controller publishes no velocity during the path: `Velocity` reads zero, so a walk clip is played by `PlayClip` alongside. An event is raised at the update that reaches its point, not at the exact time of the point (`ElapsedSeconds` gives the play clock). The controller of a stopped play gets its mode back when the coroutine is released, at the next update of the coroutines of its director; a director on a game-driven clock that is stopped and never stepped again leaves it `Disabled`. The interpolation is linear only; there is no path by distance or speed, no loop, no smoothed turn and no list of actions on a point.

## Sprite, repeat and exit-on-input actions (ADR-0129)

Six actions let a `.cutscene` play a 2D sprite sequence from data alone: `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `Repeat` and `ExitOnInput`. The decision is [ADR-0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md), the working example is `Projects/SpriteCutsceneSample` (its README lists the controls and the files), and the sprite component they drive is described in [static-sprite-component.md](static-sprite-component.md). Fields are snake_case, like the other actions.

### Fields

Types read by the loader: `x`, `y`, `speed` and `duration` are JSON numbers, integer or decimal, read as `float`, and must be finite (`NaN`, an infinity or a literal out of the `float` range such as `1e39` is a format error naming the key). `count` is a JSON integer; a decimal such as `2.5`, a string or a boolean is refused. `entity`, `sprite`, `mapping`, `next_cutscene` and every element of `inputs` are strings that are not blank: an empty or whitespace-only string is refused.

`color` in an action (`ShowSprite`, `TintSprite`) follows the cutscene convention of `FadeScreenFrames`: an array `[r, g, b]` (alpha 255) or `[r, g, b, a]`, each an integer from 0 to 255. An object such as `{"r": ...}`, an array of 2 or 5 entries, a decimal or a value out of 0..255 is refused. The saver always writes four entries, so a `[r, g, b]` that is read and saved comes back as `[r, g, b, 255]`. This differs from the `color` of a sprite component in a `.world`, which is an object (see the component doc).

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
| `Repeat` | `count`, `actions` | `count` yes | Integer of at least 0; 0 repeats without end. `actions` is a list, like the one of `Sequence`. |
| `ExitOnInput` | `mapping`, `inputs`, `next_cutscene` | yes | Name or id of a catalogued `.buttonsMapping`; a list of entry names of that mapping, at least one; name or id of a catalogued cutscene. |

An absent `ShowSprite` field keeps the value the sprite has. `ShowSprite` makes the entity visible (`Entity.IsVisible`) and stops the motion and the tint in progress; `HideSprite` makes it invisible and stops both too.

Example, the sprite actions of one lap:

```json
{ "type": "Repeat", "count": 0, "actions": [
  { "type": "ShowSprite", "entity": "orb-left", "sprite": "orb", "x": -200, "y": 35, "color": [128, 128, 128], "blend_mode": "Additive" },
  { "type": "MoveSprite", "entity": "orb-left", "x": -60, "y": 35, "speed": 120 },
  { "type": "TintSprite", "entity": "orb-left", "color": [255, 255, 255], "duration": 1 },
  { "type": "Wait", "seconds": 1.2 },
  { "type": "HideSprite", "entity": "orb-left" }
] }
```

### Time rule

- Motion and tint are counted in seconds and pixels per second, not in frames. A consumer that counts frames converts them.
- The four sprite actions are instantaneous: they start the motion or the tint (or change the sprite) and the sequence continues in the same frame. Waiting is up to a following action such as `Wait`.
- The state lives on the `StaticSpriteComponent` and advances in its `Update`, with the time the entity update receives (the scaled game time, like `Wait`). In `World.Update` the runtime systems, coroutines included, run before the entity loop. An action started in frame U therefore already advances in the entity update of the same frame U. A motion or tint advances only while the entity is updated.
- A move follows the straight line to the target at constant speed and sets the target exactly on arrival; only X and Y change. A tint is linear per channel, rounded to the nearest integer, and sets the target exactly at the end; a duration 0 sets it at once. A new `MoveSprite` or `TintSprite` replaces the one in progress.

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

- **Stopping a `Game` voice.** `StopMusic` stops every track whatever its lifetime, and so does a `PlayMusic` with `crossfade` true. A sound of an exclusion group is stopped by the group (ADR-0083). There is no `StopSound` action: a looped `Game` sound cannot otherwise be stopped by a cut-scene.
- **Scope.** Only the sounds and the music started by these two actions. Sounds of a `SoundEmitterComponent` and of UI screens keep their owner.
- **Errors.** An unknown value keeps `World` and the validator reports `PlaySound.lifetime must be one of World, Game, but is ...` (same for `PlayMusic`).
- **Example.** `Projects/CutsceneAudioLifetimeSample`: music with `Game`, a looped sound with the default, then `ChangeWorld`. The data is tested; the sound has not been checked by listening.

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

`PlayCameraTrack` and `StartCameraTrack` play the camera track of a world entity: a `CameraTrackComponent` that poses the camera from a `.cameratrack` asset, on the clock of a video of the world. The decision is [ADR-0266](../decisions/0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md); the component, the asset and their JSON are in [camera-behaviour-components.md](camera-behaviour-components.md#cameratrackcomponent). Together with a video drawn as the background of the 3D view ([video.md](video.md#96-the-film-as-the-background-of-the-3d-view)), they make a film played behind a 3D scene with the camera following its pictures.

| Action | Field | Required | Meaning |
|---|---|---|---|
| `PlayCameraTrack` | `entity` | yes | Name of a world entity that has a `CameraTrackComponent`. A string that is not blank. |
| `StartCameraTrack` | `entity` | yes | Same. |

```json
{
  "type": "Parallel",
  "actions": [
    { "type": "StartVideoSprite", "entity": "film" },
    { "type": "PlayCameraTrack", "entity": "camera" }
  ]
}
```

- **`PlayCameraTrack` waits.** It calls `Play()` and waits until the track is no longer playing: the end of the video that clocks it, or its own time past the last key without a clock. If the play stops first (stop, replacement by `ExitOnInput`, failure), it stops the track, unless a later `Play()` of the same component took the track over or the world was cleared.
- **`StartCameraTrack` does not wait.** It calls `Play()` and ends in the same update, like `StartVideoSprite`: nothing of the cut-scene stays with the track, which runs to its end whatever happens to the cut-scene. In an endless `Repeat`, add a `Wait` to the lap.
- **Order in a `Parallel`.** The coroutines of both children start in the same update, before the entities are updated. The camera is posed at `Play()` for the picture the clock shows and again in the update that changes the picture, so the first picture drawn has the pose of its key, whatever the order of the children.
- **Restart.** Another play of the same entity restarts the track and poses the camera for the picture the clock then shows.
- **Failures.** The play ends `Failed`, with a message that begins with the action name and names the entity, when the entity is not in the world, has no `CameraTrackComponent`, or its component is not initialised in a world. A clock or a camera that cannot be found is logged once by the component; the track then does not play and the action ends at once. The validator refuses a missing or blank `entity`.
- **No schema change.** `schema_version` stays 1; an engine without these actions reads them as unknown types and the validator refuses the cut-scene.
- **In the editor.** Category `Camera` of the add list; the summary shows the type and the entity; the `entity` field is edited in the Inspector. On the timeline, `PlayCameraTrack` is a bar on the row of its entity, measured by a play (1 s estimated until then), and `StartCameraTrack` a marker on the same row ([cutscene-editor.md](../editor/cutscene-editor.md)). The keys of a track are not edited in the editor.
- **Limits.** The preview of the editor replays by steps of 1/60 s without sound and draws with its own 2D camera: the pose of the track is not seen there.

---

## Editor

Cutscenes are opened, edited (action tree, typed properties, timeline, preview in an isolated world), saved and previewed in the editor: see [../editor/cutscene-editor.md](../editor/cutscene-editor.md). The editor services are in `CasaEngine.EditorServices/Cutscenes/` (`CutsceneActionCatalog`, `CutsceneEditSession`, `CutsceneTimelineProjection`, `CutscenePreviewEffectHost`, ...) and the panels in `CasaEngine.Editor/Controls/Cutscene*Panel.cs`. The editor adds, renames and removes the roles of a cutscene and edits the `Event` and `WaitSignal` actions; its preview can send the signals a cutscene waits for; its preview does not bind roles or supply play parameters, and reports an unbound role or a missing parameter instead of playing. The entity gestures have catalogue entries, typed properties and declared durations in the editor (see the editor page).

## Limits

- No `CompleteImmediately`: `Stop` cancels the play and applies no final state. At the end of a play the director cancels only what it owns (coroutines, character motions, navigation agents, the input watch).
- `MoveTo` and `NavigateTo` find the entity by exact name; `NavigateTo` needs the navigation map to be set by the scene.
- The state of sprite motion, sprite tint and `StartVideoSprite` lives on the component and outlives the play (see the limits above).

## Samples and tests

- Demos: `CutsceneMoveToDemo` (`Content/Cutscenes/move_to_direct.cutscene`), `CutsceneNavigateToDemo` (`Content/Cutscenes/navigate_to_grid.cutscene`) and `CutsceneRolesDemo` (an asset built in code: one role, two cubes, two extra directors, an `Event` that flashes the cube, then an `Event` that asks and a `WaitSignal` that the demo releases with `Signal`) and `CutsceneGesturesDemo` (an asset built in code: two roles, a play parameter and the entity gestures, played on two pairs of skinned actors by the world's director and an extra one, with a reaction clip played by the demo on the `hit` event) and `CutsceneManualClockDemo` (the same attack on a director at 15 steps per second that the demo advances, with the step of each event), registered under the Cutscenes theme of `DemosGame`.
- Sample projects with a README: `Projects/SpriteCutsceneSample`, `Projects/SpriteDrawOrderSample`, `Projects/TimedScreenSample`, `Projects/VideoSpriteSample`, `Projects/VideoSpriteExitSample`, `Projects/VideoSample`.
- Tests: `CasaEngine.Tests/Cutscenes/` (director, serializer, each action family, effect host, notifications, `Ended` handler exceptions, sample data) and `CasaEngine.Tests/EditorServices/Cutscenes/`.
