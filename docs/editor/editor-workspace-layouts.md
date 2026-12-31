# Contextual panels in CasaEngine.Editor

> **Status:** Implemented
> **Verified against:** `76fcbb6ca`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The fixed MGUI editor shell (menu bar, dock host, one persisted layout per project) whose Hierarchy, Inspector and Toolbox panels change their content with the active document, and how a document opens in it.
> **Code:** `EditorShellLayoutBuilder`, `EditorContextService`, `ContextualDockPanelHost`, `ContextualPanelDefinition`, `ContextualToolPanelRegistry`, `EditorDocumentKind`

## Summary

`CasaEngine.Editor` has no special layout per editor type. The MGUI shell is stable:
- a menu bar
- an `MGDockHost`
- one persisted layout per project

There is no status bar in the code.

The main dockable panels are semantic (ids in `EditorPanelIds`):
- `Hierarchy`
- `Inspector`
- `Toolbox`
- `Content Browser`
- `Logs` (id `panel_output`)

The content of `Hierarchy`, `Inspector` and `Toolbox` changes with the active document, but their place in the shell does not. The architecture of the shell (registry, document tables, history, saves) is in [editor-shell.md](../architecture/editor-shell.md).

## Default shell layout

`EditorShellLayoutBuilder.CreateDefaultLayout` builds:
- left: `Hierarchy` and `Toolbox` (tabs, `Hierarchy` active)
- centre: the document area
- right: `Inspector`
- bottom: `Content Browser` and `Logs` (tabs, `Content Browser` active)

The `World Viewport` document is the document open by default in the central area.

## Global context

The shell relies on an `EditorContextService` that projects:
- the active document (`EditorDocumentContext`: `Kind`, `Id`, `DisplayName`, `Payload`)
- the active selection (`EditorSelectionState`: type, main element, element count, summary)

The global context does not replace the local services of each editor. It is a coordination layer for the contextual panels.

## Contextual panels per document

`GameEditor` registers, per role (`EditorPanelRole`: `Hierarchy`, `Inspector`, `Toolbox`) and per `EditorDocumentKind`, a `ContextualPanelDefinition` (content and refresh) in a `ContextualDockPanelHost`. The content shown is that of the active document; a role with no registration for the active document shows an empty-state message.

| Document | Hierarchy | Inspector | Toolbox |
| --- | --- | --- | --- |
| `World` | world entities (`EntitiesPanel`) | entity details (`EntityDetailsPanel`) | none |
| `UIScreen` | `UIScreenHierarchyPanel` | `UIScreenInspectorPanel` | `UIScreenToolboxPanel` |
| `Material` | `MaterialHierarchyPanel` | `MaterialInspectorView` | none |
| `Entity` | `EntityAssetHierarchyPanel` | entity asset inspector | none |
| `Sprite` | sprite hierarchy | sprite inspector | sprite toolbox |
| `Particle` | particle hierarchy | particle inspector | particle toolbox |
| `TileMap` | `TileMapHierarchyPanel` | tile map inspector | tile map toolbox |
| `Animation2d` | none | Animation2D inspector | none |
| `AssetPreview` | none | file details (glTF model, image, cube map, bitmap font, square binary map) | none |
| `StaticModel` | none | details of the `.staticModel` | none |
| `AnimationClip` | none | options and metrics of the `.skeletonAnim` | none |
| `Texture` | none | sampler of the `.texture` | none |
| `Sound` | none | settings of the `.sound` | none |
| `Cutscene` | cutscene outliner | cutscene details | none |

`AudioMixer` exists in `EditorDocumentKind` with no contextual panel registration. `ContextualToolPanelRegistry` also declares tool panels bound to a document: `panel_animation2d_timeline` for `Animation2d`, `panel_cutscene_timeline` for `Cutscene`, `panel_visual_effect_timeline` for `VisualEffect`, `panel_particle_timeline` for `Particle` and `panel_animation_clip_timeline` for `AnimationClip`. Opening the asset shows its timeline in front; switching back to the document keeps the tab you had chosen; `Windows > Timeline` shows it again after it was closed. A timeline detached into a floating window stays there and is not added a second time ([ADR-0551](../decisions/0551-a-document-shows-its-timeline-and-leaves-a-detached-one-alone.md)).

