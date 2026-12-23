# ADR-0406: Player settings are declared in data and kept apart from the saves

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-user-settings/design.md` (decisions 1, 3, 5, 7 and 8), approved by the author on 2026-12-23

## Context

- A game needs choices of its player that survive to the next launch. The engine had save slots (ADR-0044), which need a C# object (`ISaveGameData`), and nothing for a project without a DLL.
- The list of settings comes from data and changes from one version of a game to the next, while a player keeps the old file.
- The file is public: a player may edit it, and it may be damaged.

## Decision

- **Declaration.** A project names one `.userSettings` asset with its key `UserSettings`. Each setting has a name, a type (`choice` or `boolean`), its permitted values and a default. A refused declaration, or an unknown key in it, stops the game at startup with the name of the asset and of the setting. The project file was refused as a place for it, since it already mixes many subjects, and so was `.typeddata` (ADR-0388), which needs a registered C# type.
- **Values.** `GameSettings.UserSettings` gives and changes the active values at once. Writing them is a separate request.
- **File.** `LocalApplicationData/<ProjectName>/UserSettings/settings.json`, readable JSON without a checksum so that it can be repaired by hand. It uses the storage of the saves (`SaveGameFileStorage`: bounded size, replacement in one go) on a folder of its own (`UserFileKind`).
- **All or nothing.** The whole file is checked before a value is applied. A setting the file does not name takes its default and an unknown name is ignored, so a version may add or remove a setting. A value that is not permitted, unreadable JSON or a file that is too large refuses the file, and nothing changes. A problem with the file is a result and a log line, never an exception.
- **Editor.** A play session declares the settings at their defaults and keeps its saves in memory until it stops. The editor never reads nor writes the file of the player.
- **Engine targets.** A setting may drive the engine only through a closed list of targets written in the engine. A free property path was refused: data must not reach any property.

## Consequences

- A project without a DLL can offer settings that last, and its screens can bind to them by name.
- Removing a published value from a choice makes the old files that hold it refused as a whole. The documentation advises against it.
- The project name becomes necessary at startup for a project that declares settings, as it is for the saves.
- Display settings keep their own file (`DisplaySettingsPersistence`). There is no numeric setting and no profile yet.
