# Publish Game

> **Status:** Implemented
> **Verified against:** `f751a45dc` with the change that adds the command
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** `File > Publish Game…` turns the opened project into a folder that runs on another PC, with the same publication as `casa-publish`.
> **Code:** `CasaEngine.Editor/GameEditor.Publishing.cs`, `CasaEngine.EditorServices/Publishing/BackgroundPublication.cs`

## Objective

Publish without leaving the editor. What a publication holds, its settings and its checks are in [../engine/publishing-a-game.md](../engine/publishing-a-game.md).

## Prerequisites

A saved project, the .NET SDK, and an editor built from the sources of the engine.

## Access

`File > Publish Game…`, under `Build Scripts`.

## Interface

A Windows folder dialog asks for the output folder, which must be empty or hold a previous publication. At the end a message box gives the folder, with `Open Folder` and `Close`.

![The message box at the end of a publication](../images/editor/publish-game-done.png)

## Panels

The steps, the warnings and the errors go to the Logs panel, prefixed `[Publish]`. The published files the catalogue does not name are logged there too, at the Info level.

## Actions

- `Publish Game…`: publishes, then starts the published game for 10 seconds; its window appears on the screen.
- `--publish-game <folder>`: start-up option that publishes the project opened with `--project` and exits.

## Editable properties

Not applicable: the settings are in `publish.json`, which the editor does not edit.

## Workflow

1. Save every document.
2. `File > Publish Game…` and choose a folder.
3. Keep working; the message box appears when the publication ends.

## Shortcuts

None.

## Saving

The publication reads the files of the project and writes none of them.

## Undo and redo

Not applicable: nothing of the project changes.

## Limitations

- The command is refused while a document is not saved, during play, and while a publication runs.
- A file saved during a publication fails it: the project must not change while it is read.
- To cancel, choose `Publish Game…` again, then `Cancel Publication`. Closing the editor stops the builds and the game too, and leaves the work folder `<output>.work`, which the next publication removes.
- When Windows does not finish creating a process (the published game, the build of the launcher or the effect compiler), the publication fails after 30 seconds and asks to restart the PC; `Cancel Publication` works during that wait. Until Windows answers, the next publication is refused with a message. The build of the gameplay scripts is not covered yet.
- The folder dialog was not tried by hand.

## Screenshots

The picture above, taken with `--publish-game` on a copy of `Projects/PixelUiSample`.

## Links

- [../engine/publishing-a-game.md](../engine/publishing-a-game.md)
- [../architecture/game-publishing.md](../architecture/game-publishing.md)
