# Player settings

> **Status:** Implemented
> **Verified against:** `647b288b5`; input bindings: `921f4a6b5`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Settings that the player changes and finds again at the next launch, declared by the project in a `.userSettings` asset and kept in one readable file per user, apart from the saves.
> **Code:** `CasaEngine/Framework/UserSettings/` (`UserSettingsAsset`, `UserSettingDefinition`, `UserSettingsService`, `UserSettingsFile`, `UserSettingTargets`, `ProjectUserSettings`, `PlayerButtonBindings`), `CasaEngine/Framework/SaveGames/UserFileKind.cs`, `CasaEngine/Framework/Application/GameSettings.cs` (`GameSettings.UserSettings`), `CasaEngine.EditorServices/PlayMode/EditorUserSettingsSession.cs`

## Objective

Offer options to the player (sound output, hints, difficulty) with data alone or with a DLL, and keep them from one launch to the next. The reasons are in [ADR-0396](../decisions/0396-player-settings-are-declared-in-data-and-kept-apart-from-saves.md).

## Concepts

- **Declaration**: a `.userSettings` asset, named by the key `UserSettings` of the project file. It says which settings exist.
- **Setting**: a name, a type, its permitted values and a default.
- **Active value**: what the game uses now. It starts at the default, or at the value of the player's file.
- **File of the player**: the last values the game saved. It is not an asset and does not belong to the project.
- **Engine target**: a part of the engine that follows a setting.

Which store to use:

| What | Where |
|---|---|
| A choice of the player that holds for every save | the player settings (this page) |
| The progress of one game | [save-games.md](save-games.md) |
| Window size, full screen and vertical sync | `CasaEngineGame.LoadDisplaySettings` and `SaveDisplaySettings`, which keep their own file |

## Features

- Three types: `choice` (one value of a list), `boolean`, and `input_bindings` (the gamepad buttons a player gives to some actions).
- Read, change and reset a value by its name; one event for each real change.
- Save and reload on request, with a typed result.
- The file is read before the first world.
- One engine target: `audio.output_mode`.

## Prerequisites

