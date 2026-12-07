# Documentation restructure: verification against the code, t4-11

Verified against `531d3c42`. Everything below was checked by reading code (no build, no test run, no editor launch).

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| architecture.md | Partial | layer split, dependency rules (no MGUI `using` in `DocumentModel/`), drag/resize single command, text-field transaction, selection service, command stack | 7 | deferred V1 decisions -> architecture-design-notes.md | 1 |
| architecture-design-notes.md (new) | Design only | n/a | n/a | n/a | 0 |
| architecture-entry-points.md | Implemented | 30 listed paths exist, catalog events, session members | 6 | 0 (planning narrative replaced by current map) | 0 |
| screen-authoring-conventions.md | Implemented | design-time data loader, naming prefixes, naming on create/duplicate/paste, Strict vs Compatibility, bindings/Dispose/FindControl, 2D animation draw offset | 11 | 0 | 1 |
| xaml-support-matrix.md | Partial | all fidelity-save rows against serializer, writer and `UIScreenLoss*` test names | 6 | post-V1 candidates -> xaml-support-matrix-design-notes.md | 0 |
| xaml-support-matrix-design-notes.md (new) | Design only | n/a | n/a | n/a | 0 |

## architecture.md

- Corrected: `UIScreenAsset` presented as an editor-services type -> it lives in the runtime project (`CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`), with its JSON keys listed.
- Corrected: "Editor Services open/save/reload through `UIScreenEditorSession`" -> the session exists but is used only by tests (`CasaEngine.Tests/ScreenEditor`); the editor panels hold their own document, use `UIScreenXamlParser`, `UIScreenPreviewBuilder.BuildWithMapping`, `UIScreenDocumentFileWriter` (`UIScreenPreviewPanel.TrySaveDocument`), `UIScreenSelectionService` and a `UICommandStack` per panel (`GameEditor.GetOrCreateScreenCommandStack`).
- Corrected: "future command and insertion services" -> they exist (`UICommandStack`, `AddNodeCommand`, `RemoveNodeCommand`, `DuplicateNodeCommand`, `PasteNodeCommand`, `MoveChildCommand`, `RenameNodeCommand`, `SetPropertyCommand`, `ApplyConstraintCommand`, `CompositeCommand`).
- Corrected: "undo/redo later" -> undo/redo exists (`UICommandStack` over `EditorHistoryStack`).
- Corrected: "preview always rebuilt in full" -> inspector property edits are patched in place for a fixed list of properties (`MGElementPropertyApplier`, `UIScreenPreviewPanel.TryApplyPropertyUpdate`), falling back to a rebuild (`RefreshPreviewOnly`); other changes rebuild (`LoadDocumentDirectly`).
- Corrected: serializer described as plain deterministic generation -> fidelity patching of the source tree (`UIScreenXamlSerializer.SerializeWithFidelity`), and writing through `UIScreenDocumentFileWriter`.
- Corrected: the dependency "Runtime Preview Adapter -> Document Model" only -> it also uses the serializer and MGUI (`UIScreenPreviewBuilder`).
- Moved: deferred V1 decisions (general incremental preview, advanced bindings/styles/resources, full drag and drop, reusable components) -> `architecture-design-notes.md`.
- Unverified: the rule "Editor UI must not call the serializer/parser to mutate the document": `UIScreenPreviewPanel` and `GameEditor` instantiate `UIScreenXamlParser` / `UIScreenXamlSerializer` (load, save, node clipboard). Whether that breaks the rule depends on what "mutate" covers; kept with an `Unverified` marker.
- History removed: none beyond rewording "v1" decision wording.

## architecture-entry-points.md

