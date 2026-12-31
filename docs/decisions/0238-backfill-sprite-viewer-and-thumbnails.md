# ADR-0238: Sprite viewer and engine-rendered thumbnails, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/sprite-viewer-and-thumbnails-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/sprite-viewer-and-thumbnails-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan covered a sprite viewer opened by double-clicking a `.sprite`, with an inspector that edits all of `SpriteData` and Sprite thumbnails rendered by the engine. All the SPRITE-* tasks are done (centralized asset document opening in `GameEditor`, `EditorDocumentKind.Sprite`, `EditorHistoryContextKind.Sprite`, `EditorPanelIds.SpriteAssetDocumentPrefix`, `ContentItemType.Sprite`, `ThumbnailCache` support for `Sprite`, automation diagnostics `AppendSpriteDiagnostics(...)`). The summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: SPRITE-SCOPE-002: there is no sprite thumbnail (default icon); the process creates a real thumbnail rendered by the engine, by extending the existing pipeline to `Sprite`, without disk storage as long as no persistent process is standard.
- **E3**: SPRITE-SCOPE-003: thumbnail cropped as close as possible to the sprite, through a real runtime scene/preview; the framing may be tightened from the rendered result, never replaced by a bitmap crop of the source texture.
- **E4**: SPRITE-SCOPE-004: saving a `.sprite` refreshes the open worlds that consume this sprite (runtime sprite components already present), beyond the viewer and the Content Browser.
- **E5**: SPRITE-ARCH-OBS-001: before the sprite viewer, introduce a declarative extension point or at least a centralized common factor for opening asset documents, so as not to add an ad hoc `TryOpen...`; preserve `EditorDocumentKind` and `ContextualDockPanelHost`.
- **E6**: SPRITE-ARCH-001: extract an asset document description (extension, document type, panel prefix, loading, panel creation, activation, title, diagnostics); the already supported types (Material, Particle, Animation2d, Entity, TileMap) are rewired onto it, `Sprite` is added by configuration.
- **E7**: SPRITE-DOC-002: add `Sprite` to `EditorDocumentKind` and `EditorHistoryContextKind`, plus the prefix `EditorPanelIds.SpriteAssetDocumentPrefix`, with history, dirty state, activation and disposal at the level of `Particle`, `Animation2d`, `TileMap`.
- **E8**: SPRITE-CB-003: `.sprite` becomes a dedicated type `ContentItemType.Sprite` (it was classified as `Animation`), with a dedicated label and icon; the double-click stays on the `FileOpened` event.
- **E9**: SPRITE-VIEW-004: the viewer loads a `SpriteData`, renders through the existing engine 2D path (runtime source rectangle and origin, never a bitmap crop), reopens the same logical document for the same sprite, with no debug overlay by default.
- **E10**: SPRITE-INSPECT-005: changes apply in memory on the loaded asset, the viewer refreshes after each significant edit; saving through `EditorAssetWriterService.SaveAsset(...)`, with a dedicated `EditorAssetSaveSource` if needed.
- **E12**: SPRITE-SAVE-007: `GameEditor.OnEditorAssetSaved(...)` recognizes `.sprite`; an external save reloads the concerned viewer; non-dirty state after saving; no other viewer refreshed; scope limited to the viewer and the thumbnails unless extended by SPRITE-SCOPE-004.
- **E13**: SPRITE-THUMB-008: `ThumbnailCache` supports `ContentItemType.Sprite`; dedicated renderer in `CasaEngine.Editor/ContentBrowser/Services/` on an engine 2D rendering path; framing rule to be defined explicitly after SCOPE-003; GPU on the main thread as for `Particle`.
- **E14**: SPRITE-THUMB-009: invalidation on `EditorAssetWriterService.AssetSaved` (through `GameEditor` and/or `ContentBrowserPanel`), rename/delete invalidations preserved, lazy generation at the next `GetOrRequest(...)`; a persistent cache would require a dedicated subtask.
- **E15**: SPRITE-AUTO-010: `GetAutomationStateSnapshot()` on the sprite document and `AppendSpriteDiagnostics(...)` in `GameEditor.CaptureAutomationDiagnostics()`, modeled on `Particle` and `TileMap` (block `Sprite document state:`).

## Consequences

- Sprite thumbnails are rendered by the engine and never produced by a bitmap crop of the source texture.
- Asset document opening in `GameEditor` goes through a centralized description rather than ad hoc `TryOpen...` methods; `.sprite` has its own `ContentItemType.Sprite`.
- Thumbnails are generated lazily and are not persisted on disk; a persistent cache would need a dedicated subtask.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/sprite-viewer-and-thumbnails-plan.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E6, only the routes are shared.** The shared description is the table of `AssetDocumentRoute` values (extension and opening function) in `GameEditor`; each asset type keeps its own `TryOpen...Asset` method with its panel creation, title and diagnostics.
