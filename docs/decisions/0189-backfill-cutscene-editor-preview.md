# ADR-0189: Cutscene editor isolated world preview, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-preview-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-preview-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-02.md`

## Context

The plan (slice A of the cutscene editor) made opening a `.cutscene` show a preview of an isolated copy of a project world, with a transport bar (play, stop, restart, world choice), and play the real `CutsceneDirector` in it. It was closed on 2026-11-19 with the author's acceptance test accepted; the plan summary does not state whether it was merged (the triage report indicates merged into `main` and pushed). Its other decisions are recorded in ADR-0135. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P5**: Order of the choice of the preview world: choice remembered for this cutscene, then the world whose startup cutscene it is (`startup_cutscene_asset_id`), then `FirstWorldLoaded`, then the first world by file name.
- **P6**: The choice is remembered in `<project>/.casaeditor/cutscene-preview.editor.json`, by cutscene identifier; absent or unreadable file = empty settings (a log message for the second case).
- **E2**: T2.3: `PreviewWorldDriver.Rebuild(Func<World>)`, additive overload for a world coming from `LoadCopy<World>` then `LoadContent`; the current callers do not change.
- **E3**: T2.3: `CutscenePreviewSession` plays a copy of the asset obtained by `CutsceneAssetJsonSerializer.Save` then `Load`; the first step after a world rebuild is bounded to 1/30 s.
- **E4**: T2.4: the constructor `CutsceneAssetInspectorPanel(MGWindow)` is kept (without runtime, no preview); an overload additionally receives `GraphicsDevice`, `HostedEditorGameAdapter` and `IWindowInputSource`. The preview uses the front 2D camera (`UseFront2dCamera`) framed by `FocusBounds` on the set of entities.
- **E5**: T2.5: option `--cutscene-preview-play` (counts in `HasAutomation`); `--capture-delay` is counted from the start of playback; the diagnostics write the state, the reported actions, the entities of the preview world and the current world of the editor.
- **E6**: T2.1: `CutscenePreviewWorldResolver` (pure logic, no disk access) and `CutscenePreviewSettings` in `CasaEngine.EditorServices/Cutscenes/`; worlds identified by `Guid`; `FirstWorldLoaded` compared to the file name case-insensitively; only the key `startup_cutscene_asset_id` of the `.world` is read.
- **E7**: T2.2: `CutscenePreviewEffectHost` (`CasaEngine.EditorServices/Cutscenes/`): `Audio` null, its own `ScreenEffects` advanced by `Update(float)`, `AllowGameRequest` always `false`, one entry per action instance, "end requested" flag on `ChangeWorld`, a reset method at each playback.

## Consequences

- The preview world choice and its per-project persistence file are fixed by P5 and P6, and `<project>/.casaeditor/cutscene-preview.editor.json` becomes part of the editor's per-project data.
- The preview plays a copy of the asset in an isolated world, with an effect host that does not play audio and refuses game requests.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-preview-tasks.md`.
