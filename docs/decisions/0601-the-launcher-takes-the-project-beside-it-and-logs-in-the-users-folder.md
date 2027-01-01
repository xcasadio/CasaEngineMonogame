# ADR-0601: The launcher takes the project beside it and logs in the user's folder

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2027-01-01-prepare-launcher-for-players/design.md`; the log folder confirmed by the author on 2026-12-31

## Context

`CasaEngine.Launcher` was made for a developer. Without an argument it stopped with code 1, and it wrote `log.txt` in the current folder, where an unwritable folder stopped it before its window opened (`docs/audits/assets-and-packaging-audit.md`, P3, P4 and P16). Save games already go to `LocalApplicationData/<ProjectName>/SaveGames` (ADR-0044).

## Decision

- When `Game/project.json` exists beside the executable (`AppContext.BaseDirectory`), the launcher opens it and gives every argument to the game, as is and in order. The current folder does not count. Without that file, the first argument is the project file and the others go to the game (ADR-0330).
- The log of the launcher is `LocalApplicationData/<ProjectName>/Logs/log.txt`, beside the save games. A project without a usable name (the rule of the save-game folder) logs under `CasaEngine`. The environment variable `CASAENGINE_LOG_FILE` chooses another file.
- A log that cannot be created or written never stops the game.
- At start the launcher renames the log of the previous start to `log.previous.txt`, one file only (not a file chosen with `CASAENGINE_LOG_FILE`). A `FileLogger` stops at 10 million characters, with a last line that says so.
- A project name that cannot name a folder is reported by a warning in the log.
- When the game does not start, stops on an error of its main thread, or no project is found, the launcher logs the error, disposes of the game and shows a message box that gives the log file. The exit code is what it was (`0xE0434352` for an error, 1 without a project). A launch nobody watches gets no box: `CASAENGINE_NO_ERROR_DIALOG=1`, `CASAENGINE_LOG_FILE` or `CASAENGINE_DEBUG_REMOTE=1`.
- A launcher built without the debug tools (ADR-0485) logs from the `Info` level; with them, every message.
- A publication gives the game its name and icon through the MSBuild properties `CasaEngineGameName` and `CasaEngineGameIcon` (absolute path to an `.ico`), read by the launcher project only, since `AssemblyName` on the command line would rename every library. The icon is set on the executable. The same file is also embedded as `Icon.bmp`, the resource MonoGame gives its window instead of its own logo: SDL cannot read an `.ico` there (`SDL_LoadBMP_RW` refuses it), so MonoGame sets no window icon and Windows shows the icon of the executable.

## Consequences

- A double click starts a published game, and no file of the game folder is written by the log.
- `log.txt` is no longer in the current folder: a script that reads it sets `CASAENGINE_LOG_FILE`.
- A tool that starts the launcher must set one of those variables, or it waits on the box.
- A caught error no longer reaches Windows error reporting: no crash dump and no event log entry for it. An error on another thread is not caught and behaves as before.
- Two games with the same `ProjectName` share their log, as they already share their save games.
- A second copy of a running game finds the file taken and runs without a log.
- The window icon rests on a load that fails silently: another version of MonoGame or SDL may show its own logo again, and then the launcher must ship a real bitmap.
- The public API gains `GameUserFolder.IsUsableName` and `ProjectSettingsHelper.ReadProjectName`. The log stays one of the writes the runtime may do (ADR-0527); no other is added.
- `CasaEngine.Demos` keeps writing `log.txt` in the current folder.
