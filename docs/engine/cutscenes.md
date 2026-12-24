# Cutscenes

> **Status:** Implemented
> **Verified against:** `0d8e0c04b`; durations in seconds, the version 2 format and the upgrade of version 1 files (ADR-0392) against `5a4351c74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How to make a game play a cutscene: the `.cutscene` asset, the 42 actions, roles and play parameters, starting, stopping and ending a play, how time is counted, what is checked at load and at play, and what the code does not do.
> **Code:** `CasaEngine/Framework/Cutscenes/` (`CutsceneDirector`, `CutsceneAsset`, `CutsceneActionData`, `CutsceneActionTypes`, `CutsceneValidator`, `CutsceneRoles`, `CutscenePlayParameters`, `ICutsceneEffectHost`, `CutsceneRuntimeState`, `CutsceneDebugSnapshot`, `Serialization/CutsceneAssetJsonSerializer`), `CasaEngine/Framework/Assets/Loaders/CutsceneAssetLoader.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs`

## Objective

A cutscene is a data file, a tree of typed actions, that a game plays on a world without writing a coroutine by hand: wait, move an entity, play a clip, fade the screen, play a sound, raise an event for the game. The game loads the asset, gives it entities for its roles and calls `Play`.

The requirements of the action set and of the file format are in the spec [cutscene-actions](../../openspec/specs/cutscene-actions/spec.md); this page does not repeat them. The fields of each action, their defaults and their timing are in the reference page [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md). How it is built is in [../architecture/cutscenes.md](../architecture/cutscenes.md).

## Concepts

- **Asset.** `CutsceneAsset` (extension `.cutscene`, `Constants.FileNameExtensions.Cutscene`) holds a `Version` (2; a version 1 file is upgraded on load, [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)), an ordered list of `Roles` and one `RootAction`.
- **Action.** A `CutsceneActionData` with a `Type` string. Containers (`Sequence`, `Parallel`, `Repeat`, `At`) hold child actions; the others do one thing.
- **Director.** `CutsceneDirector` plays one asset at a time. Every world has one (`World.RuntimeSystems.CutsceneDirector`); more can be created.
- **Role.** A name the asset declares (`"roles": ["attacker", "target"]`). An action targets it with `$name` in its `entity` field, and each play binds every role to an entity. One asset can then serve any pair of actors.
- **Play parameter.** A named number the game gives to a play (for example `reach`). Only two fields read one: `MoveRelative.stop_distance_add` and `PlayClip.start_seconds_add`.
- **State.** `CutsceneRuntimeState`: `Idle`, `Playing`, `Completed`, `Stopped`, `Invalid`, `Failed`.

## Features

The 42 action types are the constants of `CutsceneActionTypes`. Every duration is in seconds: the frame-counted `WaitFrames` and `FadeScreenFrames` are removed ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)).

| Family | Actions |
|---|---|
| Flow | `Sequence`, `Parallel`, `Repeat`, `At`, `Wait`, `WaitSignal`, `Event`, `WaitSignal`, `ExitOnInput` |
| Entity movement and animation | `MoveTo`, `NavigateTo`, `FaceEntity`, `MoveRelative`, `MoveBy`, `AnimateTransform`, `RestoreTransform`, `PlayTransformTrack`, `PlayClip`, `SetVisible`, `FadeEntity`, `PlayEffect` |
| Entity presence and effects | `SetVisible`, `FadeEntity`, `PlayEffect` |
| Audio | `PlaySound`, `FadeSound`, `StopSound`, `PlayMusic`, `StopMusic`, `FadeMusic` |
| Screen and world | `FadeScreen`, `TintGroup`, `OpenScreen`, `PlayVideo`, `ChangeWorld` |
| Sprites, video and camera | `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `PlaySpriteAnimation`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`, `StartCameraTrack`, `CameraShot`, `CameraShake` |

Other features:

- **Roles and bindings:** `CutsceneDirector.Play(asset, roles)`; the roles must all be bound or the play is `Invalid`.
- **Play parameters:** `CutsceneDirector.Play(asset, roles, parameters)`.
- **Notifications:** events `ActionStarted`, `ActionEnded`, `EventRaised` (the `Event` action, for example an impact the game answers) and `Ended`.
- **Held sounds:** a `PlaySound` with a `name` belongs to its play: `StopSound` stops it with a fade, and so does the end of the play ([reference](cutscene_commandes_sequentielles_async_coroutine.md#held-sounds-playsound-with-a-name-and-stopsound-adr-0419), [ADR-0419](../decisions/0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md)).
- **Startup cutscene:** a world can play one when its play begins (`startup_cutscene_asset_id` in the `.world`; started by `World.BeginPlay`).
- **Extra directors:** several cutscenes at once in one world.
- **Game-driven clock:** a director that only the game advances, one step at a time.
- **Effect host:** `ICutsceneEffectHost` supplies the audio and screen-effect services of a play and can refuse the actions that address the running game (`ChangeWorld`, `OpenScreen`, `PlayVideo`, `ExitOnInput`). The editor preview uses it.
- **Debug snapshot:** `CutsceneDirector.GetDebugSnapshot()` returns the state, the asset, the validation messages and the coroutines of the play.

## Prerequisites

- The `.cutscene` file is in the project catalogue: `AssetLoaderRegistry` registers `CutsceneAssetLoader` for `CutsceneAsset`.
- A play that touches the game (`OpenScreen`, `PlayVideo`, `ChangeWorld`, `ExitOnInput`) needs a running game: without `World.Game` the play fails.
- Audio actions need the audio service of the game, or one supplied by the effect host. Without a service they do nothing.
- Entity actions find their entity by exact `Entity.Name` in the world (the first match), or through a role.
- `MoveTo` needs a `CharacterControllerComponent` on the entity. `NavigateTo` needs a `NavigationAgentComponent` with its map set, a `CharacterControllerNavigationDriverComponent` and a `CharacterControllerComponent`. The entity gestures refuse an entity that has a dynamic physics body or a character controller.

## Configuration

A cutscene file is JSON. Every action is an object with a `type` and snake_case fields. This example is the sample of the reference page:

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
            { "type": "Wait", "seconds": 0.5 },
            { "type": "Parallel", "actions": [
                { "type": "Wait", "seconds": 1.0 },
                { "type": "Wait", "seconds": 0.25 } ] }
        ]
    }
}
```

