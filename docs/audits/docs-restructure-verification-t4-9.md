# Documentation restructure: verification against the code, t4-9

Verified against `6d3557a9`.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| editor-remote-control.md | Implemented | every command of the table, CLI options and exit codes, limits (4 clients, 10 min idle, 1 MiB, 500 assets), security, automation flags | 1 wording (history phrasing) | 0 | 0 |
| gameplay-csproj-scaffolding.md | Partial | scaffolder, props regeneration, settings wiring, first build, content browser exclusions | 6 | Phase 2 NuGet, engine comparison, open risks | 0 (1 in design notes) |
| play-in-editor.md | Implemented | states, shortcuts, session controller, reload, smoke scenario | 4 | follow-ups (frame-step etc.) | 0 |
| editor-message-boxes.md | Implemented | queue, helpers, 11 document kinds, quit and project-switch flows | 1 | 0 | 2 |
| asset-documents.md | Implemented | preview kinds, texture and static model documents, world writer, automation options | 1 | 0 | 0 |
| editor-2d-viewport.md | Implemented | modes, controller, grid, gizmo constraint, persisted state | 4 | 0 | 0 |
| audio-mixer-panel.md | Implemented | banners, history, mute/solo, close/reload | 1 | 0 | 1 |
| editor-history.md | Implemented | service, stacks, content browser operations | 2 | 0 | 0 |
| editor-input-routing-architecture.md | Implemented | router, view manager, UI runtime contract | 4 | migration rules removed | 0 |
| viewport-camera-controls.md | Implemented | keys, defaults, thresholds | 0 | 0 | 0 |
| editor-workspace-layouts.md | Implemented | default layout, layout file, world open flow | 4 (table of kinds rewritten) | 0 | 0 |
| editor-preferences.md | Implemented | keys, defaults, bounds, store delay, panel | 1 | 0 | 0 |
| audio-profiler-panel.md | Implemented | thresholds, timings, menu entry | 1 | 0 | 0 |

## editor-remote-control.md

- Corrected: "The other flags are unchanged" / "Behaviour changes" -> current-state wording; "is no longer reachable" -> "is not reachable" (history phrasing only).
- Confirmed: every command name registered in `CasaEngine.Editor/Remote/*Commands.cs`, `CliApp` exit codes, `CliArguments` timeout default 120 s, `EditorRemoteServer.MaxClients = 4`, `EditorRemoteControl.IdleTimeout` 10 min, `RemoteProtocol.MaxMessageBytes` 1 MiB, `MaxListedAssets = 500`, `MaxPropertyTextLength = 4096`, discovery and capture paths, administrator refusal, deny rule for network SID, MCP `editor_connection` and 5 s refresh, `Kept '...'` log.
- Not read line by line: the long symbolic-link / trailing-dot / 8.3 short-name paragraphs of "Limits" (they describe ADR-0093 A3 edge cases; the reparse-point and path checks exist in `EditorRemoteValidation` and `EditorRemoteAssetCreation`, the 8.3 detail was not traced).
- History removed: none beyond the wording above.

## gameplay-csproj-scaffolding.md

- Corrected: "`CreateProject` generates no csproj" (state table) -> it calls `EditorGameplayProjectScaffolder.Scaffold` (`EditorProjectAuthoringService.cs`).
- Corrected: csproj sample had `Reference ... HintPath=` attributes and no `RootNamespace` -> nested `<HintPath>`/`<Private>` elements and `<RootNamespace>` (`BuildCsproj`).
- Corrected: `SampleProxy` described as "empty overrides + Clone" -> the seven overrides are named (`BuildSampleProxy`).
- Corrected: sln GUID "stable" -> `Guid.NewGuid()` at scaffolding (`BuildSolution`).
- Corrected: content browser exclusions "to add" -> already `bin`, `obj`, `.git`, `.casaeditor`, `.vs` (`ContentBrowserConfig.ExcludedDirectories`).
- Corrected: "Launcher loads `GameplayDllName` directly" -> `AssemblyManager.Load` with the default `Assembly.LoadFile` loader.
- Moved: positioning table, Phase 2 (NuGet), prerequisites, open risks, manual end-to-end scenario -> `gameplay-csproj-scaffolding-design-notes.md`.
- Unverified (in the design notes): the comparison table of Unity / Godot / Stride / Flax, which describes other engines.
- History removed: the "Découpage en tâches (Phase 1)" list and its dated status block (2026-08-19).

## play-in-editor.md

