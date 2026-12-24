# Architecture

> **Status:** Partial
> **Verified against:** `531d3c42`
> **Verification:** manual check missing
> **Summary:** Layered architecture of the UI screen editor: screen asset, document model, XAML parser/serializer, preview builder, editor services and MGUI panels, with the allowed and forbidden dependencies. The deferred V1 decisions are in the design notes.
> **Code:** `CasaEngine.EditorServices/ScreenEditor/`, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine.Editor/Controls/UIScreen*Panel.cs`

Decisions: see [ADR-0016](../../decisions/0016-ui-screen-editor-v1.md). Deferred V1 decisions: [architecture-design-notes.md](architecture-design-notes.md). The user-facing guide is [ui-screens-editor.md](../ui-screens-editor.md). The review of this system is [retrodoc-review-ui-screens.md](../../audits/retrodoc-review-ui-screens.md).

## 1. Architectural goal

The screen editor edits MGUI screens in CasaEngine without making the MGUI runtime instances the source of truth.

The central principle:
- the **Screen Document Model** holds the editable state
- the **runtime preview** is rebuilt from the document
- the **XAML serialization** is the main exchange format with the disk
- the **Editor UI** and the **Editor Services** manipulate the document, never the runtime tree as business truth

## 2. Layers

### 2.1 Screen Asset

Type: `UIScreenAsset` (`CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, in the runtime project `CasaEngine`, because the runtime also loads this asset).

Responsibility:
- represent a screen as a CasaEngine asset
- reference the XAML source file and the minimal editing metadata
- fit in the asset catalog and in the open/save/reload cycle of the project

Content (JSON keys read by `UIScreenAsset.Load`): `source_xaml_file` (`SourceXamlFile`), `theme_name` (`ThemeName`), `preview_resolution` (`PreviewResolution`, default 1920x1080), `resource_files` (`ResourceFiles`), `design_time_data_file` (`DesignTimeDataFile`, read by the editor only). It also carries the data-driven screen fields (commands, focus, fonts, modal) read by `DataDrivenScreen`; they do not concern editing, except `ui_animations` and `input_commands` (ADR-0345): the editor keeps them on save and the preview can play a declared animation.

This layer does not contain the editable screen tree nor the preview logic, and does not depend on the MGUI runtime controls.

### 2.2 Screen Document Model

Namespace `CasaEngine.EditorServices.ScreenEditor.DocumentModel`.

Responsibility:
- represent the source of truth of the screen in memory on the editor side
- store the node hierarchy, the properties, the stable ids and the design-time metadata

Types: `UIScreenDocument` (root `Root`, `Resources`, `FindNode`), `UIScreenNode`, `UIScreenPropertyValue`, `UIScreenBindingValue` (`{Binding Path}` expression), `UIScreenResourceEntry`, `DocumentNodeId` (record struct around a `Guid`), `UIScreenDesignFlags`, `UIScreenSemanticSnapshot`.

This layer references neither `MGElement`, nor `MGWindow`, nor an editor view, nor the preview host (no MGUI `using` in `DocumentModel/`).

### 2.3 XAML Serializer / Parser

Namespace `CasaEngine.EditorServices.ScreenEditor.Xaml`.

Responsibility:
- `UIScreenXamlParser`: MGUI XAML to `UIScreenDocument` (`Parse`, `ParseFile`)
- `UIScreenXamlSerializer`: `UIScreenDocument` to XAML (`Serialize`). The parser keeps the source `XDocument` and the starting formatting in the document, and serialization fixes that tree in place: comments, namespace declarations and whitespace that were not touched are preserved (`UIScreenXamlSourceWriter`)
- `UIScreenValidator`: document validation (`Validate` returns `UIScreenValidationError` items). No `.cs` file other than its own references it: it is not called by the editor, by the session or by the tests found in the repository
- writing to disk is done by `UIScreenDocumentFileWriter.Write` (namespace `Session`): it replays the original bytes if the document did not change semantically (`UIScreenSemanticSnapshot`), otherwise it serializes and puts the original BOM back

This layer does not store the current editing state nor the runtime preview.

### 2.4 Runtime Preview Adapter

Type: `UIScreenPreviewBuilder` (`Preview/`).

