# Cutscene editor: design notes

> **Status:** Design only
> **Verified against:** `a3cc4a29`
> **Summary:** Planned work for the cutscene editor that the code does not contain yet; the implemented editor is described in `cutscene-editor.md`.
> **Code:** none (planned); see `CasaEngine.EditorServices/Cutscenes/` for the current code

The implemented editor is described in [cutscene-editor.md](cutscene-editor.md).

## Next

- Multiple selection; automatic scroll and expansion during a drag; dragging a type from a palette.
- Picking an entity by clicking it in the preview.
- A view of the game in the preview (camera of the world, virtual resolution); playing the cutscene an input or a world change leads to.
- Going back in time without a replay; transport keys that work outside the timeline; a remembered playback speed.
- Editing on the timeline: moving a clip from a row to another, a snap guide line, resizing by the left edge, multiple selection.