- Corrected: "`GameplayCsprojName` (nouveau, optionnel)" / "`GameplayDllName` (existant)" -> neutral wording.
- Corrected: "UI screens MGUI du jeu ne sont pas encore hébergés" -> `EditorSimulation` has `UseExternalViewManagement = true`, so `GameManager.OpenFirstScreen` opens nothing (`GameplayExecutionPolicy.cs`, `GameManager.cs`).
- Added (code truth missing from the document): audio voices are paused, and stopped on Stop, except bus `Editor` (`EditorPlaySessionController.SetPaused`, `StopSession`).
- Corrected: Launcher -> "runtime standalone ... `AssemblyManager`".
- Moved: "Suites possibles" -> `play-in-editor-design-notes.md`.
- History removed: "validé sur SampleProject et RPGDemo", the NullReferenceException crash narrative, "désormais" notes on `TimeScale` and the physics debug renderer.

## editor-message-boxes.md

- Corrected: "as before for screens" removed from the automation exit sentence.
- Confirmed: `EditorMessageBoxes` labels and default/cancel indexes, `EditorMessageBoxQueue`, the eleven kinds in `GameEditor.CreateXxxSavableDocument`, titles `Close <Kind>`, `Quit`, `Open Project`, `Open World`, `UseWindowsForms`.
- Unverified: whether un-validated text typed in a field counts as a change (except cutscene and audio mixer); the behaviour of open documents after `Reset Layout` / `Load Layout`. Neither was traced panel by panel.

## asset-documents.md

- Corrected: the list of engine formats without a document now includes `.retargetProfile` (`AssetPreviewClassifier` excludes it, `GetAssetDocumentRoutes` has no route for it).
- Confirmed: classifier extensions, 8 KiB sniff, 400 lines, 8192 square map, sampler keys, `EditorWorldWriter.SaveWorld(World, IReadOnlyList<Entity>)` exceptions, both automation options, `panel_asset_preview_` prefix.

## editor-2d-viewport.md

- Corrected: navigation section lacked the user preferences (`pan_speed` 0.1 to 10, `zoom_steps_per_notch` 1 to 5, `InvertY`, ADR-0091) -> added.
- Corrected: the drift bound (a formula) -> what the controller documents (at most one texel per notch).
- Corrected: "Limitation connue" now cites `SCREEN_SCALE_FACTOR = 25` and `Camera2dComponent.DefaultDistance = 500`.
- Corrected: persisted file content stated as 2D state only (`EditorViewportViewState`).
- History removed: "mode historique", "il ne l'était pas non plus avant", "strictement inchangé".

## audio-mixer-panel.md

- Corrected: "Closing a modified tab asks no confirmation" -> it asks (kind `Audio Mixer`, `CreateAudioMixerSavableDocument`, see editor-message-boxes.md).
- Unverified: that the faders (`MGSlider`, MGUI) allocate on each change and that an MGUI fix is pending.

## editor-history.md

- Corrected: the context list (5 entries) -> the 15 values of `EditorHistoryContextKind` grouped by role; added `IsSuspended`.
- Corrected: "now uses" wording.
- Not verified one by one: the grouping examples (gizmo drag, multi-property resize) and the content-browser trash behaviours beyond the existence of `FileOperationService`, `ContentBrowserTrashService`, `ReversibleFileOperation`.

## editor-input-routing-architecture.md

- Corrected: "Target Architecture" title and tense -> current architecture.
- Corrected: `WindowInputSnapshot` has `FrameId`, `KeyboardState`, `MouseState` (no gamepad, no separate wheel fields); `ViewInputContext` gains `FrameId` and `ScreenBounds`; `IUIViewRuntime.IsPointerCaptured` added.
- Removed: "Migration Rules" (steps of a finished migration) and "Success Criteria".
- Not verified: the "Must not" lists of the responsibility split are design rules; only `WorldViewportPanel` not polling `Keyboard.GetState()` / `Mouse.GetState()` was checked (confirmed). `ContentBrowserPanel` and `GridView` do poll `Keyboard.GetState()`; the document does not claim otherwise for them.

## viewport-camera-controls.md

- Confirmed: keys (`ViewportCameraNavigation`), defaults (`WheelStepRatio` 0.1, `MinWheelStep` 0.5, `FlySpeedWheelFactor` 1.25, 0.1 to 1000, drag threshold 4 px, 45 degrees per second), gizmo keys W/E/R and 4.
- Not verified: the selection rules (click on release, Ctrl or Shift adds) and the Limits bullets were not traced.

## editor-workspace-layouts.md