- Corrected: `CasaEngine/Framework/GUI/MGUI/{UIRoot,ScreenStack,IUIScreen,GameScreenManager}.cs` -> `CasaEngine/Framework/UI/{UIRoot,ScreenStack,IUIScreen,GameScreenManager}.cs`; plus `UIScreenLoader.cs` under `CasaEngine/Framework/UI/MGUI/`.
- Corrected: `MGUI/MGUI.Core/UI/Data Binding/XamlBindableBase.cs` -> `MGUI/MGUI.Core/UI/DataBinding/XamlBindableBase.cs` (class `XAMLBindableBase`).
- Corrected: "future `UIScreenAsset`" in `AssetInfo` / `EditorAssetJsonSerializer` -> it exists, registered in `AssetLoaderRegistry`, written by `EditorAssetJsonSerializer.SaveUIScreenAsset`.
- Corrected: preview hosted in a `RenderView` registered in `ViewManager` like `WorldViewportPanel` -> the preview panel builds an MGUI window in the main window's desktop (`_window.GetDesktop()`); `RenderView`, `ViewManager`, `WorldViewportPanel`, `EditorViewContext` serve the 3D viewports.
- Corrected: `UIToolingService.LoadPreview` and `MGXAMLDesigner` suggested for the preview -> neither is used by the screen editor (only `UIToolingService.GetStableDiagnosticId` in `GameEditor`).
- Corrected: "recommendations / preferred V1 entry point" list (planned work) -> replaced by a map of where the code lives (section 8) and the real open flow in `architecture.md`.
- History removed: the note dated 2026-09-06 on the removed WPF hosts (`EngineHost.cs`, `ViewportControl.cs`).

## screen-authoring-conventions.md

- Corrected: `preview_resolution` "the resolution the editor preview builds the window at" -> stored and written but read by no code (`rg PreviewResolution`); the preview uses the panel's resolution presets.
- Corrected: `resource_files` "loaded alongside the XAML by the editor" -> read and written, consumed by nothing.
- Corrected: `theme_name` "unknown or missing name keeps the document's theme" -> empty keeps it, unknown falls back to MGUI's default theme (`UIScreenLoader`, `GetThemeOrDefault`); applied by the runtime loader, not the preview.
- Corrected: "saving does not add fields it never had" -> `theme_name`, `preview_resolution`, `resource_files` are always written (`SaveUIScreenAsset`); the rest only when set.
- Corrected: `*.screen` "no code reads it" -> no code loads the format, but the editor routes the extension to the screen editor, which refuses a file without `source_xaml_file`.
- Corrected: root element advice ("use DockPanel or StackPanel as root, not Window") -> a runtime screen must have a `Window` root (`UIScreenLoader`, `UIScreenRootWrapperTests`); the editor preview wraps other roots.
- Corrected: mock data "`lblScore` -> 12,500, `lblTitle` -> Screen Title" -> the key is the element `Name` and registered keys are bare (`Score`, `Title`); `lblScore` yields `(lblScore)`. Mock injection only fills empty `Text`/`Content`. `IsDesignTime` is set after the first preview build and never reset.
- Corrected: gap G9 "RenderTransform not bindable" -> fixed (`RenderTransformTranslation` / `RenderTransformScale`, audit entry G9 and MGUI ADR-0020). G8 still open (no attribute on the XAML `Image`); G10 fixed in MGUI and `Dispose` removes bindings.
- Corrected: resources section (".mgcb textures, FontStashSharp family") -> `FontFamily` names the `face` of a `.fnt` (ADR-0079); `LoadImage` loads through the ContentManager; `SourceName` resolves sprite or 2D animation assets.
- Corrected: editor workflow "Right-click > New > UIScreen" (no such command in the Content Browser menu registrations) and "drag controls from the Toolbox" (the toolbox adds by click) -> rewritten; resolution presets list completed (4 presets); redo shortcuts added.
- Corrected: stale `file:line` citations (`MGElement.cs:3936-3945`, `MGImage.cs:495`, `Animation2dBoundsCalculator.cs:28-31`) -> symbol names; the true behaviours (draw offset X right, Y down; world part positions Y up; first part in draw order) kept.
- Unverified: that an entirely clipped (not collapsed) image is not updated. A collapsed element is skipped per MGUI ADR-0016; `MGElement.Update` read does not settle the clipped case.
- History removed: closing "Last updated" line.

