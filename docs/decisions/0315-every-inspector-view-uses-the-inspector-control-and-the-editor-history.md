# ADR-0315: Every inspector view uses the inspector control and the editor history

- **Status**: Accepted, amended by ADR-0558 (the preview settings of the animation clip are not in the history)
- **Date**: 2026-12-13
- **Source**: this chantier: [inspector-adoption-tasks.md](../tasks/archive/inspector-adoption-tasks.md) (decisions D1 to D7, answers of the author of 2026-12-13); follows [ADR-0307](0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) and [ADR-0308](0308-the-editor-inspector-uses-the-mgui-inspector-control.md); MGUI ADR-0045.

## Context

The contextual Inspector dock shows one of 14 views, chosen by the kind of the active document (`GameEditor.GetOrCreateInspectorContent`). After ADR-0308 only the material inspector and the component part of the entity panels use `MGInspector`. The others build their rows by hand, each with its own helpers and label width. The world and entity rows, the Physics, StaticModel and SubMesh component sections, and the UIScreen, TileMap, Sprite, Particle, Sound, Animation2D, Cutscene, asset preview, StaticModel, AnimationClip and Texture views are all in this case. Undo is not uniform. The sprite, sound, texture and static model documents write the asset and set a panel flag without any history entry, so Ctrl+Z does not reach them. The sound document has no history context at all. The cutscene and UI screen views show a validation error under each field, which `MGInspector` cannot show.

## Decision

- Every view of the Inspector dock shows its properties in `MGInspector`. Document headers (title, source path, status) and Save / Reload bars stay above the control.
- Every value committed from the Inspector of a document is one entry of the editor history, in the context of that document; a value that does not change adds none. Undo and redo restore the asset, its modified mark and its preview. Adding, removing or reordering a list item is one entry. Remote control commands that write these documents take the same path. The playback settings of the animation clip preview (loop, root motion, speed, blend weight) also go through the history, although they are not saved in the asset.
- A write that goes through the history no longer sets the panel's own modified flag; the modified mark of a document follows its history and its save point.
- A property can carry an error message, shown by `MGInspector` under its row (MGUI ADR-0045).
- Content that is not a property (curve and gradient editors, add and remove buttons, cutscene roles, validation messages, help texts) stays an element of the host in a custom row of its category. Each item of a list (socket, collision, emitter, fixture, variation, role) is a collapsible group holding its properties.
- Information that cannot be edited is a read-only property.
- The slider of the material inspector becomes an editor of the editor, chosen by a key, usable by any property with a range.

## Consequences

- One row layout, one search, one reset behaviour and one undo behaviour across every Inspector view; the per-panel row helpers disappear.
- `EditorHistoryContextKind` gains `Sound` at its end; the sound document gains a history context and a modified state in the editor dirty-state service.
- Each view gains a test proving that its Inspector content is an `MGInspector`; the history wiring is proven by an automation smoke (`--document-undo-smoke`).
- No asset format changes.
- Out of scope: views outside the Inspector dock (timelines, viewports, mixer), the P2 features of the control, a generic MGUI slider and the asset thumbnail.