Responsibility:
- `CreatePreviewMarkup`: serializes the document and, if the root is not a `Window`, wraps it in a preview `Window` (1280x720 by default)
- `Build` / `BuildWithMapping`: loads this XAML through `XAMLParser.LoadRootWindow`; `BuildWithMapping` also returns `DocumentNodeId -> MGElement`, naming every element `_cse_<guid N>` (`NodeIdNamePrefix`)
- with a `UIScreenAsset`, loads the design-time data file (ADR-0038) and sets it as the `WindowDataContext`; an error is returned through `designTimeDataError` without throwing
- in design time (`UIDesignModeContext.IsDesignTime`), injects a sample text (`UIScreenMockDataContext`) into `TextBlock` and `TextBox` elements with no text, and into every `Button` that has no child element: for a `Button`, the injection overwrites the `Content` attribute even when it is set (`UIScreenPreviewBuilder.InjectMockData`). A button that has `Content="Play"` is shown as `(btnPlay)` in the preview once design time is on (observed in the editor; D28 in the [review](../../audits/retrodoc-review-ui-screens.md))

The flag is set by `UIDesignModeContext.EnterDesignTime()`, called by `UIScreenPreviewPanel.RefreshPreviewOnly` and `LoadDocumentDirectly` after they build the preview, and not by `LoadAsset`. `ExitDesignTime` has no caller. The flag is static and global, and `EnterDesignTime` runs after the build: the first rebuild of the session has no mock data, and every build after it has, including the `LoadAsset` of another screen opened later.

This layer does not modify the document and is not a second source of truth. The node -> runtime control mapping is only a preview index.

### 2.5 Editor Services

Namespace `CasaEngine.EditorServices.ScreenEditor`, with no UI control.

- `UIScreenEditorSession` (`Session/`): current asset, XAML path, `Document`, `IsDirty`, `SelectedNodeId`, `PreviewMarkup`, `DesignTimeDataContext`, `LastErrorMessage`; `Open`, `Reload`, `Save`, `UpdateDocument`, `SetSelection`. It produces preview text only, no MGUI window. In the repository only tests (`CasaEngine.Tests/ScreenEditor`) use it: the editor panels do not (see 2.6)
- `UIScreenSelectionService` (`Selection/`): single and multiple selection (`Select`, `AddToSelection`, `RemoveFromSelection`, `ToggleSelection`, `SetMultiSelection`) and the `SelectionChanged` / `MultiSelectionChanged` events
- `UICommandStack` (`Commands/`): wraps an `EditorHistoryStack` (`BeginTransaction`, `CommitTransaction`, `Execute`, `Undo`, `Redo`); `IUIScreenCommand` commands: `AddNodeCommand`, `RemoveNodeCommand`, `DuplicateNodeCommand`, `PasteNodeCommand`, `MoveChildCommand`, `RenameNodeCommand`, `SetPropertyCommand`, `ApplyConstraintCommand`, `CompositeCommand`
- registries: `UIControlRegistry` (toolbox), `UIPropertyRegistry` (inspector), `UIScreenNodeFactory`, `UIScreenTemplateLibrary`, `UIScreenNodeNames`, `DesignConstraint`

### 2.6 Editor UI

Project `CasaEngine.Editor`, `Controls/`: `UIScreenHierarchyPanel`, `UIScreenInspectorPanel`, `UIScreenPreviewPanel`, `UIScreenToolboxPanel`. `GameEditor` links them (shared selection `UIScreenSelectionService`, one `UICommandStack` per screen panel, created on an `EditorHistoryContext` of the `UIScreen` kind).

The preview panel itself holds the current document: it loads the asset, parses the XAML (`UIScreenXamlParser`), rebuilds the preview (`BuildWithMapping`), watches the `.uiscreen` and XAML files to reload, and saves through `TrySaveDocument` (`UIScreenDocumentFileWriter`, same guarantees as `UIScreenEditorSession.Save`, and `UIScreenWorldAttachmentFileWriter` for the attachments to the world). The document does not depend on its preview: when the preview cannot be built, for instance for a value MGUI refuses, the panel shows the error and keeps the document, which can still be undone and saved. A document that cannot be serialized (no root node) makes `TrySaveDocument` return false with a message.

This layer does not persist the XAML itself outside `UIScreenDocumentFileWriter`, and acts on the document through the `UICommandStack` commands.

## 3. Dependencies

Target graph:

- `Screen Asset` -> no dependency on the other layers of the screen editor
- `Screen Document Model` -> no dependency on the MGUI runtime nor on the UI
- `XAML Serializer / Parser` -> depends on `Screen Document Model`
- `Runtime Preview Adapter` -> depends on `Screen Document Model` and on the serializer (`UIScreenPreviewBuilder` takes a `UIScreenXamlSerializer`), plus MGUI (`MGDesktop`, `XAMLParser`)
- `Editor Services` -> depend on `Screen Asset`, `Screen Document Model`, parser/serializer, preview adapter
- `Editor UI` -> depends on the Editor Services

