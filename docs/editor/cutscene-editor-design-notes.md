# Cutscene editor: design notes

> **Status:** Design only
> **Verified against:** `a3cc4a29`
> **Summary:** Planned work for the cutscene editor that the code does not contain yet; the implemented editor is described in `cutscene-editor.md`.
> **Code:** none (planned); see `CasaEngine.EditorServices/Cutscenes/` for the current code

The implemented editor is described in [cutscene-editor.md](cutscene-editor.md).

## Next

- Multiple selection; automatic scroll and expansion during a drag; keyboard moves; dragging a type from a palette.
- Picking an entity by clicking it in the preview.
- A view of the game in the preview (camera of the world, virtual resolution); playing the cutscene an input or a world change leads to.
- Keyboard shortcuts for the transport, a playback speed, and going back in time without a replay.
- Editing on the timeline: resizing a bar, snapping to other items, moving a clip from a row to another, multiple selection.
