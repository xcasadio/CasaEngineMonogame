# XAML Support Matrix

> **Status:** Partial
> **Verified against:** `6ca39ee7d`
> **Verification:** code, build, editor
> **Summary:** What the UI screen editor's XAML parser and serializer support, preserve and do not model, including the lossless open/save guarantees. Post-V1 candidates are in the design notes.
> **Code:** `CasaEngine.EditorServices/ScreenEditor/Xaml/`, `UIScreenDocumentFileWriter`, `UIScreenDocument`

Post-V1 candidates: [xaml-support-matrix-design-notes.md](xaml-support-matrix-design-notes.md). The user-facing guide is [ui-screens-editor.md](../ui-screens-editor.md).

## Objective

This matrix describes the scope of the XAML parser (`UIScreenXamlParser`) and serializer (`UIScreenXamlSerializer`) of the screen editor: a stable, deterministic subset whose limits are explicit.

Central guarantee: **opening then saving a screen loses nothing**, including what the document model does not represent itself (comments, namespace declarations, prefixes, attribute order, order of property elements). Mechanism: the parser keeps the original `XDocument` (`UIScreenDocument.SourceXDocument`, `UIScreenNode.SourceElement`, `UIScreenPropertyValue.SourceElement` / `ElementQualifiedName`, internal to `CasaEngine.EditorServices`); when that document exists, the serializer fixes this tree in place instead of building a new one: it touches only the attributes and elements that really changed. A document created in the editor without source text (no `SourceXDocument`) is synthesized (`SerializeSynthetic`).

## Save guarantees

| Guarantee | Behavior | How |
|---|---|---|
| Save without modification | Rewrites the source file **byte for byte identical** (same line endings, same encoding, same BOM presence). | `UIScreenDocumentFileWriter.Write` compares a semantic snapshot of the current document (`UIScreenSemanticSnapshot`, which ignores formatting) to the one taken after parsing (`BaselineSemanticSnapshot`); if they are equal, the original bytes (`UIScreenDocument.OriginalBytes`) are rewritten as they are, without going through the serializer. |
| Modified save | Keeps everything the abstract model does not represent: comments, namespace declarations and prefixes (elements and attributes), attribute order (an added attribute goes after the others), property elements with their full qualified name (`Canvas.Left`, `Window.Resources`) at their original position, markup extension values verbatim, the original text of every unmodified opening tag (attributes on several lines, single quotes, character references) and of every unmodified text node, the original XML declaration or its absence, the line ending style and the BOM of the source. Only the formatting of the regions really edited can change. | `UIScreenXamlSerializer.SerializeWithFidelity` fixes the kept `XDocument` tree in place, then `UIScreenXamlSourceWriter.Write` writes it: it reuses the text recorded at parsing for every opening tag whose attributes did not change and for every text node whose value did not change. Line endings: `NormalizeLineEndings`; BOM: `UIScreenDocumentFileWriter`. |
| Node removal | Removes its lines: the element, its indentation and the comments attached right before it. | `UIScreenXamlSerializer.RemoveWithLeadingComments` removes the leading block of the element (comments and pure whitespace that precede it, up to the previous element) along with it. |
| Addition and reordering | An added node is inserted after its previous sibling, with the same indentation; when it has no previous sibling it is inserted before the block of the next sibling, and when there is neither it is appended at the end. A reordered child moves with its indentation and its leading comments. The other children do not move. | `ReconcileChildren`, `ReorderKeptChildren` (move whole blocks) and `InsertCreatedChild`. |

Known limits of the mechanism:
- a closing tag is always rewritten `</name>` (a space before the original `>` is lost);
- a node or property element added in the editor (so without `SourceElement`) is synthesized: the `Name` attribute first, then the other attributes sorted by name (`SerializeNode`), default namespace `clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core`, with no original formatting; a synthesized element in a namespace that nothing in scope declares receives a default `xmlns` (`UIScreenXamlSourceWriter.AppendSynthesizedStartTag`);
- the content of a modified property element is rebuilt from the raw XML kept by the model (`UIScreenPropertyValue.SerializedValue`);
- replacing the document root with an entirely new node (`UIScreenDocument.SetRoot`) writes a new root element with the namespace declarations of the previous one (`ReconcileRootElement`); the previous element is kept only when the new root holds its node (a wrap, see below);
- moving a node to **another parent** resynthesizes it (`ReconcileChildren`: its `SourceElement` is no longer a child of the current element, so `SerializeNode`): it is rewritten without the original formatting, and the comments it contained are lost. Reordering inside the same parent keeps everything. Wrapping the root (duplicating it, pasting without a target, adding under a leaf root) is the exception: the previous root element is moved as it is inside the new one, so its comments and formatting stay (its lines are not re-indented), and undoing the wrap gives the earlier file back;
- a property that stays in the model with a `null` value counts as absent: `ReconcileAttributes` removes its attribute, `SerializeNode` does not write it and `UIScreenSemanticSnapshot` ignores it, so undoing the first assignment of an unset property writes the original bytes back. An empty string held by the model (`Text=""`, as read from the file) is still written; clearing a field in the Inspector removes the attribute instead.

## Save and close in the editor

