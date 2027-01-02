# Project effects kept as source, loaded from a derived cache (ADR-0297)

> **Status:** Implemented
> **Verified against:** `b254d97dd`; the live reload of a recompiled project effect against `ed0d5c36c` with the change that makes it (not seen in the running editor); the includes followed after a failed compilation against `d40b934eb` with the change that adds them (tests, not seen in the running editor); mgfxc 3.8.5.1, format version 2 and the path written in the code against `d545fb0b0` with the change that makes them; the effects added and removed while the project is open, and the time limit of the compiler, against `4526ea663` with the change that adds them (tests, not seen in the running editor)
> **Verification:** code, build, tests, manual check missing
> **Summary:** A project may catalogue an `Effect` as its text source `.fx`. The tooling compiles it into `<project root>/.cache/effects/<path>.cfx`, marked with the SHA-256 of the source and of its includes; the runtime loads that derived file and never compiles, and refuses a missing or stale one. The editor compiles the stale effects when a project opens, compiles again on every save of a `.fx` or `.fxh` of the project, and replaces the shared instance: the mesh materials draw it from the next frame, and the next acquisition gets it.
> **Code:** `CasaEngine.Shaders/ProjectEffectCache.cs`, `CasaEngine/Framework/Assets/Loaders/EffectLoader.cs`, `CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs`, `CasaEngine.Editor/Runtime/EditorProjectEffectService.cs`, `CasaEngine.Editor/Runtime/ProjectEffectSet.cs`

The source is the asset; its compiled form is derived from it by the tooling, as in common engines. A compiled `.mgfxc` asset keeps loading as before.

## Cataloguing an effect as source

A catalogue entry whose `file_name` ends in `.fx` has the type `fx` and is loaded as an `Effect`:

```json
{
  "id": "48430434-e7e3-4bc0-aaf2-8b09a2df3980",
  "name": "Ripple",
  "file_name": "Effects\\Ripple.fx",
  "asset_type": "fx"
}
```

The game acquires it like any effect, for example for the full-screen pass ([screen-feedback-pass.md](screen-feedback-pass.md)):

```csharp
using AssetHandle<Effect> ripple = game.AssetContentManager.Acquire<Effect>(rippleId);
game.ScreenFeedbackComponent.Service.Start(ripple.Asset);
```

Includes (`#include "Ripple.fxh"`) are resolved by `mgfxc` relative to the source. `.fxh` files are not catalogued.

`mgfxc` is the one committed in `CasaEngine.Shaders/mgfxc/`, of the same version as MonoGame ([ADR-0522](../decisions/0522-the-embedded-shader-compiler-is-mgfxc-3-8-5-1.md)); nothing is downloaded or installed to compile. `ShaderCompiler` runs it from the folder of the source with the file name only, so that the compiled code holds no path of the machine. A compiler that has not ended after 2 minutes (`ProcessLauncher.DefaultRunTimeout`) is stopped with the processes it started, and the compilation fails.

## The derived file

Location: `<project root>/.cache/effects/<path of the .fx relative to the root>.cfx`, for example `.cache/effects/Effects/Ripple.fx.cfx`. `.cache/` is derived data: it is ignored by git and may be deleted; the editor writes it again.

Layout, little-endian:

| Field | Type |
|---|---|
| Magic `CFX1` | 4 ASCII bytes |
| Version, `2` | `uint16` |
| Profile (the `TargetPlatform` value; `DesktopGL` = 4) | `uint16` |
| Source count `n` | `uint16` |
| `n` times: path relative to the project root (`/` separators) | `uint16` length + UTF-8 |
| then the SHA-256 of that file | 32 bytes |
| Length of the compiled code | `int32` |
| The compiled code, as `mgfxc` writes it | bytes |

A file of version 1 holds code of `mgfxc` 3.8.1.303: it is stale for the editor, which compiles it again when the project opens, and the runtime refuses it, saying that it was written for another version of the engine. A project converted earlier is opened in the editor, or converted again.

The first source is the `.fx`; the next ones are the includes `mgfxc` reported that lie under the project root. An include outside the root is not recorded, so a change to it does not make the effect stale; the editor warns about it.

## Writing: `ProjectEffectCache`

`CasaEngine.Shaders.ProjectEffectCache` is what any tool that writes a project calls:

- `GetCachePath(projectRoot, sourceRelativePath)`: the path above.
- `Compile(projectRoot, sourceRelativePath, TargetPlatform)`: hashes the source, compiles it with `ShaderCompiler`, and on success writes the derived file through a temporary file of the same folder, then replaces the previous one. On failure the previous derived file is left as it is, and the result carries the diagnostics (file and line when `mgfxc` gives them).
- `IsUpToDate(projectRoot, sourceRelativePath, platform = DesktopGL)`: the derived file exists, has a valid header of that profile, and every listed source still has its recorded hash.
- `ReadSources(projectRoot, sourceRelativePath)`: the sources a derived file lists.

