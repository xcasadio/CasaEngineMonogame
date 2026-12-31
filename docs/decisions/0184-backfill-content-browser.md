# ADR-0184: Content Browser in the engine, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/content-browser.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/content-browser.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan covers a content browser in the style of Unity or Unreal, implemented in the engine with the existing MGUI controls. The summary says its 16 tasks are done; no branch or merge is stated. An internal inconsistency is noted in the summary: task 10 creates `ContentDragHandler.cs`, the final schema names `DragDropManager.cs`. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: The Content Browser (inspired by Unity and Unreal) is implemented in the game engine with the existing MGUI controls, not in MGUI itself.
- **E2**: Control mapping: tree `MGTreeView`, grid `MGUniformGrid` + `MGImage` + `MGTextBlock`, detailed list `MGListView<T>`, splitter `MGGrid` + `MGGridSplitter`, search `MGTextBox`, menus `MGContextMenu`, tooltips `MGToolTip`, layout `MGDockPanel`.
- **E4**: Composed by hand on the engine side: breadcrumb (`MGStackPanel` + `MGButton`), in-place renaming (`MGTextBox` overlay), tile view through `MGUniformGrid` for lack of a WrapPanel.
- **E5**: Structure `ContentBrowser/` (Models, Views, Controls, DragDrop, Services); model `ContentItem` (`INotifyPropertyChanged`, type deduced from the extension, enum `ContentItemType`); common interface `IContentView` implemented by `GridView` and `DetailView`.
- **E6**: Drag-and-drop through `MGElement.DoDragDrop`: `Move` effect by default, `Copy` with Ctrl, dropping a folder into itself or into a sub-folder forbidden, and at the same location.
- **E7**: File operations through `FileOperationService` (create, delete, rename, move, copy, import) with model update, errors in a modal `MGWindow` window, `FileSystemWatcher` for external changes.
- **E8**: Thumbnail cache `ThumbnailCache`: LRU of about 500 entries, asynchronous loading with placeholder, 128x128 thumbnails for textures, lazy loading of visible items, invalidation by `FileSystemWatcher`.
- **E9**: Public API: `ContentBrowserConfig`, `ContentBrowserEvents` (`FileSelected`, `FileOpened`, `FileDeleted`, `FileRenamed`, `FileMoved`, `SelectionChanged`) and context menu extension through `RegisterContextMenuExtension`.

## Consequences

- The Content Browser lives in the engine and depends on existing MGUI controls only; MGUI itself is not changed by this plan.
- File operations, thumbnails and external change detection are centralized in `FileOperationService`, `ThumbnailCache` and `FileSystemWatcher`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/content-browser.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E2 and E4, the grid.** The grid view is a `VirtualizingWrapPanel` (`ContentBrowser/Views/GridView.cs`), not an `MGUniformGrid`.
- **E5, no `DragDrop` folder.** The drag and drop code is in `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`.
- **E8, thumbnail size.** The default thumbnail size is 96 pixels (`ContentBrowserConfig.ThumbnailSize`), not 128.