- `version` is 2. A file of version 1, or without `version` and `schema_version`, is upgraded on load: `WaitFrames` and `FadeScreenFrames` become `Wait` and the explicit `FadeScreen` in seconds, at 60 frames per second or the rate of its root key `frames_per_second`, and the file itself is not changed ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md), conversion table in [screen-effects.md](screen-effects.md) §5.0.2). `roles` is written only when the asset declares a role. Role and parameter names are made of ASCII letters, digits, `-` and `_`.
- A world plays a cutscene when its play begins if its `.world` has `startup_cutscene_asset_id`; absent means none (`World.StartupCutsceneAssetId`). `World.Load` only reads the key. `World.BeginPlay` starts the cutscene through `StartStartupCutscene`, after the entities have begun play. `GameManager` calls `BeginPlay` once it has loaded the content of a new current world. It starts nothing under an execution policy that does not run `BeginPlay` (`GameplayExecutionPolicies.Runtime` and `EditorSimulation` run it; `EditorPreview` and `EditorLivePreview` do not), and nothing if a callback of `BeginPlay` throws: the other entities still begin, then the first exception goes up before the cutscene is looked at.
- A project that previews a cutscene with roles in the editor uses a demo world (`"demo_world": true`) whose entities carry a `CutsceneBindingComponent`. The game never reads that component and refuses to load a demo world: see the reference page and [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md).

## Required components

None for the cutscene itself: the director is a member of the world, not a component. `CutsceneBindingComponent` (shown as "Cutscene Binding") is editor data, used only to preview a cutscene in a demo world. Components required by an action are listed in Prerequisites (`CharacterControllerComponent`, `NavigationAgentComponent`, `StaticSpriteComponent` for the sprite actions, `AnimatedSpriteComponent` for `PlaySpriteAnimation` (and, instead of a static sprite, for `TintSprite`), `VideoSpriteComponent` for the video sprite actions, `CameraTrackComponent` for the camera track actions, a `SkinnedMeshComponent` for `PlayClip`).

## Visible lifecycle

