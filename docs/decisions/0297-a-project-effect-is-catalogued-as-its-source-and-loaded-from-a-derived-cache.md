# ADR-0297: A project effect is catalogued as its source and loaded from a derived cache

- **Status**: Proposed
- **Date**: 2026-12-09
- **Source**: this chantier: [project-effect-source-tasks.md](../tasks/project-effect-source-tasks.md) (decisions D1 to D8 with D6b; open points O1 and O2 taken as proposed; the author approved the plan on 2026-12-09)
- **See also**: ADR-0288 (a game effect runs as a full-screen pass with a history), ADR-0037 (shared asset replacement)

## Context

A game supplies its own full-screen effect (ADR-0288) and wants to keep the effect's text source `.fx` in its project, editable by hand, instead of a compiled `.mgfxc`. The author chose a "source + cache" approach, as common engines do: the source is the asset, and a compiled form is derived from it by the tooling.

What the engine had before this record:

- `EffectLoader` accepts only `.mgfxc` and builds `new Effect(device, bytes)` from the whole file (`CasaEngine/Framework/Assets/Loaders/EffectLoader.cs`). `AssetContentManager.LoadNew` picks the loader by type and passes it the resolved full path; the extension only matters to `IsFileSupported`.
- A catalogue entry derives its `asset_type` from the lower-case extension (`AssetInfo.cs`), so a `.fx` file is `"fx"`.
- `ShaderCompiler.Compile(source, defines, platform)` (`CasaEngine.Shaders`) runs `mgfxc` and returns the byte code, the logs and the dependencies read from the `Dependency:` lines of its output. The runtime does not reference `CasaEngine.Shaders`; the editor and the tests reference both.
- `AssetContentManager.Replace<T>` (ADR-0037) replaces the shared instance; existing handles keep the old one.
- `EditorShaderSourceHotReloadService` only watches the built-in shaders. Nothing compiles or watches a project's `.fx`.
- `.casaeditor/` holds editor state, which the runtime must not read (`AGENTS.md` §9.9). No derived cache exists for the runtime.

## Decision

- **Source asset (D1).** An `Effect` asset may be catalogued by its source `.fx` (`asset_type` `"fx"`). `EffectLoader` accepts `.mgfxc` (unchanged) and `.fx`. For a `.fx` it never reads the text as compiled code: it loads the derived file from the cache. The change is additive; nothing public is renamed or removed.
- **Cache location (D2).** `<project root>/.cache/effects/<relative path of the .fx>.cfx`, for example `.cache/effects/fx/swirl.fx.cfx`. `.cache/` is derived: it may be deleted and the tooling writes it again. It is distinct from `.casaeditor/`, which the runtime does not read.
- **Derived file format (D3).** Little-endian: magic `CFX1` (4 ASCII bytes), version `uint16` = 1, profile `uint16` (the `TargetPlatform` value used), source count `n` (`uint16`), then `n` times: path relative to the project root (`uint16` length, UTF-8, `/` as separator) and SHA-256 of the file (32 bytes). The first source is the `.fx` itself; the next ones are its dependencies (`ShaderCompiled.Dependencies`) that lie under the project root. Then the length of the compiled code (`int32`) and the compiled code as `mgfxc` writes it. The extension `.cfx` keeps it apart from a bare `.mgfxc`, since a header precedes the code (O2).
- **Check at load (D4).** The runtime reads the header, hashes every listed source again and compares. A missing derived file, an invalid header, a missing source or a different hash raises an `InvalidOperationException` that names the `.fx`, the derived file and the cause, and says to open the project in the editor or to run again the tool that wrote it. A stale cache is an error, not a warning (O1, fail early). The runtime never compiles: it depends neither on `CasaEngine.Shaders` nor on `mgfxc`. The profile is the one of the desktop runtime, `DesktopGL`; a file of another profile is refused the same way.
- **Writing (D5).** `CasaEngine.Shaders` gets a public static `ProjectEffectCache`: `GetCachePath(projectRoot, sourceRelativePath)`, `Compile(projectRoot, sourceRelativePath, TargetPlatform)`, which compiles, writes the `.cfx` through a temporary file then a replacement, and returns the result with the logs, and `IsUpToDate(projectRoot, sourceRelativePath)`. The runtime has its own internal reader (`CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs`), because `CasaEngine.Shaders` does not reference the runtime and the runtime must not reference the compiler. A round-trip test (written by `ProjectEffectCache`, read by the runtime reader) keeps both in step.
- **Editor (D6).** `EditorProjectEffectService` (`CasaEngine.Editor/Runtime/`) compiles, when the project opens, every catalogued `.fx` whose cache is missing or stale. It watches the `.fx` and `.fxh` files under the project root (except `.cache/`, `.casaeditor/`, `bin/`, `obj/`) and compiles again the catalogued effects touched, directly or through a dependency listed in their `.cfx`. After a successful compilation it replaces the shared instance in the editor's game with `AssetContentManager.Replace<Effect>` on the game thread, so the next `Acquire` gets the new effect. A handle already held keeps the old effect (ADR-0037). A failure goes to the editor diagnostics, with file and line when `mgfxc` gives them.
- **Last good effect after a failure (D6b).** For each catalogued `.fx` effect the service holds a handle (`AssetHandle<Effect>`) on the last good instance, in the `AssetContentManager` of the game used by editing and Play. The handle is taken after the first successful load and moved after each successful `Replace`. While it is held, `CollectUnreferenced` does not release the instance and `Acquire` returns it from the memory cache without reading the file. A failed compilation, followed by a world change and an `Acquire`, still gives the last good effect. The `.cfx` on disk is stale, and only a load from disk, outside the editor or in another manager, refuses with the message of D4. Limit: if no good instance exists (a project opened with a `.fx` that does not compile), the `Acquire` raises the exception of D4.
- **Version control (D7).** The derived cache is ignored: `.cache/` in the `.gitignore` of the sample projects that have one, otherwise in the root `.gitignore` of the engine.
- **Records (D8).** This record holds D1 to D7. ADR-0288 gets a "See also" to this record; its decision is not rewritten.

## Consequences

- A game keeps its effect as editable text in its project; the editor compiles it on open and on every save, and the next acquisition gets the new code.
- The runtime loads a `.fx` asset only through a derived file that matches its sources. A project shipped without its `.cache/`, or edited outside the tooling, fails at load with a message that says what to do. A tool that writes a project calls `ProjectEffectCache.Compile` itself.
- ADR-0288 said that compiling the game's `.fx` into `.mgfxc` is the game's concern. This record adds a second path, inside the tooling; catalogued `.mgfxc` assets keep loading as before.
- Out of scope: compiling at load in the runtime and shipping `mgfxc` with a game; a command-line tool that rebuilds the cache without the editor; the built-in shaders, still compiled by `EditorShaderSourceHotReloadService`; replacing an effect already held by a handle (it takes the new code at the next acquisition); profiles other than `DesktopGL` and per-`defines` variants; a packaging (cook) step.