- The asset is in the catalogue of the project (`AssetInfos.json`) with the type `usersettings`.
- `ProjectName` is set in the project file and is a valid folder name, with the same rule as for [the saves](save-games.md#prerequisites). It is read at startup when at least one setting is declared.

## Configuration

In the project file: `"UserSettings": "player-settings"`, the name or the id of the asset. Without the key the project has no player settings and no file is read.

The declaration:

```json
{
  "id": "d2c0c1d4-7a35-4a0b-9d0a-5e6b0c7f4e21",
  "name": "player-settings",
  "settings": [
    { "name": "audio.output", "type": "choice", "values": [ "stereo", "mono" ], "default": "stereo", "engine_target": "audio.output_mode" },
    { "name": "game.hints", "type": "boolean", "default": true }
  ]
}
```

| Key | Type | Rule |
|---|---|---|
| `name` | text | Not empty, unique in the asset, case sensitive. |
| `type` | text | `choice`, `boolean` or `input_bindings`. |
| `values` | array of texts | `choice` only. At least two, none empty, none repeated. |
| `default` | text or boolean | One of the values. Not for `input_bindings`. |
| `player` | number | `input_bindings` only. From 1 to 4. |
| `actions` | array of texts | `input_bindings` only. The actions the player may change: at least two, none empty, none repeated, none already in another setting of the same player. |
| `engine_target` | text | Optional. `audio.output_mode`, which accepts the values `stereo` and `mono` and drives `AudioService.OutputMode` ([audio-system.md](audio-system.md)). One setting per target. |

Any other key in a setting is refused.

### Buttons of a player

A setting of the type `input_bindings` lets one player exchange the gamepad buttons of some gameplay actions ([ADR-0398](../decisions/0398-each-player-has-rebindable-copies-of-the-input-mapping.md)):

```json
{ "name": "input.player1", "type": "input_bindings", "player": 1, "actions": [ "Attack", "Guard", "Jump" ] }
```

- The project needs a `PlayerInputMapping` ([player-input.md](player-input.md#actions-of-each-player)). Its buttons are the defaults; the asset is never changed.
- Each action is a digital one with exactly one gamepad button in `key_button` or `alternative_key_button`, and two actions of the list cannot share a button. Otherwise the game stops at startup, with the name of the setting and of the action. Its keys and its `additional_bindings` stay fixed.
- The only change is an exchange of two buttons, so no action loses its button. A button still held counts for its new action only once it was released.
- In the file of the player: the changed actions, and the buttons of the asset at that time. The setting is absent when nothing is changed.

```json
"input.player1": {
  "buttons": { "Attack": "B", "Guard": "A" },
  "defaults": { "Attack": "A", "Guard": "B", "Jump": "X" }
}
```

- A choice that is not an exchange of those defaults refuses the whole file, like any value that is not permitted. When a new version of the game changed the buttons of the asset so that the choice no longer fits, this setting alone takes the new defaults, and the log says so.

The file of the player, `LocalApplicationData/<ProjectName>/UserSettings/settings.json`:

```json
{ "settings": { "audio.output": "mono", "game.hints": false } }
```

It is made to be read and repaired by hand: comments and a byte order mark are accepted. The rules for reading it:

- a declared setting that is absent takes its default;
- a name that is not declared is ignored, in `settings` and beside it;
- a file with any of these problems is refused as a whole, and no value changes: a value that is not permitted or of the wrong type, unreadable JSON, a name written twice, text after the document, invalid UTF-8, more than 1 MiB.

## Required components

Not applicable: the settings are not tied to an entity. The service is the static property `GameSettings.UserSettings`.

## Visible lifecycle

1. `CasaEngineGame.Initialize` reads the declaration, then the file, after the audio component and the asset loaders are ready and before the first world. A refused declaration stops the game. A refused file does not: the defaults stay and the log names the file.
2. One line of the log gives the state of the file and every value, for example `User settings: file Loaded, audio.output=mono.`
3. A change acts at once: first on the engine target, then through the event `SettingChanged`. Nothing is written.
4. `Save` writes every value. `Reload` goes back to the last save.

## C# usage

Namespace `CasaEngine.Framework.UserSettings`; the service is `GameSettings.UserSettings` (namespace `CasaEngine.Framework.Application`). The calls below come from `CasaEngine.Tests/UserSettings/UserSettingsServiceTests.cs` and `UserSettingsFileTests.cs`, where `service` is such a service:

```csharp
service.GetValue("game.speed");            // "normal"
service.SetValue("game.speed", "fast");
service.GetBoolean("game.hints");
service.SetBoolean("game.hints", false);
service.Reset("game.speed");               // ResetAll() for every setting
service.SettingChanged += names.Add;       // Action<string>: the name of the setting

service.Save();                            // Saved or IoError
service.Reload();                          // Loaded, NotFound, Invalid or IoError
```

For input bindings (from `InputBindingSettingTests.cs`, where the names are constants):

```csharp
service.SwapButtons("input.player1", "Attack", "Guard");
service.GetButton("input.player1", "Attack");   // Buttons.B
service.Reset("input.player1");                 // the buttons of the asset
```

`GetValue` and `SetValue` refuse input bindings. They also work on a boolean, with the texts `true` and `false`. `Settings` and `GetDefinition` give the declaration, for a menu built by code.

## Without code

A data-driven screen binds a selector to a setting and has the actions `save_settings`, `reload_settings` and `reset_setting`: see [options menus](data-driven-screens.md#options-menus). Its `input_binding_rows` exchange the [buttons of a player](data-driven-screens.md#buttons-of-a-player).

## Verified examples

- `Projects/PixelUiSample` declares `input.player1`, and its screen `Buttons` exchanges the buttons. The sample was started with the Launcher on 2026-12-23: the log gives `Attack X, Guard B, Jump A`. The exchange itself was played by a test on the files of the sample, not on a gamepad.
- It also declares `audio.output`, and was started with the Launcher on 2026-12-23 three times: without a file (`stereo`), with a file written by hand (`mono`), and with a truncated file (refused in the log, `stereo`, the game runs).
- `CasaEngine.Tests/UserSettings/`: declaration, values, damaged files, locked file, engine target, play session.

## Editor integration

- The editor never reads nor writes the file of the player. Each play session starts from the defaults, keeps what it saves in memory, and forgets it when it stops (`EditorUserSettingsSession`). The engine targets follow the settings of the session, and the sound output is in stereo again after Stop.
- A refused declaration refuses Play, with the reason in the log.
- There is no editor for a `.userSettings` file: write it by hand. `EditorAssetJsonSerializer` writes it back without loss.

## Constraints

- Call the service from the game thread.
- Do not remove a published value from a `choice`, nor change the type of a published setting: the files of the players that hold the old value are refused as a whole. Adding a value, adding a setting and removing a setting are safe.
- `SettingChanged` is raised once per changed value. A subscriber that itself changes another setting during a `Reload` may have that one announced twice.
- The subscribers of `SettingChanged` are dropped when a game starts and when a play session starts or stops. Subscribe from the game, once it runs.

## Limitations

- No numeric setting (a volume, for example), no profile, no migration between versions beyond the rules above.
- The display settings are not part of this system.
- The mono output was not listened to in this sample.

## Performance

Reading a value is a dictionary lookup and allocates nothing. `Save` and `Reload` do file I/O on the calling thread: call them from a menu, not every frame.

## Common errors

- `No user settings asset '<name>' is registered in this project.` (`InvalidOperationException`, at startup): the asset is missing from the catalogue, or has another type.
- `Cannot load the user settings asset '<file>': User settings asset '<asset>', setting '<setting>': …` (`InvalidDataException`, at startup): the declaration breaks a rule of [Configuration](#configuration); the end of the message says which.
- `User settings: ProjectSettings.ProjectName is not set…` (`InvalidOperationException`, at startup): fill in `ProjectName`.
- `No user setting is named '<name>'.`, `The user setting '<name>' does not permit the value…`, `… is not a boolean.` (`ArgumentException`): a mistake in the call.
- `User setting '<name>': …` (`InvalidDataException`, at startup): the input bindings do not fit the `PlayerInputMapping`; the message names the action.
- `User-settings file '<path>' refused, nothing in it is applied: …` (log): the file of the player is damaged. The next `Save` replaces it.
- `file IoError` in the startup line of the log: another program held the file, or it could not be opened. The defaults are active, and the next `Save` replaces a file that was valid. `Reload` first when the game wants to try again.
- `User settings: the LocalApplicationData folder is not available…` (`InvalidOperationException`, at startup): the system gives the user no data folder. Saved games stop on the same condition.

## Links

- Decision: [ADR-0396](../decisions/0396-player-settings-are-declared-in-data-and-kept-apart-from-saves.md); buttons of a player: [ADR-0398](../decisions/0398-each-player-has-rebindable-copies-of-the-input-mapping.md); mono output: [ADR-0395](../decisions/0395-a-mono-output-mode-folds-the-final-mix.md).
- [save-games.md](save-games.md), [audio-system.md](audio-system.md), [application-and-game-loop.md](application-and-game-loop.md).