## xaml-support-matrix.md

- Corrected: save mechanism attributed to `UIScreenEditorSession.Save` -> `UIScreenDocumentFileWriter.Write` (the session and `UIScreenPreviewPanel.TrySaveDocument` call it).
- Corrected: stale citation `UIScreenXamlSerializer.cs:176` for moving a node to another parent -> `ReconcileChildren` (synthesized through `SerializeNode`).
- Corrected: "Bindings: `{Binding Path}` -> `UIScreenBindingValue`" implied for parsing -> the parser keeps the attribute text; the conversion happens only in `UIScreenPropertyValue.SetValue` on an existing property.
- Corrected: "property element content may carry a redundant `xmlns`" -> replaced by the verified rule (`AppendSynthesizedStartTag` declares a default `xmlns` for a synthesized element when nothing in scope declares its namespace).
- Corrected: T4.4 / T4.5 notes (dated "État au 2026-09-24") -> condensed into a current-behaviour section; close/exit prompting applies to all modifiable document kinds (`TryGetSavableDocument`), not only screens.
- Corrected: "Validation semantique" row -> `UIScreenValidator` only checks int, float and bool values of registered properties.
- Moved: "Candidats post-v1" -> `xaml-support-matrix-design-notes.md`.
- History removed: "T4.1 ajoute...", "support v1 (base, inchangee)", "(T4.1)" markers on rows, "v1 etait...".

## Decisions without ADR

None found. The removed passages state no architecture, format, API or backend decision that `docs/decisions` lacks (the lossless round trip is in ADR-0038, the root wrapper and naming in ADR-0035 and ADR-0122, design-time data in ADR-0038).

## Not verified by reading code

- `UIControlRegistry`, `UIPropertyRegistry`, `UIScreenNodeFactory`, `UIScreenTemplateLibrary`, `DesignConstraint` are cited in `architecture.md` for what their names and file headers show; their full bodies were not read.
- Test names in `xaml-support-matrix.md` were read, no test was run. The claim that a real Alundra screen is used by `UnmodifiedSave_OfAlundraInventoryScreen_IsByteIdentical` rests on the test name only.
- `UIScreenXamlSourceWriter` and `UIScreenSemanticSnapshot` were read only in part (header and `AppendSynthesizedStartTag`).
- MGUI behaviour (binding typed-copy path, strict loader validation) is cited from MGUI ADRs and loader comments, not re-derived.

## Index lines

- [architecture.md](../editor/ui-screen-editor/architecture.md) — Layered architecture of the UI screen editor: asset, document model, XAML parser/serializer, preview builder, services and MGUI panels, with dependency rules.
- [architecture-design-notes.md](../editor/ui-screen-editor/architecture-design-notes.md) — Deferred V1 architecture decisions of the UI screen editor that are not built.
- [architecture-entry-points.md](../editor/ui-screen-editor/architecture-entry-points.md) — Map of the existing code the UI screen editor sits on: asset catalog, serialization, panels, MGUI XAML parser and runtime UI.
- [screen-authoring-conventions.md](../editor/ui-screen-editor/screen-authoring-conventions.md) — How to author a CasaEngine UI screen: `.uiscreen` envelope, naming, structure, image sources, bindings, design-time data, editor workflow.
- [xaml-support-matrix.md](../editor/ui-screen-editor/xaml-support-matrix.md) — What the screen editor's XAML parser and serializer support, preserve and do not model, including lossless save.
- [xaml-support-matrix-design-notes.md](../editor/ui-screen-editor/xaml-support-matrix-design-notes.md) — Post-V1 candidates for the screen editor's XAML support, not built.