1. The game loads the asset (`AssetContentManager.LoadCopy<CutsceneAsset>(id)`, as `World` does for the startup cutscene) and calls `Play`.
2. `Play` stops the play in progress, validates the asset, checks that every declared role is bound and every play parameter an action reads is supplied. Any error makes the state `Invalid`: nothing starts and `Ended` is not raised. The validation messages are in `GetDebugSnapshot().ValidationMessages`.
3. A valid play is `Playing`. The actions run as coroutines on the world coroutine manager, on the update of the world. The first coroutine step runs at the next update.
4. The play ends in one of three states, each raised once by `Ended` (`CutsceneEndedEventArgs.State`, `Asset`):
   - `Completed`: the root action finished.
   - `Failed`: an action failed (entity not found, missing component, timeout, unavailable game...). The reason is in `GetDebugSnapshot()` and, for most actions, in the log (`Cutscene action failed: ...`).
   - `Stopped`: `Stop()` was called, a new `Play` replaced the play, or `World.Clear` ran.
5. Role bindings, parameters and the recorded start poses end with their play, before the `Ended` handlers run.

**Stop and suspend.** `Stop()` ends the play, cancels the character motions and the navigation agents the director asked for, and raises `Ended` with `Stopped` (a play that had already failed stays `Failed`). `CutsceneDirector` has no pause or resume member. A play on the world's clock advances with the scaled world delta, so `GameManager.TimeScale` at 0 holds `Wait`, `At` and the gestures that read the delta (`WaitForSeconds` reads `CoroutineUpdateContext.DeltaTime`). One thing escapes it: a game-driven director ignores the time scale because each `Step` uses a fixed delta of `1 / StepsPerSecond`. The effect of a zero scale was read in the code, not run. A stop applies no final state: what an action has already done stays (a sprite move, a clip started by `PlayClip`).

## C# usage

Play with roles and a parameter, and react to the events of the play. Origin: `CasaEngine.Demos/Demos/CutsceneGesturesDemo.cs` (class `Lane`, fields `_roles` and `_parameters`, `PlayFromStart`); the types are those of `CasaEngine.Framework.Cutscenes`.

```csharp
Director.EventRaised += OnEvent;   // the "hit" event of the asset
Director.Ended += OnEnded;         // (object? sender, CutsceneEndedEventArgs args)

_roles["attacker"] = Attacker;     // Dictionary<string, Entity>
_roles["target"] = Target;
_parameters["reach"] = reach;      // Dictionary<string, float>

Director.Stop();
Director.Play(asset, _roles, _parameters);
```

A second director for a second play (origin: `CutsceneGesturesDemo`, `Initialize` and `Lane`):

```csharp
CutsceneDirector extra = world.RuntimeSystems.CreateCutsceneDirector();
// ...
world.RuntimeSystems.ReleaseCutsceneDirector(extra);   // stops it and unregisters it
```

A director on a clock the game advances, at 15 steps per second (origin: `CasaEngine.Demos/Demos/CutsceneManualClockDemo.cs`, `Initialize` and `Update`):

```csharp
CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(15);
director.Play(asset, roles, parameters);
// once per step of the game's simulation:
director.Step();
```

`Play(asset)` plays an asset without roles; `Play(asset, roles)` does not take play parameters. A null `roles` or `parameters` throws `ArgumentNullException`.

## Verified examples

- Demo `CutsceneGesturesDemo` (title "Cutscene gestures demo", `CasaEngine.Demos/Demos/CutsceneGesturesDemo.cs`): launched from a copy of the build output of `CasaEngine.Demos` with the environment variable `CASAENGINE_START_DEMO="Cutscene gestures demo"` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH` set, current directory = the copy. The log of that run shows both plays (world director and extra director) raising `arrived`, `hit` and `done` at the same times (0.94 s, 1.65 s, 2.45 s on the first lap) and starting again. The sound was not checked, and the screenshot was not kept.
- Tests: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~Cutscene"`: 2158 passed, 0 failed, 0 skipped.
- Not run for this page: `CutsceneMoveToDemo`, `CutsceneNavigateToDemo`, `CutsceneRolesDemo`, `CutsceneManualClockDemo` and the sample projects of the reference page. A run of `CutsceneNavigateToDemo` is described in "Verified examples" of [ai-navigation.md](ai-navigation.md).

## Editor integration

Cutscenes are opened, edited and previewed in the editor; the guide is [../editor/cutscene-editor.md](../editor/cutscene-editor.md). The editor preview plays the cutscene on the world's director through an `ICutsceneEffectHost`, and previews a cutscene with roles through a `CutsceneBindingComponent` in a demo world. A step-by-step is in [../tutorials/cutscene.md](../tutorials/cutscene.md).

