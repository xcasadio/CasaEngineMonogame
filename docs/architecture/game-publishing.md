# Game publishing architecture

> **Status:** Implemented
> **Verified against:** `f3b21c024`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a project becomes a folder that runs on its own: the plan, the `Game` folder, the builds, the checks and the replacement of the output.
> **Code:** `CasaEngine.EditorServices/Publishing/`, `Tools/CasaEngine.Publish/`

## Solutions and projects

`CasaEngine.EditorServices` holds the logic; `Tools/CasaEngine.Publish` (`casa-publish`) is in `CasaEngine.Editor.MonoGame.sln` and gives it the effect compiler of `CasaEngine.Shaders`.

## Runtime and editor boundary

Publication is tooling: the runtime reads the published folder as it reads any project and knows nothing of `publish.json`.

## Dependencies

`CasaEngine.EditorServices` does not reference `CasaEngine.Shaders`: the compiler comes as a delegate. The launcher and the scripts are built by `dotnet`. Both projects reference `CasaEngine.Processes`, which starts the other programs.

## Engine icon

Every program of the repository carries `Branding/CasaEngine.ico` on its executable and its window ([ADR-0615](../decisions/0615-the-engine-has-its-own-icon.md)). After a change of `Branding/CasaEngine-Gear-v2.svg`, build it again, with Microsoft Edge installed, and commit the two `.ico` files, the second one in MGUI:

```text
python Tools/make-engine-icon.py [--preview <folder>]
```

## Responsibilities

| Type | Duty |
|---|---|
| `PublishSettings` | reads `publish.json` |
| `PublishExclusions` | the one list of what is published: secrets and sources never; otherwise engine types, catalogued files and `Include` |
| `PublishPlan` | what to publish, decided without writing |
| `ProjectSecrets` | the fields of the project file whose name says they hold a key or a password |
| `PublishGameFolder` | copies, compiles effects, writes `project.json` and the catalogue |
| `LauncherPublisher` | `dotnet publish` of the launcher with the name and icon |
| `PublishScripts` | builds the gameplay and plugin runtime modules |
| `PublishChecks` | debug tools, missing files, absolute screen paths, unchanged project, start of the game |
| `GamePublisher` | the order of the steps and the replacement of the output |

## Entry points

`GamePublisher.Publish`, called by `Tools/CasaEngine.Publish/Program.cs` and, through `BackgroundPublication`, by `CasaEngine.Editor/GameEditor.Publishing.cs`.

## Lifecycles

`GamePublisher.Publish`: plan; check the output; snapshot of the project; publish the launcher; check the debug tools; write `Game`; check files and screens; build scripts; copy licences (`PublishLicences`: every package and runtime pack of the published `.deps.json` needs `Licences/ThirdParty/<id>.txt`, and a test restores the launcher to check it); start the game; compare the snapshot; move the folder to its name. The work folder holds `.casaengine-publication-work`, without which it is never removed; its read-only marks are cleared first, links aside, so a publication that failed does not leave it half removed.

## Update and render order

Not applicable: nothing runs per frame.

## Data flows

The project is read only. `PublishPlan` lists files; `PublishGameFolder` writes them to `<output>.work/publication/Game`; the modules built by `PublishScripts` replace the copies. Builds write under `<output>.work` (`--artifacts-path`), with `PathMap` replacing the machine paths by `/_/game`, `/_/engine` and `/_/work`.

## Memory and ownership

Not applicable: a tool that runs once.

## Threading

Each `dotnet` process is read asynchronously. The start of a process goes through `ProcessStarter.Shared` (`CasaEngine.Processes`, [ADR-0636](../decisions/0636-starting-a-process-is-bounded.md)): on a thread of its own, waited for 30 seconds at most, and given up when the publication is cancelled. This covers the published game, the build of the launcher, the effect compiler and the build of the gameplay scripts (`EditorScriptBuildService`). After a forced stop the wait is 10 seconds at most. The editor runs `Publish` on a task and polls it from `Update`; `LoggerEditor` queues what another thread logs until its owner appends it.

## Events

No events: progress is a callback of `Publish`.

## Serialization

`project.json` keeps the JSON of the author without `GameplayCsprojName`, `ExternalToolsDirectory` and `ProjectFileOpened`; `GameplayDllName` becomes a file name. The catalogue keeps ids and names, sorted by id; a compiled effect changes `file_name` only. `publication.json` is `{ "Name", "FormatVersion": 3, "Files": { path: SHA-256 } }`: relative paths, folders ending with `/` and an empty hash, sorted; no date and no machine path, so two publications stay identical. `PublicationFolder` replaces a folder only when it is empty, or when the marker names the same game and every entry is listed and unchanged; a link stops it. A marker of the same game in another `FormatVersion` is refused too, and the message gives that version. The old folder steps aside as `<output>.previous`, and only its listed entries are deleted, one by one. The trial of the game runs on a copy, so nothing it writes or rewrites goes out.

## Asset pipeline

Catalogued assets are published whether or not something cites them. Effects are the only assets converted.

## Errors

Every refusal is a `PublishException` with a message for the author of the game; an effect compiler that Windows does not start is the exception, a `ProcessStartTimeoutException`. The output is moved into place only after every check. When the launcher does not publish, the message gives up to twenty of the lines `dotnet` wrote that report an error, or up to twenty lines when none does, those of its error output first.

## Extension points

A new exclusion goes in `PublishExclusions`, with its test; a new check in `PublishChecks`. A new debug tool type goes in `Tools/debug-tool-types.txt`, which `Tools/publish-launcher.sh` reads too.

## Performance constraints

Not applicable: no frame path.

## Patterns in use

Delegates as the boundaries the tests replace: effect compiler, launcher publication, start of the game, module build.

## Related ADRs

- [ADR-0602](../decisions/0602-a-published-game-is-a-folder-assembled-from-its-project.md)
- [ADR-0636](../decisions/0636-starting-a-process-is-bounded.md)
- [ADR-0485](../decisions/0485-debug-tool-registry-per-game.md): a published game has no debug tools.
