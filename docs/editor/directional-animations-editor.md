# Directional animations editor

> **Status:** Implemented
> **Verified against:** `a3dc5e75e`
> **Verification:** code, tests, build, editor, manual check missing
> **Summary:** The document of a `.directionalAnim2d` asset: the list of its directions in the Inspector, its errors, and a preview seen from the angle of a slider; and the Inspector rows that choose the sets of an animated sprite.
> **Code:** `CasaEngine.Editor/Controls/DirectionalAnimation2dAssetInspectorPanel.cs`, `CasaEngine.Editor/Runtime/DirectionalAnimation2dPreview.cs`, `CasaEngine.Editor/GameEditor.DirectionalAnimation2d.cs`, `CasaEngine.Editor/Controls/ComponentEditors/AnimatedSpriteComponentEditor.cs`

## Objective

Group the 2D animations of a character, one per angle around it, and see which one the game shows from each side. What a set is and how the game plays it is in [directional-animations.md](../engine/directional-animations.md).

## Prerequisites

- A project is open.
- The `.anim2d` of each view exists (see [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md)).

## Access

- **Create:** right-click a folder in the Content Browser, **Create Directional Animation**. The editor writes `NewDirectionalAnimation.directionalAnim2d` (then `NewDirectionalAnimation_2`, and so on), without a direction, and opens it.
- **Open:** double-click a `.directionalAnim2d` in the Content Browser. Opening a document that is already open and modified keeps its unsaved changes.

## Interface

The tab holds, from top to bottom, the playback bar, the errors of the set and the preview. The list of directions is in the Inspector while the tab is active.

## Panels

### Tab

- **Play**, **Pause**, **Stop**, the **Angle** slider from 0 to 360, and the name of the direction shown, for example `Direction 7 (270°), mirrored`.
- The errors: `The set has no error.`, or the number of errors, `the game refuses this set.` and one line per error.
- The preview: the set playing. Its camera does not move; the entity turns under it, so the game itself chooses the view.

### Inspector

- The name and the file of the set, the status line, the errors, **Save** and **Reload**.
- The category **Directions**: one group per direction, **Direction 1**, **Direction 2** and so on, then **Add direction**.

### Inspector of an animated sprite

When an entity of the world has an `AnimatedSpriteComponent`, its Inspector shows the category **Directional Animations**: one row per set, **Set 1**, **Set 2** and so on, and an **Add** row.

## Actions

| Action | Effect |
|---|---|
| **Add direction** | Adds a direction without an animation, in the middle of the widest gap between the angles. |
| **Move up**, **Move down** | Change the place of the direction. The first direction drives the time, the events and the collisions. |
| **Remove** | Removes the direction. |
| **Play**, **Pause**, **Stop** | Control the preview. Stop goes back to the start. |
| **Angle** slider | Turns the point of view. The animation goes on from the same time. |
| **Save** | Writes the asset. |
| **Reload** | Reads the file again and drops the unsaved changes and the history of the document. |
| Choose an asset in the **Add** row of a component | Adds the set to the component. |
| Choose no asset in a **Set** row | Removes the set from the component. |

## Editable properties

| Property | Meaning |
|---|---|
| **Angle** | Degrees around the entity, from its forward to the camera: 0 is a camera in front, 90 a camera on its left. Rounded to a thousandth of a degree. |
| **Animation** | The `.anim2d` shown from this angle. The selector lists only these assets. |
| **Mirror** | Mirrors the whole animation. Off by default. |

## Workflow

1. Create the set, or open it.
2. **Add direction** for each view. The first one takes 0 degree, the next ones fill the gaps: 180, 90, 270, then the diagonals.
3. Choose the **Animation** of each direction. For the views of the other side, choose the same animation and turn **Mirror** on.
4. Keep first the direction whose events and collision volumes the game must use.
5. When the errors are gone, move the **Angle** slider through a whole turn and check each view.
6. **Save**.
7. Select the entity in the world, and choose the set in the **Add** row of **Directional Animations**. Without a plain animation, the first set starts by itself.

## Shortcuts

Not applicable: the document has no shortcut of its own. Undo and redo are those of the editor ([editor-history.md](editor-history.md)).

## Saving

- **Save** writes the `.directionalAnim2d`. **File > Save** also saves every modified document of this kind.
- A set with errors can be saved, so it can be built in several steps. The status line then says `but the game cannot play it yet`. The game refuses to load it.
- A modified document shows ` *` in its title and asks to be saved when it is closed.
- Saving a `.anim2d` or a `.sprite` refreshes the errors and the preview of the open sets.

## Undo and redo

Every change of the set is one entry of the history of its document: `Add direction`, `Remove direction`, `Set Direction order`, `Set Direction 2 angle`, `Set Direction 2 animation`, `Set Direction 2 mirror`. The slider and the playback buttons are not in the history.

A change of the sets of a component is one entry of the history of the world. It loads the component again, which goes back to the start of its first animation.

## Limitations

- An open world does not follow the save of a set. Once a component has loaded a set, the editor keeps that version in memory: Play, and a component that chooses the set again, still get it. Close the editor and open the project again to see the saved set in the world. The same holds for a `.anim2d`. The preview of the document always shows the current one.
- A component refuses a set that it cannot load, for example one with errors or one whose name is already used. The row keeps its old value and the reason is in the log.
- The preview shows only a set without error.
- Not verified: the document was opened and looked at in the editor, but no button, slider or row was driven by hand; those statements come from the code and from the tests of the panel. The rows of the component were not seen on screen.

## Screenshots

- `directional-animations-editor-document.png`: the set `walker` of `Projects/OrientedSpriteSample`, seen from 0 degree, with its first directions in the Inspector. The names of the animations are cut at this width of the Inspector.

![The document of the walker set: playback bar, preview and directions](../images/editor/directional-animations-editor-document.png)

## Links

- Engine guide: [directional-animations.md](../engine/directional-animations.md).
- [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md), [content-browser.md](content-browser.md), [editor-history.md](editor-history.md), [sprites-editor.md](sprites-editor.md).
- ADR: [0392](../decisions/0392-directional-animations-are-an-asset-led-by-their-first-direction.md).