```text
Screen Asset
Screen Document Model
    ^            ^
    |            |
XAML Serializer  Runtime Preview Adapter
          ^      ^
           \    /
         Editor Services
               ^
               |
            Editor UI
```

Forbidden:
- `Screen Document Model` -> MGUI runtime or Editor UI
- `Screen Asset` -> Runtime Preview Adapter
- `Editor UI` -> MGUI runtime controls as editing source of truth
- `Runtime Preview Adapter` -> Editor UI

The rule "the Editor UI does not call the serializer to mutate the document" holds in the code read. The only uses of the parser and the serializer in the editor UI are: `UIScreenPreviewPanel` (parser to load; the serializer is handed to `UIScreenDocumentFileWriter.Write` to save), `GameEditor` (`Serialize` of a temporary document to put nodes on the clipboard as XAML text, `Parse` of the clipboard text before `PasteNodeCommand`). None of them mutates the current document. No tool of the repository (no architecture test found) enforces the rule.

Consequences:
- a click in the preview does not modify a runtime control: the preview selects a `DocumentNodeId`
- every save goes through the document then through the serializer

## 4. Flows

### 4.1 Opening (preview panel)
1. the user opens a `UIScreenAsset`
2. the source XAML is resolved and parsed into a `UIScreenDocument`
3. the preview panel becomes the owner of the current document
4. the preview is rebuilt (`BuildWithMapping`), hierarchy and inspector display the document; a failed build shows the error in place of the preview and keeps the parsed document

### 4.2 Editing
1. the action comes from the hierarchy, the inspector or the preview
2. it becomes a command executed on the `UICommandStack`, which modifies the document
3. `GameEditor.RefreshScreenPanelsAfterCommand` reloads the whole preview from the document (`LoadDocumentDirectly`)

Exception for a property edit in the inspector (`UIScreenInspectorPanel.PropertyModified`): `UIScreenPreviewPanel.TryApplyPropertyUpdate` applies the value directly to the `MGElement` of the preview through `MGElementPropertyApplier` (`Opacity`, `IsVisible`, `IsEnabled`, `Width`, `Height`, `Text` of an `MGTextBlock` or `MGTextBox`, `WrapText`, `FontSize`, `IsChecked`, `Orientation`, `SourceName`). If the property or the element is not supported, the preview is rebuilt (`RefreshPreviewOnly`). The document stays the source of truth in both cases.

Interaction rules:
- a preview drag (move or resize) produces a single command at the end of the drag (`UIScreenPreviewPanel.OnPreviewDragEnd` then `GameEditor.OnScreenNodeMoveRequested` / `OnScreenNodeResizeRequested`; the resize is a `CompositeCommand` "Resize")
- a text entry in the inspector is grouped into one transaction (`BeginTransaction` / `CommitTransaction` in `UIScreenInspectorPanel`)
- the other changes (property, rename, delete, duplicate, paste) are a single command executed immediately

### 4.3 Saving
1. the current document is retrieved
2. `UIScreenDocumentFileWriter` prepares then writes the XAML (see 2.3); in the panel, `UIScreenWorldAttachmentFileWriter` first prepares the `.uiscreen` when `UIScreenDocument.WorldAttachments` changed, and it is written before the XAML
3. the session or the panel goes back to not dirty if the write succeeds

In the editor, Ctrl+S and File > Save call `GameEditor.RequestSaveProject`, which asks before overwriting a screen that another program changed; `SaveCurrentProject` then writes the modified screen documents first (`SaveDirtyScreenDocuments`, with the other modified asset documents), then the current world and the asset catalog. The `.uiscreen` is written only when its attachments to the world changed, and only its `world_attachments` key (ADR-0435); no other field is (see D24 in the [review](../../audits/retrodoc-review-ui-screens.md)).

## 5. Separation rules

- Every new feature chooses its layer explicitly before being coded.
- Data that must survive open/save/reload belongs to the document or to the asset, not to the preview.
- Data specific to display or to immediate interaction belongs to the session or to the UI, not to the serialized document.
- The preview is rebuilt entirely after a command, except for the direct patch of the properties listed in 4.2.
- The runtime -> `DocumentNodeId` mapping is a preview index, not a business source.
