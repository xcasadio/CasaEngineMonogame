# Architecture Entry Points

> **Status:** Implemented
> **Verified against:** `6ca39ee7d`
> **Verification:** code, build
> **Summary:** Map of the existing code the UI screen editor sits on: asset catalog and project session, serialization patterns, panels and view hosts, the MGUI XAML parser, and the CasaEngine runtime UI.
> **Code:** `CasaEngine.EditorServices/`, `CasaEngine.Editor/Controls/`, `CasaEngine/Framework/UI/`, `MGUI/MGUI.Core/UI/XAML/`

The layers of the screen editor itself are described in [architecture.md](architecture.md). This document lists the surrounding code that the screen editor uses or draws inspiration from.

## 1. Overview

The screen editor sits between two sets of code:
- the CasaEngine authoring chain for assets, project sessions and editor views
- the MGUI runtime stack for XAML parsing, control instantiation and display

Split of responsibilities: the editing document is the source of truth, the preview is rebuilt from it, XAML stays the persistence format.

## 2. Asset and project on the CasaEngine side

### Asset registry
- `CasaEngine/Framework/Assets/AssetCatalog.cs`: global registry of `AssetInfo` (queried by `GameEditor.TryLoadUIScreenAsset` through `AssetCatalog.GetByFileName` to find the name, id and file of the screen asset)
- `CasaEngine/Framework/Assets/AssetInfo.cs`: asset metadata (identifier, name, file, type)
- `CasaEngine.EditorServices/EditorAssetCatalogService.cs`: editing facade over the catalog; static events `AssetAdded`, `AssetRemoved`, `AssetRenamed`, `AssetCleared`
- `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`: the screen asset itself (JSON keys in [architecture.md](architecture.md) section 2.1). Registered with the asset loader in `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs` (`AssetLoader<UIScreenAsset>`). Extension `.uiscreen` (`Constants.FileNameExtensions.UIScreen`)

### Project session
- `CasaEngine.EditorServices/EditorProjectAuthoringService.cs`: `LoadProject`, `ClearProject`, `CreateProject`, `SaveProject`
- `CasaEngine.EditorServices/EditorProjectSession.cs`: holds the path of the current project (`CurrentProjectFilePath`) and nothing else. Loading and saving are in `EditorProjectAuthoringService`
- `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`: project configuration

## 3. Asset serialization

- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`: polymorphic dispatcher `TrySerialize()` to the asset serializers; `SaveUIScreenAsset` writes the `UIScreenAsset` envelope (`source_xaml_file`, `theme_name`, `preview_resolution`, `resource_files`, and the optional fields `design_time_data_file`, `is_modal`, `default_focus`, ... when they are set). No code path of the screen editor calls it to write a `.uiscreen`: `UIScreenWorldAttachmentFileWriter` replaces the `world_attachments` key of the file, with `SaveUIScreenWorldAttachments` (D24 in the [review](../../audits/retrodoc-review-ui-screens.md))
- `CasaEngine.EditorServices/EditorAssetWriterService.cs`: writing an asset to disk (`SaveAsset`, `SaveDocument`)
- `CasaEngine.EditorServices/EditorJsonSaveHelper.cs`: value serialization helpers (`SaveObjectBase`, `SaveAssetInfo`, `Rectangle`, `Point`, `Size`)
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`: recursive serialization of an authoring tree (entities), a pattern close to the `UIScreenDocument` / `UIScreenNode` tree

The XAML of the screen is not written by these classes but by `UIScreenDocumentFileWriter` (see [architecture.md](architecture.md) section 2.3).

## 4. View hosts

The preview panel of the screen editor (`UIScreenPreviewPanel`) goes neither through a `RenderView` nor through `ViewManager`: it builds an MGUI window in the `MGDesktop` of the main editor window (`_window.GetDesktop()`). The following types serve the 3D viewports and the runtime, not the screen preview:

- `CasaEngine/Framework/Rendering/RenderView.cs`, `ViewManager.cs` (view registry: `CreateView`, `Add`, `Remove`, `SetActive`, ...), `IViewHost.cs` (view host contract)
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs`: MGUI host of a world view and of its overlays
- `CasaEngine.Editor/Runtime/EditorViewContext.cs`: per-view state (`ViewId`, `RenderView`, `World`, `Camera`, `Surface`, `Gizmo`, `Grid`, ...)

## 5. Editor panels

Panels of the screen editor (`CasaEngine.Editor/Controls/`): `UIScreenPreviewPanel`, `UIScreenHierarchyPanel`, `UIScreenInspectorPanel`, `UIScreenToolboxPanel`.

- `CasaEngine.Editor/GameEditor.cs`: opening a screen asset (`TryOpenUIScreenAsset`, routed for the `.uiscreen` and `.screen` extensions by `AssetDocumentRoute`), panel creation, shared selection, per-screen history stacks, saving
- `CasaEngine.Editor/Controls/ContentBrowserPanel.cs`: folder navigation; events `FileSelected`, `FileOpened`, `FileDeleted`, `FileRenamed`, `FileMoved`, `SelectionChanged`
- `CasaEngine.Editor/Controls/EntitiesPanel.cs`: hierarchical tree of the world, a pattern comparable to `UIScreenHierarchyPanel`
- `CasaEngine.Editor/EditorDocumentKind.cs` (`UIScreen`) and `CasaEngine.Editor/Workspaces/EditorPanelIds.cs` (`UIScreenDocumentPrefix`): identity of a screen document in the editor

## 6. XAML parsing and MGUI runtime (`MGUI/` submodule)

- `MGUI/MGUI.Core/UI/XAML/XAMLParser.cs`: XAML parser to runtime objects; `LoadRootWindow(MGDesktop, string | XamlDocumentSource, ...)` is what `UIScreenPreviewBuilder` calls; `LoadPreview`, `ParseWindowDefinition`, `ParseElementDefinition`
- `MGUI/MGUI.Core/UI/XAML/XamlDocumentSource.cs`: XAML document source (`FromString`, `FromFile`, `FromStream`)
- `MGUI/MGUI.Core/Tooling/UIToolingService.cs`: exposes `LoadPreview()` around the parser; the screen editor does not use it for its preview (`GameEditor` only calls `GetStableDiagnosticId`)
- `MGUI/MGUI.Core/UI/MGXAMLDesigner.cs`: existing MGUI designer; not used by the CasaEngine screen editor (no reference outside MGUI)
- `MGUI/MGUI.Core/UI/XAML/Controls.cs`, `ThemeDefinitionLoader.cs`, `ControlTemplateLoader.cs`: XAML definitions, loading of themes and templates
- `MGUI/MGUI.Core/UI/DataBinding/XamlBindableBase.cs` (class `XAMLBindableBase`): base of the objects that support XAML bindings
- `MGUI/MGUI.Core/UI/MGResources.cs`: resources, including `LoadThemesFromXaml`

## 7. CasaEngine runtime UI

- `CasaEngine/Framework/UI/UIRoot.cs`: per-view MGUI runtime root (`Desktop`, `ScreenStack`, `PushScreen`, `PopScreen`, `RemoveScreen`)
- `CasaEngine/Framework/UI/ScreenStack.cs`: screen stack (layers, modal)
- `CasaEngine/Framework/UI/IUIScreen.cs`: runtime contract of screens
- `CasaEngine/Framework/UI/GameScreenManager.cs`: manager of screen transitions and factories
- `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs`: `Load(MGDesktop, UIScreenAsset, assetFilePath)` and `Load(MGDesktop, XamlDocumentSource, themeName)`, runtime loading of a XAML screen
- `CasaEngine/Framework/UI/XamlUIScreenBase.cs`, `UIScreenBase.cs`, `DataDrivenScreen.cs`: bases of runtime screens built from an asset

## 8. Where the screen editor code lives

- `CasaEngine` (runtime): `UIScreenAsset`, `UIScreenLoader`; nothing of the document editing
- `CasaEngine.EditorServices/ScreenEditor/`: document, parser/serializer, session, commands, selection, preview builder, registries
- `CasaEngine.Editor`: panels, `GameEditor`