### World

There is only one `World` document. Double-clicking a `.world` file in the `Content Browser` loads that world into the `World Viewport` in place of the current world (`GameEditor.OpenWorldAsset`):
- the file must be declared in the project asset catalog, otherwise a warning is logged and nothing changes;
- a running Play session is stopped first;
- if the current world has unsaved changes, the `Open World` box offers: Save saves the project then opens, Don't Save opens and discards the changes, Cancel does nothing ([editor-message-boxes.md](editor-message-boxes.md));
- reopening the world already loaded only activates the `World Viewport`;
- the world is loaded before the current one is cleared: a world that fails to load leaves the editor untouched;
- the undo/redo history of the world, the pending game mode edits and the selection of the previous world are cleared;
- the project start world (`FirstWorldLoaded`) does not change.

## Persistence

The layout is persisted per project in `.casaeditor/layout.editor.json` (`GameEditor`). It is written only by Windows > Save Layout; it is read when a project loads (the default layout is used if the file is absent) and by Windows > Load Layout. The state of the world viewport view is in a companion file of the same folder (`viewport.editor.json`, written by Windows > Save Layout and when the editor is disposed, and read together with the layout file, at project load and by Windows > Load Layout): see [editor-2d-viewport.md](editor-2d-viewport.md).

## Extension points

To add a new editor:

1. Add a new `EditorDocumentKind`.
2. Publish the active document in `EditorContextService` (`SetActiveDocument`).
3. Publish the active selection in `EditorContextService` (`SetSelection`).
4. Register the matching `ContextualPanelDefinition` for `Hierarchy`, `Inspector` and/or `Toolbox`.
5. Add the matching document to the dock document area if needed.

The docking shell does not need to be reconfigured for the new editor type. The code of `GameEditor` that routes documents is written several times, so a new kind also needs its branches in the other places listed in [editor-shell.md](../architecture/editor-shell.md) (Extension points).

## Current limitations

The review [retrodoc-review-editor-shell.md](../audits/retrodoc-review-editor-shell.md) describes each defect below.

- Multiple selection stays simple: only the selection count is exposed to the shell (`EditorSelectionState.Count`).
- A document restored from a persisted layout shows its full content only if its preview or inspector was created again in the current session; otherwise the panel shows "Panel unavailable: <id>".
- The content factory used when a layout is loaded (`GetPanelContentFactory`) knows the fixed panels and the UI screen, animation clip, material, cutscene, entity, tile map and audio mixer documents only. For sprite, particle, Animation2D, sound, texture, static model and asset preview documents, Windows > Load Layout and the layout read at project open replace the tab with "Panel unavailable" even when the document is open ([D7](../audits/retrodoc-review-editor-shell.md)).
- Windows > Reset Layout replaces only the docked tree. Floating and hidden panels are not reset, and open documents lose their tab but stay open in the editor tables and keep their modified state ([D8](../audits/retrodoc-review-editor-shell.md)).
- The shell looks panels up in the docked tree only: the title mark of a floating or hidden document is not updated, and reopening its asset docks a second panel ([D6](../audits/retrodoc-review-editor-shell.md)).
- Without an open project, the layout and the viewport state are written in the launch folder (`Environment.CurrentDirectory`) ([D11](../audits/retrodoc-review-editor-shell.md)). A write error on Windows > Save Layout shows a message and leaves the editor open (`GameEditor.SaveDockLayout`; not tried in the running editor).

Not verified by hand: the editor was not launched for this document, so the panel layouts, the contextual panels and the persistence described here come from the code and the tests only.