## Loading: the runtime never compiles

`EffectLoader` accepts `.mgfxc` and `.fx`. For a `.fx` it reads the derived file under `AssetContentManager.ProjectRootPath` (`CompiledEffectCacheFile`), hashes every listed source again and compares. A missing file, an invalid or truncated header, another profile, a missing source or a changed hash raises an `InvalidOperationException` that names the source, the derived file and the cause, and says to open the project in the editor or to run again the tool that wrote it. The runtime references neither `CasaEngine.Shaders` nor `mgfxc`, and only accepts the `DesktopGL` profile.

The check runs when the asset is read from disk: at the first acquisition, or after the instance was freed by `CollectUnreferenced`. It costs one SHA-256 per listed source at that moment, nothing per frame.

## In the editor

`EditorProjectEffectService` is created in `GameEditor.PresentLoadedProject`, after the built-in shader service, and polled each editor frame (`ProcessPendingChanges`); it shuts down when the project closes.

1. When a project is presented, every catalogued `.fx` whose derived file is missing or stale is compiled, with one line per effect in the editor diagnostics. Then the service takes a handle on the effect (see below).
2. A `FileSystemWatcher` on the project root queues the `.fx` and `.fxh` changes, except under `.cache/`, `.casaeditor/`, `bin/` and `obj/`. The changed path is matched against the source of each catalogued effect and against the includes listed in its derived file. After a failed compilation it is also matched against the includes read from the source (`#include` lines, followed from file to file), so that a faulty include is followed even when the effect never compiled. The affected effects are compiled on a worker thread; a change during a compilation compiles the effect once more afterwards.
3. On the game thread, a successful compilation is read back through the loader (`LoadCopy<Effect>`), then `AssetContentManager.Replace<Effect>` swaps the shared instance: the next `Acquire`, in editing or in Play (both use the editor runtime's `AssetContentManager`), gets the new effect. A failed compilation goes to the diagnostics with its line, and once per save to the **Logs** tab ([material-hot-reload-flow.md](material-hot-reload-flow.md)); the previous derived file is kept.

4. An effect added to the catalogue while the project is open (`EditorAssetCatalogService.AssetAdded`) is compiled at the next frame, as a changed one. An effect removed from the catalogue, or listed under another file, gives its hold back.

**Last good effect.** For each source effect the service holds a handle on the last good instance. While it is held, `CollectUnreferenced` keeps the instance and `Acquire` returns it from memory. So a failed compilation, followed by a world change and an `Acquire`, still gives the last good effect, although the `.cfx` on disk is stale. Only a load from disk, outside the editor, refuses it.

## Limits

- A handle already held keeps the instance it was given (ADR-0037), except the one of the mesh renderers' `ShaderManager`, which moves to the new instance. The replaced instance is not disposed.
- If an effect never compiled since the project was opened, there is no good instance: its acquisition raises the error above.
- A project effect recompiled while the game runs is drawn from the next frame by the mesh materials that name it ([ADR-0512](../decisions/0512-a-recompiled-project-effect-is-drawn-without-a-restart.md)). Code that holds the effect itself, such as an active full-screen pass or a game that acquires it, keeps the old one until it acquires it again.
- The compile writes a temporary file deleted only on the normal path, decodes `mgfxc` output as ASCII (a non-ASCII project path corrupts the `Dependency:` lines) and catches only `InvalidOperationException` (D11).
- A file copied into the project folder by another program is not in the catalogue, so it is not compiled until it is imported.
- Only the `DesktopGL` profile, with no `defines` variants (the `ProjectEffectSet` constructor takes `TargetPlatform.DesktopGL` by default). The shader-source hot reload of the built-in effects compiles for `DesktopGL` too (`EditorShaderSourceHotReloadService`); it was not seen in a running editor (manual check missing). No command-line tool rebuilds the cache without the editor. A project copied by hand without its `.cache/` fails at load. Publishing compiles each catalogued `.fx` to a `.mgfxc` in the published copy, changes only the `file_name` of its entry, and ships no source ([ADR-0602](../decisions/0602-a-published-game-is-a-folder-assembled-from-its-project.md)).

## Proof

- `CompiledEffectAloneGpuTests`: the sample published to a path with an accent and a space, its effect loaded by id from the `.mgfxc` alone, with `asset_type` `fx` and `mgfxc`.

- `Projects/SourceEffectSample`: a project without gameplay DLL whose catalogue holds `Effects/Ripple.fx`, which includes `Effects/Ripple.fxh`. The effect is not shown in Play (nothing starts the pass).
- Tests: `ProjectEffectCacheTests` (writing, staleness, failure), `EffectSourceLoaderTests` (reader, refusals, agreement with the writer), `EffectSourceLoaderGpuTests` (acquisition by the catalogue id on a copy of the sample, then refusal once stale), `ProjectEffectSetTests` (editor logic: tracked entries, affected effects, last good effect through a failed compilation and a world change, replacement after an include change).