## Constraints

- **Time.** `Wait`, `At`, `FadeMusic`, `FadeScreen`, the delay of `NavigateTo` and the gestures (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`) advance with the elapsed time. `Wait` keeps its remainder in `double` and ends within 10⁻⁶ s of its duration, and so does the ramp of `FadeScreen` ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). Sprite moves and tints, clips and videos advance in the update of their component.
- **Game-driven clock.** On a director created with a step rate ([ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md)) only `Step()` advances the play. `Wait`, `At`, the gestures and `PlayClip` are counted in whole steps (`max(1, ceil(seconds × rate − ε))`, ε = 0.001 + seconds × rate × 2⁻²², `CutsceneDirector.StepsFor`, [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). The actions that follow the world's time are refused: `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`, `StartCameraTrack`, `MoveSprite`, `TintSprite`, `PlaySpriteAnimation`, `ExitOnInput`, and `PlayClip` with `fade_seconds` above 0; the play is `Invalid` with one message per action. `FadeScreen` is posed at the steps ([ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md), [screen-effects.md](screen-effects.md#503-on-a-game-driven-clock-adr-0434)). `Step()` on a director the world advances, or from one of its own handlers, throws `InvalidOperationException`.
- **Units.** Seconds, world metres, degrees for the angle written in an asset.
- **Entity names.** A name without `$` is an entity name; a name that starts with `$` is a role reference, so an entity named `$x` cannot be targeted by name.
- **Handlers.** A handler of `Ended`, `EventRaised` or the action notifications may call `Stop` or `Play`. An exception thrown by a handler is logged and does not interrupt the director (it is rethrown when `CoroutineManager.ThrowCoroutineExceptionsInDebug` is set).
- **Endless `Repeat`.** `count` 0 repeats without end. A lap that ends without a frame passing fails the play: add a `Wait` or another action that takes time.
- **One play per director.** A new `Play` replaces the play in progress. Nothing arbitrates two plays that drive the same entity.
- **Update order.** `WorldRuntimeSystems.Update` runs the coroutines, then advances the play clock, then updates the character motion.

## Limitations

Defects found by [the review of the cutscenes system](../audits/retrodoc-review-cutscenes.md):

- **A `FadeScreen` with an unknown `blend_mode` plays as `Additive` (D1).** `CutsceneAssetJsonSerializer.ParseBlendMode` keeps no format error, so no message tells the author. The spec requires a malformed enumeration value to be kept as a format error by key.
- **A malformed value in the first actions fails the load of the whole asset (D2).** The fields of `Wait`, `MoveTo`, `NavigateTo`, `StopMusic`, `FadeMusic` and `FadeScreen`, `sound_asset_id`, `volume` and `bus_name` of `PlaySound`, and `sound_asset_id`, `fade_in_seconds` and `crossfade` of `PlayMusic`, are read without a format error (a `destination` without `z`, a colour channel above 255, a volume that is not a number). The exception leaves `CutsceneAsset.Load`, `CutsceneAssetLoader` logs it with the file name and returns null, and the validator never sees the asset. The spec requires a malformed vector to be kept as a format error.
- **A rewritten file loses the fields of an unknown action (D10).** An action with an unknown `type` loads as `UnknownCutsceneActionData`, which the validator refuses, so the play is `Invalid`. `CutsceneAssetJsonSerializer.Save` writes only its `type` (an empty string if `type` was missing). The editor refuses to save such an asset.
- **`FadeMusic` stops under a time scale of 0 (D7).** It advances with the scaled delta, while its comment says the real delta.
- **`NavigateTo` failures are not logged (D6).** The play is `Failed` with the reason in the debug snapshot, but the log has no line, unlike the other actions.
- **Version messages (D3, fixed).** A `version` above 2 is refused as "newer than supported"; a `version` of 0 or less is refused as invalid ("the first version is 1"). `schema_version` is written, and read only when `version` is absent.
- **Durations round per action.** On a game-driven director each duration is rounded up to a whole step, and on the world's director each `Wait` ends on a whole update: a long chain of waits drifts. Place the actions of a long sequence with `At` in a `Parallel`, and see the migration list of version 1 files, in [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md#game-driven-clock-adr-0304-adr-0306).
- **Non-object elements are dropped without a message (D4).** An element of `actions` that is not an object disappears at load; a `root_action` that is not an object reads as absent, and the validator reports `RootAction is required.`
- **Sound errors do not fail the play (D8).** A sound asset that cannot be loaded is logged and the play goes on; without a game or an audio service, `PlaySound` and `PlayMusic` log nothing.
- **Exceptions in `ExitOnInput` (D9).** It converts only `InvalidOperationException` when it reads its mapping and its next cutscene.
- **Allocations (D5).** A `Repeat` allocates for each child of each lap, a `Parallel` for each branch each time it starts.

Other limits:

- The next cutscene of `ExitOnInput` is played without role bindings: one that declares a role is `Invalid`.
- No `CompleteImmediately`: a stop applies no final state.
- Not verified: `CutsceneMoveToDemo`, `CutsceneNavigateToDemo`, `CutsceneRolesDemo` and `CutsceneManualClockDemo` were not run for this page; the sound of `CutsceneGesturesDemo` was not heard; the editor was not opened for this page (manual check missing).

## Performance

- `Step()` of a game-driven director allocates nothing (its comment in the reference page; not measured here).
- `Repeat` and `Parallel` allocate when they start a child or a branch (D5), inside the coroutine update of the world: avoid an endless `Repeat` of very short laps.
- `GetDebugSnapshot()` allocates a list of coroutines on each call (and an array of messages when there are some): use it for diagnostics, not each frame.
- No figure was measured.

## Common errors

- **The play stays `Invalid` and nothing happens.** A declared role is not bound, a play parameter an action reads is not supplied, a validation error exists, or (game-driven clock) an action that follows the world's time is present. Read `GetDebugSnapshot().ValidationMessages`; `Ended` is not raised.
- **The cutscene does not load.** `CutsceneAssetLoader` returns null after logging `Cannot load cutscene asset '<file>'`; `AssetContentManager` then throws an `InvalidOperationException`. A startup cutscene that cannot be loaded makes `World.BeginPlay` throw an `InvalidOperationException` (raised by `StartStartupCutscene`) with the world name and the asset id. See D2 for the fields that cause it.
- **`Failed` with `... was not found`.** The `entity` name is not in the world, or a `$role` is bound to an entity that left the world.
- **`Failed` with "a lap of an endless repeat ended without a frame passing".** Add a `Wait` to the `Repeat`.
- **`Ended` is not raised after a play started from a handler during `World.Clear`.** The clear stops every coroutine; the director stays `Playing` with `IsPlaying` false until a later `Stop`.
- **`OpenScreen`, `PlayVideo`, `ChangeWorld` or `ExitOnInput` fail the play.** There is no running game, or the target is not a catalogued asset.
- **`Step()` throws.** The director is not on a game-driven clock, or `Step` is called while the same director is stepping.
- **`ReleaseCutsceneDirector` throws `ArgumentException`.** The director is the world's own, was not created by this world, or was already released. A released director cannot play (`InvalidOperationException`).

## Links

- Reference of the actions, the director and the entity gestures: [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md); ideas not built: [cutscene_commandes_sequentielles_async_coroutine-design-notes.md](cutscene_commandes_sequentielles_async_coroutine-design-notes.md).
- Architecture: [../architecture/cutscenes.md](../architecture/cutscenes.md).
- Editor: [../editor/cutscene-editor.md](../editor/cutscene-editor.md). Tutorial: [../tutorials/cutscene.md](../tutorials/cutscene.md).
- Spec: [cutscene-actions](../../openspec/specs/cutscene-actions/spec.md).
- Coroutines the actions run on: [scripting-and-coroutines.md](scripting-and-coroutines.md), [../architecture/scripting-and-coroutines.md](../architecture/scripting-and-coroutines.md). Audio: [audio-system.md](audio-system.md). Video: [video.md](video.md). Sprites: [static-sprite-component.md](static-sprite-component.md). World policies: [world-execution-policy.md](world-execution-policy.md).
- ADR: [0020](../decisions/0020-cutscenes-v1-on-the-world-coroutine-manager.md), [0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md), [0302](../decisions/0302-cutscenes-take-roles-run-concurrently-and-raise-events.md), [0303](../decisions/0303-cutscenes-drive-entity-gestures.md), [0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md), [0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md).
