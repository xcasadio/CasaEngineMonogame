# Cutscene editor: design notes

> **Status:** Design only
> **Verified against:** `eddd3b224`
> **Verification:** code
> **Summary:** Planned work for the cutscene editor that the code does not contain yet; the implemented editor is described in `cutscene-editor.md`.
> **Code:** none (planned); see `CasaEngine.EditorServices/Cutscenes/` for the current code

The implemented editor is described in [cutscene-editor.md](cutscene-editor.md).

## Next

- The path of a `FollowPath` drawn and edited in the preview, then a curved path, a speed curve and a turning time ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md), change `cutscene-movement-editing`).
- Multiple selection in the Hierarchy tree (the Cutscene Timeline has one); automatic scroll and expansion during a drag; dragging a type from a palette.
- Picking an entity by clicking it in the preview.
- The virtual resolution of the game in the preview (the `World camera` button already shows the preview through the camera of the world); playing the cutscene an input or a world change leads to.
- Going back in time without a replay; transport keys that work outside the timeline; a remembered playback speed.
- Editing on the timeline: a snap guide line and resizing by the left edge (moving a clip from a row to another and multiple selection exist).