- The editor "Save" command (`GameEditor.RequestSaveProject`, then `SaveCurrentProject` and `SaveDirtyScreenDocuments`) writes each modified screen document with `UIScreenDocumentFileWriter`; `UIScreenEditorSession.Save` and `UIScreenPreviewPanel.TrySaveDocument` call the same writer.
- Closing the tab of a modified document (`MGDockHost.PanelClosing`, handled by `GameEditor.OnDockHostPanelClosing`) and quitting the editor (`GameEditor.OnExiting`) ask to save, with the buttons "Save", "Don't Save" and "Cancel" (`EditorMessageBoxes.AskSave`; the answers are the `Yes`, `No` and `Cancel` values of the decision code); a save failure cancels the close or the exit. Under automation nothing is asked and the abandoned documents are logged (`[Automation]`). The pure decision is `CasaEngine.Editor.History.ModifiedScreenCloseDecision`. This behavior holds for all the modifiable document types of the editor (`TryGetSavableDocument`), not only for screens.

## Support (base)

| Element | Status | Notes |
|---|---|---|
| Single root type | Supported | `UIScreenXamlParser.Parse` throws if the XAML is empty or has no root element. |
| Simple attributes | Supported | Stored as `UIScreenPropertyValue` (type `string`), by local name. |
| `Name` | Supported | Mapped to `UIScreenNode.Name`. |
| Child hierarchy | Supported | Unqualified child elements (without `.`) become `UIScreenNode` items in `Children`, whatever the container. |
| Property elements (`Owner.Prop`) | Supported | Content kept as raw XAML in a property of type `xaml`, with its full qualified name (`ElementQualifiedName`, including for an attached property whose owner differs from the node type) and its original position. |
| Deterministic output (document without source) | Supported | `SerializeSynthetic` writes the `Name` attribute first, then the attributes sorted by name, then the sorted property elements, then the children. |
| Structural round trip | Supported | Tests `CasaEngine.Tests/ScreenEditor/UIScreenXamlRoundTripTests.cs`. |
| Lossless round trip | Supported | Tests `UIScreenXamlLosslessRoundTripTests.cs`: identical bytes without modification (LF line endings, single quotes, BOM, `dataBinding` namespace and attached property), preservation after modification (comments, namespaces, prefixes, order, property elements, quotes and character references of the untouched tags), child removal and reordering, new document without source. |
| XML comments | Supported | Preserved in place as long as the document has a source; removed with a node when this node is removed. |
| Namespace declarations and prefixes | Supported | The serializer does not touch the `xmlns:*` declarations nor the prefix of an existing element or attribute. |
| Attribute order | Supported | A modified attribute keeps its position; an added attribute goes after the others; an attribute removed from the model disappears. An attribute removed, saved, then set again (an undo for example) is written after the others. |
| Markup extension values | Supported | Kept verbatim as long as the attribute is not modified (the serializer rewrites a value only if it changed). |
| XML declaration and line ending | Supported | The presence or absence of the declaration and the line ending style (`\r\n` or `\n`) of the source are kept. |
| Fidelity of a hand-authored screen | Supported | A test reads a real Alundra screen (`UnmodifiedSave_OfAlundraInventoryScreen_IsByteIdentical`). |

## Partial support

| Element | Status | Notes |
|---|---|---|
| Additional namespaces in the document model | Partial | Keys are local names (`attribute.Name.LocalName`), without prefix; the serializer keeps the real prefix in the XML as long as the attribute or element is not modified, but the model does not tell apart two attributes with the same local name and different prefixes. |
| Complex values in attributes | Partial | Kept as raw text, without semantic normalization. |
| Bindings | Partial | The parser keeps a `{Binding ...}` attribute as text (`UIScreenPropertyValue` created by its constructor). `UIScreenBindingValue.TryParse` converts `{Binding Path}` into `UIScreenPropertyValue.Binding` only in `SetValue`, that is when a value is assigned to a property already present (for example `SetPropertyCommand`); the property is then reserialized as `{Binding Path}`. A later value or an emptied field replaces the binding, undo gives back the previous text as it was, and a duplicated or copied node keeps it. Any other markup extension (for example `{dataBinding:MGBinding ...}`) stays opaque raw text. The preview can bind a design-time data context (ADR-0038, `UIScreenPreviewBuilder`). |
| `Window.Resources` | Partial | Read into `UIScreenDocument.Resources` (entries with `x:Key` or `Key`, the others are ignored by the model); the original element is preserved as long as the resources signature (`ComputeResourcesSignature`) equals `BaselineResourcesSignature`, then rebuilt entirely (`ReconcileResources`) as soon as an entry is added, removed or modified: the internal formatting of the block is then no longer guaranteed. Only when the root is a `Window`. |
| Child reordering | Supported | Each moved child takes its indentation and its leading comments with it; the others stay in place. |

## Not supported

| Element | Status | Notes |
|---|---|---|
| Complex styles | Not supported | No dedicated model nor structured editing: a style in `Window.Resources` is only a raw XAML resource entry. |
| Control templates | Not supported | No editable structure; their raw XAML is kept as the content of a property element or of a resource. (`UIScreenTemplateLibrary` is something else: subtrees of nodes that can be inserted from the toolbox.) |
| Full MGUI semantic validation | Not supported | `UIScreenValidator.Validate` only checks that the values of the properties of the `UIPropertyRegistry` registry are valid integers, numbers or booleans; it ignores the properties of type `xaml`. No `.cs` file other than its own references it, so no editor path runs it. The preview loads the serialized XAML with MGUI `XAMLParser.LoadRootWindow`, and a loading error is reported by the preview panel (or by the session). |

## Practical consequences

- The screen editor suits simple to moderately structured screens; a screen that relies on styles, templates or advanced bindings can still be opened and saved without losing its raw XAML text, but these parts are not structurally editable.
- The preview is built by MGUI from the serialized XAML of the document: everything MGUI can load is previewed, even what the model does not represent.
