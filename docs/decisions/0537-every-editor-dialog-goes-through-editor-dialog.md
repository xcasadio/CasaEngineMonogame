# ADR-0537: Every editor dialog goes through EditorDialog

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-improve-asset-picking/design.md` (D1, D3) and the answer of the author to Q4

## Context

The editor had four dialogs (the asset picker, Add Component, the name editor of the Hierarchy and the project launcher),
each building its own modal window. None closed on Escape. In the running editor, the cross of the asset picker did not
close it: the dark theme of the editor declares `PART_CloseButton` of `Dark.Window` without a command
(`MGUI/MGUI.Core/UI/Templates/BuiltInControlTemplates.xaml`), while the code template of MGUI wires it, which is why a
trial with the default theme passed. Every window of the editor was concerned. MGUI ADR-0058
(`MGUI/Docs/decisions/0058-a-window-and-an-overlay-wire-their-close-button.md`) has since fixed it: a window wires its
close button itself, whatever its template.

## Decision

- Every dialog of the editor is opened through `EditorDialog` (`CasaEngine.Editor/Controls`): a centered modal window
  that its cross, Escape and the cancel button close without changing anything, whose main action Enter runs unless a
  button has the focus, and whose first field has the focus. Nothing is applied before the main action.
- A click outside a dialog does not close it.
- No shortcut of the editor acts while a modal window is open: `GameEditor.ReadEditorShortcut`, the one place that reads
  them, tests the modal windows of the desktop. MGUI and games are not concerned.
- `EditorDialogGuardTests` refuses a window built elsewhere in `CasaEngine.Editor`, outside a list that gives a reason
  for each file: `EditorDialog.cs`, `GameEditor.cs` (the main window) and `InlineRenameOverlay.cs`.
- The cross is wired by MGUI (ADR-0058); `EditorDialog` adds nothing of its own to it.

## Consequences

- A new dialog gets the four behaviours without writing them; `EditorModalDialogHelper` is removed.
- The guard test reads the sources of the editor only: an editor plugin can still build its own window, without these
  behaviours.
- A window built without `EditorDialog` still closes by its cross (MGUI ADR-0058), but has none of the other behaviours.
