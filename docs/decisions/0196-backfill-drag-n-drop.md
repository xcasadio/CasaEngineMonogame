# ADR-0196: Extensible asset drag and drop architecture, decisions of the plan (backfill)

- **Status**: Superseded by [ADR-0224](0224-backfill-new-editor.md)
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/drag-n-drop-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/drag-n-drop-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan replaces the `if/else` of `GameEditorWorldControl.OnDrop()` with a Strategy / Registry architecture of asset drop handlers, reusable by any target control. The summary states that its eleven tasks are all ticked; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Strategy / Registry architecture for asset drag and drop, to respect Open/Closed: one handler per asset type, usable from any control (world editor, future prefab, tilemap and screen editors).
- **E2**: Contract `IAssetDropHandler` (`CasaEngine.EditorUI/DragAndDrop/IAssetDropHandler.cs`): `IReadOnlyList<string> SupportedExtensions`, `bool CanHandle(AssetInfo)`, `Entity CreateEntity(AssetInfo, CasaEngineGame)`.
- **E3**: `AssetDropHandlerRegistry`: `Register`, `FindHandler(AssetInfo)` (extension then `CanHandle`, first match), `CanHandle`; access through the static property `AssetDropHandlerRegistry.Instance` "to start with" (no injection through `EngineHost`).
- **E4**: `CreateEntity` does not add the entity to the world: the calling control decides.
- **E5**: Handlers: `EntityAssetDropHandler` (`.entity`, through `EntityReference.CreateFromAssetInfo`), `StaticModelAssetDropHandler` (`.staticModel`, `StaticModelComponent` with `StaticModelAssetId`, entity named after the file), `SpriteAssetDropHandler` (`.sprite`, `StaticSpriteComponent`), `Animation2dAssetDropHandler` (`.anim2d`, `AnimatedSpriteComponent`).
- **E6**: `DragOver` feedback in `GameEditorWorldControl`: `DragDropEffects.Copy` if `AssetDropHandlerRegistry.Instance.CanHandle`, otherwise `None`, `e.Handled = true`; `AllowDrop="True"` in the XAML.
- **E7**: Static helper `AssetDropHelper`: `ExtractAssetInfo(DragEventArgs)`, `HandleDragOver(DragEventArgs)`, `HandleDrop(DragEventArgs, CasaEngineGame)`.
- **E8**: Toolbox path: the `DragAndDropInfo` JSON stays unchanged until task 10, then goes through `IToolboxDropHandler` (`SupportedType`, `CanHandle(DragAndDropInfo)`, `CreateEntity(DragAndDropInfo)`), `ToolboxDropHandlerRegistry`, `EmptyEntityToolboxHandler` (type `Entity`) and `PlayerStartToolboxHandler` (type `PlayerStart`); `OnDrop()` becomes a pure dispatcher. The three `DragAndDropInfo*` files stay unchanged.
- **E9**: Centralised initialisation: `DragAndDropConfiguration.RegisterAllHandlers()` called at editor startup (`App.xaml.cs` or `EngineHost`, not settled in the plan).

## Consequences

- Asset drops are resolved by handler (extension then `CanHandle`, first match) and the calling control decides whether the created entity is added to the world.
- The registry is reached through the static `Instance` property; injection through `EngineHost` is not used.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/drag-n-drop-tasks.md`.