- Corrected: only three documents were listed -> table of the registered `ContextualPanelDefinition` per `EditorDocumentKind` (`GameEditor.cs`), with `Animation2d`, `Cutscene`, `Entity`, `Sprite`, `Particle`, `TileMap`; `AnimationClip` and `AudioMixer` have no contextual panel.
- Corrected: `Toolbox` is not "empty state" for Sprite, Particle, TileMap (toolbox registered).
- Corrected: world-open flow gains load-before-clear and game mode edits discard (`OpenWorldAsset`); button labels `Save` / `Don't Save` / `Cancel` instead of Oui / Non / Annuler.
- Removed: "n'utilise plus", "est maintenant stable", "a ete faite par build cible" (history and validation narrative).

## editor-preferences.md

- Added: a `version` other than 1 warns and reads known keys (`EditorPreferencesSerializer`).
- Confirmed: keys, defaults, bounds (`EditorPreferenceBounds`), `WriteDelaySeconds = 1.0`, automation temp file, `Reset to defaults`.

## audio-profiler-panel.md

- Corrected: "Limits" referred to an open question O24 about an editable mixer -> link to audio-mixer-panel.md, which exists.
- Corrected: texts "only when a value changes by at least 0.1 dB" -> "only when a displayed value changed" (`AudioProfilerModel`, no 0.1 dB threshold found).
- Confirmed: thresholds -12 / -3 dBFS, -60 floor, -90 "-inf", 1.5 s hold, 20 dB/s, 0.25 s text interval, `SoftwareMixer.BusCapacity = 32`.

## Decisions without ADR

- `gameplay-csproj-scaffolding.md` (principles, still stated in the main document as current behaviour, so not dropped): "the gameplay csproj is generated once and owned by the user; `CasaEngine.EnginePath.props` is the only file the editor may rewrite; the csproj references the editor installation DLLs (`CasaEngine`, `MonoGame.Framework`, `Newtonsoft.Json`) with `Private=false`". `rg` on `docs/decisions` for `EnginePath` and `scaffold` found no ADR. An ADR should record it.
- `gameplay-csproj-scaffolding-design-notes.md`: "choice of the Godot/Stride model (user-owned csproj, NuGet in phase 2)" is kept in the design notes; no ADR either.

## Index lines

- [editor-remote-control.md](../editor/editor-remote-control.md) — Drive a running editor from the `casa-editor` CLI or the `casa-editor-mcp` MCP server: commands, rules, automation flags, security, limits.
- [gameplay-csproj-scaffolding.md](../editor/gameplay-csproj-scaffolding.md) — Gameplay Visual Studio project generated by `CreateProject`, engine path props, settings wiring and first build.
- [gameplay-csproj-scaffolding-design-notes.md](../editor/gameplay-csproj-scaffolding-design-notes.md) — Design only: NuGet migration (phase 2), engine comparison and open risks of the gameplay scaffolding.
- [play-in-editor.md](../editor/play-in-editor.md) — Play / Pause / Stop on a serialized copy of the world in the editor viewport, with script rebuild and hot reload.
- [play-in-editor-design-notes.md](../editor/play-in-editor-design-notes.md) — Design only: possible Play-in-Editor follow-ups (frame-step, eject camera, source watcher, play from here).
- [editor-message-boxes.md](../editor/editor-message-boxes.md) — MGUI message boxes of the editor and the save-before-losing-changes flows for every modified document.
- [asset-documents.md](../editor/asset-documents.md) — Read-only preview tab, `.texture` and `.staticModel` documents, offline world writer and their automation options.
- [editor-2d-viewport.md](../editor/editor-2d-viewport.md) — 2D orthographic mode of the world viewport: camera, navigation, grid, XY gizmo, persisted state.
- [audio-mixer-panel.md](../editor/audio-mixer-panel.md) — Editable mixer document for `.audioMixer` assets: faders, mute, solo, effects, sends, undo and live application.
- [editor-history.md](../editor/editor-history.md) — Global undo/redo: one history stack per authoring context, grouping, dirty state, content browser operations.
- [editor-input-routing-architecture.md](../editor/editor-input-routing-architecture.md) — Input model shared by game views, editor viewports and MGUI: raw snapshot, `InputRouter`, per-view contexts.
- [viewport-camera-controls.md](../editor/viewport-camera-controls.md) — Mouse and keyboard controls of the 3D viewport camera, following Unreal's perspective viewport.
- [editor-workspace-layouts.md](../editor/editor-workspace-layouts.md) — Fixed editor shell and contextual Hierarchy / Inspector / Toolbox panels per active document.
- [editor-preferences.md](../editor/editor-preferences.md) — Per-user mouse and camera preferences file, keys, defaults, bounds and the preferences panel.
- [audio-profiler-panel.md](../editor/audio-profiler-panel.md) — Read-only Audio panel with backend statistics and per-bus level meters.
