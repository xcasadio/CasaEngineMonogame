# Publishing a game

> **Status:** Implemented
> **Verified against:** `f3b21c024`; the Licences section against `d7474c7ac` + this change (code, tests, a publication of RPGDemo); SampleProject in the examples table against `d7474c7ac` + this change (two publications); the `.matdef` and `.materialgraph` files against the change that adds them (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** `casa-publish` turns a project into a folder that runs on another 64-bit Windows PC with nothing to install: the executable under the name of the game, .NET, the engine, the project without its sources and editing files, and the licences.
> **Code:** `Tools/CasaEngine.Publish/Program.cs`, `CasaEngine.EditorServices/Publishing/`

## Objective

Give a game to someone as one folder ([ADR-0602](../decisions/0602-a-published-game-is-a-folder-assembled-from-its-project.md)).

## Concepts

- The **publication** is the output folder. Its `Game/` sub-folder is a cleaned copy of the project; the launcher beside it starts it with no argument ([application-and-game-loop.md](application-and-game-loop.md)).
- `publication.json` records what the publication wrote: the name of the game, a format version, and its files and folders with the hash of each file. The next publication replaces and removes those, and nothing else.

## Features

- Compiles the catalogued `.fx` effects and publishes no source ([project-effect-cache.md](project-effect-cache.md)).
- Builds the gameplay scripts and the runtime modules of the plugins in Release, without the debug tools. The steps a C# project runs after its build do not run.
- Checks the result, then starts the published game.
- Never changes the project: it compares every file of the project and of its C# projects before and after.
- Two publications of one project give the same bytes.

## Prerequisites

The .NET SDK and the sources of the engine on the machine that publishes. The player needs neither.

A folder of the project that is a junction or a symbolic link is not followed: it is named in a warning, and the publication stops if the catalogue names a file behind it.

`Ctrl+C` cancels the publication: the builds and the game it started stop, and the previous publication is unchanged. Killing the command stops them too.

Windows can be stuck so that it never finishes creating a new process. The publication then fails after 30 seconds with "Windows did not finish creating the process ... restart the PC", and exit code 1; `Ctrl+C` works during that wait. The thread that waits for Windows cannot be freed: in the editor, every later publication is refused with a message until Windows answers, and a process it creates late is stopped.

## Licences

`Licences/` of the publication holds the licence of the engine, of MGUI, of the Liberation Sans and JetBrains Mono fonts, of the Lucide icons (`Lucide.txt`: the docking buttons of MGUI are drawn from them, [MGUI ADR-0067](../../MGUI/Docs/decisions/0067-the-icons-come-from-lucide-and-the-sample-icons-belong-to-the-samples.md)), and one text per package and .NET runtime pack the launcher ships, from `Licences/ThirdParty/` of the engine. A dependency without its text stops the publication and is named; add the text taken from the package or from the official repository of the library.

A publication that ships one of the two fonts without its licence text stops.

A publication also carries a few small images of the engine and of MGUI (the check mark, the scroll marker, the checkerboards) whose origin is not recorded in the engine.

## Configuration

An optional `publish.json` beside the project file. Every key is optional; an unknown key or an absent icon stops the publication.

```json
{ "Name": "Mon Jeu", "Icon": "Publish/game.ico", "Include": ["Data/*.json"], "Exclude": ["Skins/**", "Models/sources/**"], "AlwaysInclude": ["enemy_*"] }
```

- `Name`: the name of the executable and of the publication. Default: `ProjectName`.
- `Icon`: an `.ico` of the project. Default: the icon of the engine, the one of the launcher ([ADR-0615](../decisions/0615-the-engine-has-its-own-icon.md)).
- `Include`: patterns of files to publish although the engine does not read their type and the catalogue does not name them: a data file your scripts read, a plugin dependency.
- `Exclude`: patterns of files left out, with `/`, `*`, `**` and `?`, whatever the case. It wins over `Include`.
- `AlwaysInclude`: patterns on the name or the path of assets that code finds by a name it builds. It publishes nothing more; it keeps them out of "No user found" in the [asset report](asset-dependencies.md), which ends a publication (ADR-0603).

An `Include` that is not followed gets a warning: a pattern that publishes nothing, a file it names that is left out all the same, or a folder in which it matches files although nothing is taken from it (`node_modules`, a dot folder other than `.git`, `.vs` and `.casaeditor`, a `bin` or `obj` that is not beside a `.csproj`).

A file is published when the catalogue names it, when `Include` names it, or when it has a type the engine reads: its own formats (`.matdef` material types among them), `.casaplugin`, `.png` `.gif` `.jpg` `.jpeg` `.bmp` `.tga` `.dds` `.hdr`, `.wav` `.ogg`, `.cur`, `.gltf` `.glb` `.bin`, `.fnt` `.ttf` `.otf`, `.xaml`, `.mgfxc`. Any other file is left out and named in a warning, so a file a script reads by its path goes in `Include`.

Never published, even when catalogued or included:

- what usually holds a key, a password or the settings of a machine, each named in a warning: `.env` files, `.key`, `.pem`, `.pfx`, `.p12`, `.snk`, `.ppk`, `.keystore`, `.jks`, `.kdbx`, `.user`, `.publishsettings`, `.pubxml`, SSH keys, `.npmrc`, `.netrc`, `.pypirc`, `.git-credentials`, `NuGet.config`, `launchSettings.json`, `secrets.json`, `credentials.json`, `appsettings*.json`, `client_secret*.json`, `service-account*.json`. A list of names cannot find a secret written in another file, apart from the fields of the next line: look at what you publish;
- `project.json` itself is published. A non-empty text field whose name ends with `password`, `passwords`, `passwd`, `passphrase`, `secret`, `secretKey`, `apiKey`, `apiKeys`, `privateKey`, `accessKey`, `accessToken`, `authToken` or `apiToken` (case, `_` and `-` aside) gets a warning with its path, never its value; the publication goes on;
- folders whose name starts with a dot, `bin`, `obj`, `node_modules`, the sources and editor module of a plugin;
- effect, material graph and script sources (`.fx`, `.fxh`, `.materialgraph`, `.cs`, `.csproj`, `.props`, `.targets`, `.sln`), Tiled and Yarn sources (`.tmj`, `.tsx`, `.yarn`), `ImportSources.json`, `publish.json`, `*.editor.json`, `.pdb`, `.md`, `.ps1`, `.sh`, `.py` and the leftovers of an interrupted save.

## Required components

Not applicable: publication is a tool, not a component of a world.

## Visible lifecycle

```text
casa-publish <project.json> <output-folder> [--no-run] [--run-seconds <n>] [--engine <engine-folder>]
```

Exit code 0: published. 1: refused or failed, and any previous publication is unchanged. 2: wrong usage.

The work is done in `<output-folder>.work`, which is removed at the end. The previous publication steps aside as `<output-folder>.previous` while the new one takes its place; if it stays, the next publication is refused until you move or remove it. The output folder is replaced only when it is empty, or is a publication of the same game holding nothing but what that publication wrote. Anything else stops the publication, which names it: a file you added or changed, a `.git` folder, a save game, another game, a junction or a symbolic link. Renaming the game therefore needs a new folder. The output folder must be apart from the project folder and from the folders of its C# projects, wherever a junction leads. At the end the report lists the files left out, the assets removed from the catalogue, the published files the catalogue does not name, and the warnings.

An apostrophe in the name of the output folder is accepted. Elsewhere in a path it cannot be compiled: the folders above the output, the engine and the C# projects of the game must have none, and the publication says so before it starts.

## C# usage

`GamePublisher` (`CasaEngine.EditorServices.Publishing`), as `Tools/CasaEngine.Publish/Program.cs` uses it: it takes a delegate that compiles an effect source, and `Publish(new GamePublishRequest(projectFile, outputFolder, engineFolder, runSeconds), progress)` returns a `GamePublishReport` or throws `PublishException`.

## Verified examples

Every project of `Projects/` with a first world, each on a copy, published twice (2027-01-01). The first publication started the game for 10 seconds.

| Project | Result | Publication | `Game/` | Second publication |
|---|---|---|---|---|
| BufferedResolutionSample | published, starts | 225 MB | 103 KB | identical |
| CutsceneAudioLifetimeSample | published, starts | 226 MB | 216 KB | identical |
| EmptyProject | published, starts | 225 MB | 3 KB | identical |
| GameInstanceSample | published, starts | 225 MB | 90 KB | identical |
| OrientedSpriteSample | published, starts | 225 MB | 123 KB | identical |
| PerspectiveCameraSample | published, starts | 225 MB | 74 KB | identical |
| PixelUiSample | published, starts | 226 MB | 233 KB | identical |
| PluginSample | published, starts | 225 MB | 41 KB | identical |
| RPGDemo | published, starts | 228 MB | 2.3 MB | identical |
| SampleProject | published, starts | 233 MB | 6.5 MB | identical |
| SkinnedAnimationSample | published, starts | 229 MB | 3.9 MB | identical |
| SourceEffectSample | published, starts | 225 MB | 10 KB | identical |
| SplineEditingSample | published, starts | 225 MB | 14 KB | identical |
| SpriteCutsceneSample | published, starts | 225 MB | 82 KB | identical |
| SpriteDrawOrderSample | published, starts | 225 MB | 18 KB | identical |
| TimedScreenSample | published, starts | 225 MB | 136 KB | identical |
| VideoAudioSample | published, starts | 226 MB | 232 KB | identical |
| VideoCameraTrackSample | published, starts | 226 MB | 273 KB | identical |
| VideoSample | published, starts | 226 MB | 236 KB | identical |
| VideoSpriteExitSample | published, starts | 226 MB | 240 KB | identical |
| VideoSpriteSample | published, starts | 226 MB | 249 KB | identical |
| WalkMeshSample | published, starts | 226 MB | 164 KB | identical |

A publication of PluginSample also started with `DOTNET_ROOT` empty and `dotnet` absent from `PATH`. The projects were unchanged, and nothing new appeared in `%LOCALAPPDATA%`.

## Editor integration

`File > Publish Game…` makes the same publication: [../editor/publish-game.md](../editor/publish-game.md).

## Constraints

- Windows 64-bit only.
- Give an `.ico` for an icon; screens must name their XAML file by a relative path.
- A catalogue entry must have its file.

## Limitations

- The final start only sees the beginning of the game: play it before giving it away.
- The game started by the check is the real one: a save it writes at start is written.
- A file a post-build step of a C# project produces is missing from the publication.
- The executable is not signed: Windows may warn the player.
- A publication weighs about 230 MB before the content of the game.
- Not tried on a PC without .NET installed.

## Performance

A publication rebuilds the engine in its work folder: 30 seconds to 2 minutes on the development PC.

## Common errors

- `The catalogue names N file(s) that do not exist`: restore the files or remove their entries.
- `The output folder is not empty and is not a previous publication`: choose another folder.
- `The published game logged errors`: the `[Error]` lines follow; `--no-run` skips the check.
- `The output folder cannot be replaced`: close the published game.
- `The output folder is a publication … written in another format`: another version of the tool made it; empty it, or publish into another folder.
- `The output folder holds files changed since they were published`: move them elsewhere, or publish into another folder.
- `The output folder holds what the previous publication did not write`: move the named files elsewhere, or publish into another folder.

## Links

- [game-publishing.md](../architecture/game-publishing.md): how it works.
- [ADR-0602](../decisions/0602-a-published-game-is-a-folder-assembled-from-its-project.md), [ADR-0601](../decisions/0601-the-launcher-takes-the-project-beside-it-and-logs-in-the-users-folder.md).
