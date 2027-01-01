# World editing

> **Status:** Implemented
> **Verified against:** `93c158860`; the name box of the Inspector against the change that adds it (tests); the gameplay mode and its class against `c981ecd8a` + this change; the Add Component dialog against `fdb89c8ca` + this change; the refusal of a component under a generated Sub Mesh against `96cb93a06` + this change (tests, not tried in the editor); the removed Spatial Policy row against `05d9ed2a9` + this change (code, tests); the rows of a multiple selection against `4c36d975b` + this change (code, tests); the actions of the Hierarchy on a multiple selection against `0e9890ac6` + this change (code, tests); the viewport gizmo against `65577726d` + this change (tests, editor captures of its three modes); what a drag shows against `7198ec416` + this change (tests, not seen in the editor); turning under a mirrored parent against `bfe188436` + this change (tests); when the `#` button is disabled against `219ea84fb` + this change (tests); the axes under a mirrored parent against `3cd7d6300` + this change (tests); the brackets of a large selection against `04032e365` + this change (tests, not seen in the editor); where a dropped asset stands against `d7474c7ac` + this change (tests, editor); the row of assets dropped together in a 2D view against `da40ba2b2` + this change (tests)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How to edit the world that is open in the editor: the World Viewport with its toolbar and gizmo, the Hierarchy, the Inspector of the world, of an entity and of a component, undo and redo, dropping assets, saving, and the remote commands that do the same edits.
> **Code:** `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Controls/EntitiesPanel.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Controls/ComponentEditors/`, `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Runtime/EditorViewportGizmoInput.cs`, `CasaEngine.Editor/Runtime/EditorWorldOperations.cs`, `CasaEngine.Editor/GameEditor.cs` (`SaveCurrentProject`, `ExecuteUndo`), `CasaEngine.Editor/Runtime/TransformGizmo/`

This guide is for someone who builds a level in the editor. It covers the world that is open in the main "World Viewport" tab. An entity asset (`.entity`) has its own tab: see [world-and-entities-editor.md](world-and-entities-editor.md). The runtime model of worlds and entities is in [the engine guide](../engine/world-and-entities.md); how the editor does it inside is in [the architecture document](../architecture/world-editing.md).

Several defects of [the review](../audits/retrodoc-review-world-editing.md) touch the gestures below. They are listed, with their identifiers, under [Limitations](#limitations). Three of them lose work without a message (D1, D5, D9): read them before you edit a world you care about.

## Objective

Create, move, rename and delete the entities of a world, give them components, set the properties of the world, of an entity and of a component, undo what was wrong, and write the world to its `.world` file.

## Prerequisites

- A project open in the editor, with a current world. The editor opens the world named by the project file (`FirstWorldLoaded`); `Projects/EmptyProject` opens `DefaultWorld.world`, a world with no entity.
- The editor is not in Play mode: `File > Save` refuses during a play session (`GameEditor.SaveCurrentProject`) and the remote edit commands refuse too ([editor-remote-control.md](editor-remote-control.md)).
- A world that was never saved needs a file name: the save throws `The current world does not have a file name and cannot be saved.` when the world and the project settings have none (D18).

## Access

- The default layout opens the panels `Hierarchy` and `Toolbox` on the left, the tab `World Viewport` in the middle, `Inspector` on the right, and `Content Browser` and `Logs` below. Observed with `panel.list` on a copy of `EmptyProject`: `panel_hierarchy`, `panel_toolbox`, `panel_world_viewport`, `panel_inspector`, `panel_content_browser`, `panel_output`.
- Another world opens by double-clicking its `.world` file in the Content Browser (when the current world is modified, the editor first asks whether to save it: `GameEditor.OpenWorldAsset`), or with the remote command `world.open`, which refuses while the current world has unsaved changes (`unsaved_changes`). The layout is described in [editor-shell.md](editor-shell.md).
- The title of the tab is `World Viewport`, followed by ` *` while the world has unsaved changes (`GameEditor.GetWorldDocumentTitle`).

## Interface

![The editor with a world that has one entity, Crate, selected: Hierarchy on the left, the viewport with the move gizmo in the middle, the Inspector on the right](../images/editor/world-editing-main-window.png)

The capture is the editor window on a copy of `EmptyProject`, after an entity named `Crate` received an `Arrow` component. Left: the `Hierarchy` tab with the world row `DefaultWorld`, the entity `Crate` and the line `1 entity - 1 selected`. Middle: the viewport with its toolbar, the grid, the dark arrow and the move gizmo. Right: the `Inspector` with the entity name box, the component tree (`Arrow`, and under it `Sub Mesh [Root]`) and, below, the properties of the entity (`Script`, `Entity`). In this capture the label of the name box is cut to `Entit`.

### Toolbar of the World Viewport

The toolbar has two rows: the tools, view buttons and Play controls, and below them the gizmo settings (`Snap`, `#`, the step lists and the pivot list). It is made of toggle buttons with icons, left to right. The name in the code is the text shown when the icon is missing; four buttons also have a tooltip.

| Button (code name) | Tooltip | What it does |
|---|---|---|
| `Move` | none | Gizmo mode Move (translate). On at start. |
| `Rotate` | none | Gizmo mode Rotate. |
| `Scale` | none | Gizmo mode non-uniform scale. The key 4 selects the uniform scale and keeps this button checked. |
| `World` | none | The gizmo works in world space. On at start. |
| `Local` | none | The move and rotate handles follow the axes of the first selected object. A scale always follows them. |
| `Snap` | `Snap the gizmo to the steps (I)` | Turns snapping on and off. |
| `#` | `Snap a move to the world grid (with Snap, Move mode, World space)` | With snapping on, a move in World space lands on the world grid. Disabled with snapping off, in Local space and outside the Move mode. |
| step lists | `Move step, in units`, `Rotate step, in degrees`, `Scale step, of the factor` | The three snap steps. |
| pivot list | `Pivot (P)` | `Selection`, `Object` or `Origin`. |
| `2D` | none | Switches the view between the 3D perspective view and the 2D view; see [editor-2d-viewport.md](editor-2d-viewport.md). |
| `Hid.` | `Hidden entities` | Draws and picks the entities whose `Visible in game` is off. On by default; see [world-viewport-hidden-entities-and-up-axis.md](world-viewport-hidden-entities-and-up-axis.md). |
| `Grid` | `Grid` | Shows or hides the grid. On by default. |
| `Cam.` | `Camera preview` | Shows or hides the corner preview of the selected camera. On by default; see [world-viewport-cameras.md](world-viewport-cameras.md). |
| `Pilot` | the reason the camera cannot be piloted, or `Look through the selected camera` | Looks through the selected camera; see [world-viewport-cameras.md](world-viewport-cameras.md). |
| `Play`, `Pause` | none | Start and pause a play session; see [play-in-editor.md](play-in-editor.md). Not exercised for this guide. |

The three mode buttons and the two space buttons behave as radio buttons: clicking the checked one leaves it checked. In the two scale modes the space buttons are disabled: a scale always follows the axes of the object.

## Panels

| Panel | What it shows for the world | Code |
|---|---|---|
| `World Viewport` | The world as the game would draw it, with the grid, the gizmo on the selection, and the overlays of cameras, lights and hidden entities. | `WorldViewportPanel` |
| `Hierarchy` | A toolbar of four icon buttons (add, duplicate, delete, refresh), a `Search` box, a tree with the world row and its entities, and a summary line. | `EntitiesPanel` |
| `Inspector` | The name box, the add-component button, the component tree, and the properties of the world, of the entity or of the selected component. | `EntityDetailsPanel` |

### Hierarchy

- The summary line reads `<n> entity - ...` or `<n> entities - ...`: `0 entities` for an empty world, `1 entity - 1 selected` with an entity selected, `<n> entities - world selected` when the world row is selected, and `No world loaded` without a world. The count includes child entities. With several entities selected in the viewport, their rows are all highlighted and the line counts them; the Inspector still edits one of them. The count is the one of the viewport: it includes the selected entities whose row the list does not show, because the search box filters it out or because its parent is folded (only the parents of the edited entity are unfolded for you).
- Typing in `Search` keeps the entities whose name contains the text, ignoring case, and their ancestors, all expanded.
- An entity the game does not draw (it or an ancestor has `Visible in game` off) has a dimmed name.
- The tree only lists entities: their components are in the Inspector.

### Inspector

- With nothing selected the area reads `Select an entity or the world to inspect its properties.`
- With the world row selected the header is the world name and the categories are `Script`, `Game Modes`, `Environment` and `Directional Shadows (V1)`.
- With an entity selected and no component, the header is the entity name and the categories are `Script` and `Entity`.
- With a component selected in the component tree, the header is the component label and the rows are those of the editor of that component. The label is the display name of the type, followed by `[<name>]` when the component has another name, as in `Sub Mesh [Root]`. The header escapes the brackets; the label of the component tree does not, so there they are read as markup (D17).
- The Inspector follows the undo, the redo and the remote commands: it reads the values again at each frame.
- Characters do not move in the edited world: no gravity, navigation or bridge runs outside Play ([ADR-0531](../decisions/0531-the-edited-world-moves-no-character.md)), so a character stays where it is put. A world saved by an earlier editor may hold a character that fell: place it again.

## Actions

### In the Hierarchy

- **Add Entity.** The first toolbar button, or `Add Entity` in the context menu. The new entity is named `Entity`, then `Entity (2)`, `Entity (3)` and so on, and is selected. With an entity selected it becomes the child of that entity, and a child is not written to the file (D5). Click the world row first, or use the context menu with nothing selected, to add an entity at the root. History entry: `Add Entity`.
- **Duplicate.** The second toolbar button, or `Duplicate` in the context menu. It copies every selected entity, less those that are under another selected one and are copied with it. Each copy is named `<name> Copy`, with a number if needed, and is added at the end of the list of the same parent, not next to the original (D2). The copy of the edited entity becomes the selection. One history entry: `Duplicate Entity`, or `Duplicate <n> Entities`. Undoing the duplication of several entities selects again everything that was selected before it; redoing it selects the copy of the edited entity, as the duplication did. The duplicate of a child is a child (D5).
- **Delete.** The third toolbar button, or `Delete` in the context menu. Every selected entity leaves the world, with its children, as with the Delete key of the viewport. With one, its parent, or nothing, is selected afterwards. One history entry: `Delete Entity`, or `Delete <n> Entities`. Undoing it puts the entities back and selects again everything that was selected, here and with the Delete key; redoing it leaves the selection of the deletion. See D1 and D2 for entities that come from a `.entity` asset.
- **Rename.** `Rename` in the context menu opens a dialog titled `Rename Entity` with a `Name` box and the buttons `OK` and `Cancel`. An empty name is refused. Enter does `OK`; the cross, Escape and `Cancel` close the dialog and keep the name ([editor-message-boxes.md](editor-message-boxes.md)). History entry: `Rename Entity`, one per rename.
- **Drop a particle asset.** Drag a `.particle` file from the Content Browser onto an entity row of the tree: the entity gets a Particle System component, or its component is updated. History entry: `Add Particle System Component` or `Update Particle System Component` (`EntitiesPanel`).
- **Refresh.** The fourth toolbar button or `Refresh` in the context menu rebuilds the tree. It is not needed after adding or removing entities: the tree changes only the lines of the entities that entered or left the world, and keeps the open folders and the scroll position.
- **Select.** Click a line: the Inspector and the viewport follow. The world row selects the world.
- **Frame.** Double-click an entity: the view moves to frame the entity (`WorldViewportPanel.FocusEntity`). Nothing happens for an entity with no root component or while the view looks through a camera.
- **Context menu.** Right-click the tree. A right click on a row outside the selection selects it first; on a selected row the selection stays. `Duplicate` and `Delete` act on every selected entity; `Rename`, and the parent taken by `Add Entity`, are about the row clicked. `Rename`, `Duplicate` and `Delete` exist only when an entity is selected.

### In the viewport

- **Select.** Left-click an entity (see [Selection](#selection)).
- **Move, rotate, scale.** Pick a mode on the toolbar or with W, E, R or 4, then drag a handle of the gizmo ([handles](#the-handles-of-the-gizmo)). The change is applied while you drag and recorded as one history entry when you release the button: `Move Entity`, `Rotate Entity`, `Scale Entity`, or `Move 3 Entities` with several (`EditorViewportGizmoController`). A drag that changes nothing records nothing. When an entity and one of its parents, at any level, are both selected, the drag transforms the parent only and the child follows it, so it is not moved twice. Undo and redo restore each selected component relative to its parent, whatever the order of the selection.
- **Cancel a drag.** Only the release of the button keeps a drag. Escape, a save, Play, undo or redo, another command, an accepted remote command that is not read-only, a modal window or a release of the button outside the view put every object back where it was, record nothing, and nothing moves again until the button is released. A pointer that leaves a 2D view with the button down only pauses the drag ([ADR-0441](../decisions/0441-gizmo-drags-are-cancellable-edits.md)).
- **Snap and precision.** The key I turns snapping on and off; the toolbar shows it and the three steps (5 units, 30 degrees and 0.5 for the scale factor at start), which are [preferences](editor-preferences.md) ([ADR-0599](../decisions/0599-the-gizmo-settings-live-in-the-preferences-and-the-toolbar.md)). The `#` button snaps the place of the gizmo to the world grid instead, for a move in World space. A step is counted from where the drag started, and the value goes to the nearest one: with a step of 1, a hand at +2.6 gives +3 and at -1.7 gives -2, and half a step goes away from zero both ways. A scale never rounds down to zero: it stays on the last step above it. With the grid, an axis keeps its value until the hand has moved it half a step. Holding Shift divides the hand and the step by 10, and pressing or releasing it does not make the object jump.
- **Handles seen from the edge.** When an axis points at the camera, or a plane is seen from its edge (less than 10 degrees), the object still moves in proportion to the pointer (about 6 pixels for one pixel of the mouse, 8 when the far end of an axis is held), but no longer stays exactly under it. Near the horizon of a plane the object stops: move the camera, or drag again, to send it farther ([ADR-0433](../decisions/0433-gizmo-drags-stay-in-proportion-at-grazing-angles.md)).
- **Pivot.** The key P, or the pivot list of the toolbar, sets the pivot of the gizmo: `Object` (the first selected entity), `Selection` (the middle of the selection) and `Origin` (the world origin). With `Object`, a rotation or a scale of several entities turns or scales each one around its own place.
- **Drop an asset.** Drag a `.staticModel`, `.entity` or `.particle` file from the Content Browser into the viewport. Each file creates an entity under the pointer (the drawn surface under it, else the grid, else at the distance of the target of the view; a surface farther than twenty times that distance counts as none; on a surface or on the grid, the bottom of what is drawn then stands at the height of that point, whatever the origin of the model, while a light, a camera or particles keep their origin there ([ADR-0614](../decisions/0614-what-is-dropped-in-the-view-stands-on-the-surface.md)); in a 2D view under the pointer at the depth of the target, [ADR-0606](../decisions/0606-an-asset-dropped-in-the-view-goes-under-the-pointer.md)), the next ones 2.5 units to the right; in a 2D view they form a row along X instead, each one after the right edge of what the previous one draws, with a gap of a tenth of its own width (what draws nothing takes the room of 32 units). A `.staticModel` or `.particle` entity is named after the file; an entity from a `.entity` file keeps the name of the entity of the asset and takes the file name only when that name is empty. With several files, only the last created entity is selected. History entry: `Drop Asset Entity`, or `Drop <n> Asset Entities`. With one entity selected and exactly one `.particle` dragged, the particle goes on the selected entity instead (`Add Particle System Component` or `Update Particle System Component`). A `.entity` dropped here becomes an inline copy (D3). Nothing is accepted while the viewport shows a preview of another world. While a game plays nothing is dropped, and the view says "Stop the game to drop assets." during the drag.
- **Drop a material on a model part.** Drag one `.material` onto a Static Model, in the World Viewport or in the view of an entity asset. During the drag a box surrounds the part under the pointer and a line at the top of the view names the object and the part; a release gives the material to that part only, selects the object, and records one history entry (`Edit Static Model Material`; undo gives the previous material and the previous selection back), the same choice as the Materials category of the Inspector. The part taken is the one seen: a face the renderer culls lets the pointer through. Elsewhere the line says why: no object under the pointer, an object that does not take a material (a skinned model, a sprite, a tile map, an effect) standing in front, or several materials at once. Such an object is taken by its box, wider than what it draws (a skinned model by the boxes of its joints): pointing beside it, inside the box, still refuses; turn the view to reach what is behind. Lights, cameras, volumes, sounds, lens flares, and a sprite, tile map, particle system or film with nothing to show do not stand in front. Dragged together with a model, an entity or a particle, a material is ignored. A part that has that material already is left as it is. A `.texture` can be dropped the same way: the part gets a `lit-diffuse` material that shows it, `<texture>.material` in the folder of the texture. That file is made at the first drop and reused while it shows the same texture and has no unsaved change; if the name is taken by something else, `-2`, `-3` and so on is added. Undo gives the previous material back and keeps the file. If the file cannot be written, a message says why and nothing changes. An image file such as a `.png` is not accepted. A model with a morph clip is picked on its rest shape ([ADR-0539](../decisions/0539-a-material-dropped-in-a-viewport-goes-to-the-aimed-part.md)).
- **Delete.** With the keyboard focus on the viewport (click in it), one press of the Delete key deletes the selected entities; holding the key deletes nothing more. A press while a gizmo handle is dragged is ignored: release the mouse button and press again. While a text field has the focus, the key deletes no entity. A left click outside the viewport, in the Hierarchy for example, takes the focus from the view: after selecting an entity there, the Delete key does nothing until the view has the focus again. To delete the selected entity without changing the selection, use the trash button or `Delete` in the context menu of the Hierarchy, or give the focus back with a right click in the 3D view (a middle click in the 2D view), which selects nothing, then press Delete. A left click in the view changes the selection. The view of the entity asset editor shows a preview world, where the key deletes nothing.

### The handles of the gizmo

The gizmo keeps the same size on the screen (100 pixels per axis) at any distance and zoom. In a view lower than four times the size setting, only the length of the axes, rings and squares is reduced: lines, centre and heads keep their thickness. The handle under the pointer turns yellow; during a drag the held handle stays yellow and the others fade.

| Mode | Handles | A drag |
|---|---|---|
| Move | Three arrows, three plane squares, a centre disc | Along the axis, in the plane, or facing the camera from the centre. |
| Rotate | Three rings and an outer ring | The object follows the pointer around the ring; the outer ring turns around the line of sight. Seen from less than 20 degrees of its edge, a ring follows the pointer along it. |
| Scale (R) | Three cube-tipped axes, three plane squares, a centre cube | A factor of the size at the start: 1 plus the distance dragged over the length of the axis. The centre scales all axes alike: up and to the right grows. The factor never goes below 0.01, so a mirrored object stays mirrored. |
| Uniform scale (4) | The same | Every handle gives its factor to all the axes. |

A drag is computed from where it started and where the pointer is now: the frame rate and the path of the pointer do not change the result. In the 2D view the gizmo has the X and Y handles, the XY square, the centre, and one ring around Z; a tilted object does not leave its plane.

White brackets mark the corners of every selected object. Beyond 128 selected objects they are thin plain lines, which cost far less to draw ([SelectionBracketRenderer](../../CasaEngine.Editor/Runtime/TransformGizmo/SelectionBracketRenderer.cs)).

Under a parent that mirrors (an odd number of negative scales, with the same size on the three axes), the Local and scale axes lie along those of the object as drawn, and a rotation follows the hand on it. Under a parent stretched unevenly there is no exact answer: the Local and scale axes can be off the drawn ones, and the object as drawn can turn another way than the hand ([GizmoMirroredParentTests](../../CasaEngine.Tests/Editor/TransformGizmo/GizmoMirroredParentTests.cs)).

### What a drag shows

While you drag a handle, the view you drag in shows what the drag does; other views only show the object move ([GizmoReadout](../../CasaEngine.Editor/Runtime/TransformGizmo/GizmoReadout.cs)).

| Drag | Drawing | Text |
|---|---|---|
| Move on an axis | A small circle at the old place and a dashed line to the new one | `+2.50`, signed along the axis |
| Move on a square or the centre | The same | `X +2.00  Y -0.50` (three axes for the centre in 3D), and the distance below |
| Rotate | A sector from the direction of the press; from more than one turn, the whole disc lightly and the sector of the rest | `+35.0°`, `+410.0°` |
| Scale | The handle follows the factor | `x1.25`; one value in uniform scale, two on a square |

Distances are in engine units (a pixel of the game in 2D). The decimal separator is a point whatever the language of Windows. Axes are those of the world, or of the first object in Local space and for a scale. With snapping on, the text is the value applied, and marks show up to 10 steps on each side of it; no mark is drawn when steps are closer than 6 pixels. The label stays 16 pixels from the pointer, inside the view and off the held handle when another corner allows it. Releasing, Escape or any other cancel removes all of it.

### In the Inspector

- **Rename the entity.** Type in the name box, then press Enter or leave the field; selecting something else also applies it. One typed name is one history entry `Rename Entity`; an empty name restores the former one.
- **Add Component.** The button to the right of the name box opens the dialog `Add Component`: the line `Choose the type of component to add.`, a filter that has the focus, a list of type names sorted by name, and the buttons `Add` and `Cancel`. A name stays listed when it contains every word typed, whatever the case; when nothing matches, the dialog says `No result` and `Add` is disabled. The first name listed is selected; Up and Down move the selection while the filter keeps the focus; Enter, a double-click or `Add` add it. The cross, Escape and `Cancel` close the dialog and add nothing ([editor-message-boxes.md](editor-message-boxes.md)). The new component gets a unique name and is selected. A scene component becomes a child of the selected scene component; with no root it becomes the root; any other case puts it in the component list of the entity. History entry: `Add Component`. A scene component is not added under a Sub Mesh built by a model, which is not saved: the box `Component not added` names the Static Model and offers `Add to Static Model` (the same history entry) or `Cancel`. The dialog does not open when the entity is not selected.
- **Select a component.** Click it in the component tree. Selecting an entity or the world shows the categories of that entity or world again.
- **Remove a component, move an entity under another one.** Not possible with the pointer (D15): use the remote commands `component.remove` and `entity.reparent`.

### Selection

- The selection survives Play: Stop selects again, in the viewport and the Hierarchy, what was selected when Play started (`PlaySelectionKeeper`).
- A click selects on release, so a drag never changes the selection. In the 3D view a click replaces the selection; Ctrl or Shift adds to it (`EditorViewportGizmoInput.ReadSelection`).
- In the 2D views the press selects: Ctrl adds, and Alt removes. Alt+click removes one object only, the nearest selected one under the pointer, an icon included, and never adds; with nothing selected under the pointer it does nothing. With Ctrl and Alt together, Alt wins.
- A move, rotate or scale of several entities, its undo and its redo keep them all selected. Choosing another entity in the Hierarchy replaces the selection, even with one that was part of it. A selection whose first object is a sub-component is still reduced to that component after a command. Selecting an entity in the view drops the component chosen in the Inspector, unless that component is still the first object of the view selection (as after a Ctrl+click that adds to it).
- Entities that enter or leave the world, from a script, the remote control or a drop, do not reset the selection. An entity entering changes nothing: several selected entities, a selected sub-component, a selected handle and a drag in progress stay. A selected entity that leaves is removed from the selection alone, and a drag that was moving it is cancelled. When the leaving entity is the first of the selection, the one the Hierarchy and the Inspector show, or when the world is cleared, the whole selection is cleared.
- A selected entity whose component has handles, such as a spline, shows them: a click on one selects it and keeps the entity selected. The handles win over the icons and the entities; see [viewport-component-handles.md](viewport-component-handles.md).
- In front of the world come, from the back to the front: the wire overlays (camera frustum, light arrows, joints, hidden-entity boxes), the icons of cameras and lights, then the gizmo, in the 2D view as in the 3D view. Only the handles of a component, such as the points of a spline, are drawn over the gizmo. A click on a camera or light icon selects the entity of that icon; the icon wins over what is drawn behind or in front of it. A click on a gizmo handle does not change the selection. The centre handle (8 pixels around the gizmo, 14 around an axis that points at the camera) lies over the centre of the selected object: a click there takes the handle, so clicking again at that place takes nothing behind, and an object drawn in front of that point cannot be taken there.
- A click takes what is drawn under the pointer, the nearest first: the visible triangles of a static model, the joint boxes of an animated mesh, the whole rectangle of a sprite (transparent corners included), of a tile map (empty cells included), of particles and of a video. A model or an animated mesh of the `Background` render layer is taken only after everything else under the pointer, wherever it is. Sprites are taken in the order the renderer draws them. At the same distance, as between sprites of the same Z, that is the 2D sort key, then a translucent sprite over an opaque one, then the larger `DrawOrder`, then the later entity of the world. Translucent sprites in front of the first opaque thing are taken in that order whatever their Z, as they are seen. An animated sprite is taken in the XY plane it is drawn in, even on a turned entity. The textures are not read: a whole triangle counts, so the transparent pixels of a model, as around the leaves of foliage, take the click. So a click beside a rotated bar, or through a hole of a model, does not take it, and a face the renderer culls is not taken. A sprite turned to the camera is taken where it shows. Nothing beyond the far plane of the camera is taken.
- An entity that draws nothing, such as a light, a camera, a volume, a sound, a spline, a player start, a physics body, an empty entity or one whose asset is missing, is taken by the small boxes of its scene components. A box that holds the camera is ignored: a volume around you does not take the click, select it from outside or in the Hierarchy. An entity with no root component cannot be clicked. With `Hid.` off, hidden entities are not picked; with it on, a hidden entity the view shows takes the click. A disabled entity, or one under a disabled entity, is never picked in the view, neither by its drawing, its box nor its icon: select it in the Hierarchy, where its gizmo and its component handles then work as usual.
- With Ctrl (or Shift in 3D), a click adds the nearest entity under the pointer that is not selected yet and never removes one: on a selected entity it adds the one behind. A camera or light icon keeps the click even when its entity is already selected.
- Clicking again at the same place takes the object behind: each plain click gives the next one of those under the pointer, then the first again after the last. "The same place" is closer than the `Click / drag threshold` preference (4 pixels) to the first click of the series, with a camera that has not moved, the object given by the click before still selected alone. The series starts again from the nearest after a click elsewhere, a camera move, a click with Ctrl, Shift or Alt, a gizmo drag (even a cancelled one), Escape, a choice in the Hierarchy, a deletion, an entity leaving the world or another world. A gizmo handle under the pointer takes the press, so it does not go behind: the gizmo of the selected object stands at its origin, so click beside it. With a single object under the pointer nothing changes, and its selected component handle stays. There is no time limit, and the viewport has no double-click.
- The Escape key clears the gizmo selection (3D and 2D views, when the view has the keyboard). During a drag of the gizmo the first press cancels the drag and keeps the selection. With a component handle selected, it first cancels its drag, then drops the handle.
- What each panel shows. The Hierarchy highlights and counts every entity the viewport selected. The Inspector shows the first selected entity. The viewport shows the gizmo on every entity it selected. A click on a Hierarchy row selects that entity alone: there is no Ctrl+click in the Hierarchy (D14).

### Remote commands

The same edits can be done from outside with [the remote control](editor-remote-control.md): `world.entities` and `entity.get` read the world; `entity.create` (with an optional `parent_id`), `entity.rename`, `entity.delete`, `entity.duplicate`, `entity.reparent`, `component.types`, `component.add`, `component.remove` and `property.set` edit it; `selection.get` and `selection.set` read and set the selection; `history.undo` and `history.redo` step the history; `project.save` saves. Each edit is one history entry, so a person can undo what an agent did. `entity.create` with a `parent_id` makes a child that the save does not write (D5, observed). `property.set` names a property as `entity.get` lists it, for example `LocalPosition`, and takes the values listed in the remote control guide.

## Editable properties

### World

| Category | Rows (labels on screen) |
|---|---|
| `Script` | `Script` |
| `Game Modes` | `Game Mode`, `Default Pawn`, `Gameplay Mode`, `Mode Class` (only with a gameplay mode) |
| `Environment` | `Background Mode`, `Background Color`, `Environment Asset`, `Background Cubemap`, `Reflection Cubemap`, `Ambient Tint`, `Ambient Intensity`, `Ambient Source`, `Specular Intensity`, `Color Pipeline`, `Tonemapper`, `Exposure`, `Anti-Aliasing`, `SSAO`, `SSAO Radius`, `SSAO Intensity`, `SSAO Bias`, `Bloom`, `Bloom Threshold`, `Bloom Intensity`, `Bloom Radius`, and the button `Rebuild Environment` |
| `Directional Shadows (V1)` | `Enabled`, `Resolution`, `Depth Bias`, `Normal Bias`, `Max Distance`, `Mode`, `Shadow Color`, `Filter Radius`, `Filter Taps`, `Fade Distance`, `Depth Range` |

All the rows are always shown (`EntityDetailsPanel.AddWorldEnvironmentCategory`). The numeric rows have a minimum of 0 (`NonNegative` in the code). Every change is one history entry named like `Change Environment Background Color` or `Toggle Bloom`. Choosing a `Game Mode` rebuilds the tree; `Default Pawn` writes the game mode asset, a file shared by every world that uses it, and it is saved by `File > Save` before the world.

### Create and set a gameplay mode

1. In the Content Browser, right-click a folder and choose **Create Gameplay Mode**. A `NewGameplayMode.gameplayMode` file (`NewGameplayMode_2` and so on when the name is taken) is added to the folder and to the asset catalog. The creation is one entry of the Content Browser history: undo takes the file and its entry back, redo gives them again. A creation that fails leaves neither.
2. Select the world in the Hierarchy and choose the mode in `Gameplay Mode`.
3. Choose its class in `Mode Class`. The list holds the public, concrete `GameplayMode` classes with a parameterless constructor of the loaded project and plugin assemblies. A name that no longer resolves is kept, shown with a warning and a message, and never cleared by the editor.

The class belongs to the mode asset, shared by every world that uses it. Like `Default Pawn`, it goes through the world history and the `.gameplayMode` file is written by `File > Save`. See [the gameplay mode guide](../engine/gameplay-mode.md).

![The world selected, with the gameplay mode and its class in the Inspector, and the created mode in the Content Browser](../images/editor/world-gameplay-mode.png)

### Entity

| Category | Rows |
|---|---|
| `Script` | `Script` (history `Change Entity Script`) |
| `Entity` | `Visible in game`, `Policy Source`, `Mobility`, `Tick Policy`, `Render Policy`, and the read-only `Effective runtime policy` |

`Policy Source` is `EngineDefault` for a new entity; the three policy rows are enabled only when it is `Explicit`. `Visible in game` is the entity's own `is_visible`; turning it off dims the name in the Hierarchy (history `Change Entity Visibility`).

### Component

The rows come from the editor of the component type (`ComponentEditorRegistry`), in this order of precedence: `StaticModelComponent` (the `Model` category with `Model Asset`, the `Materials` category), `StaticModelSubMeshComponent` (a read-only `Mesh` category and a `Materials` category that sets the material of its parts: no `Transform` nor `Properties`, and `Sub Mesh` is not offered by Add Component), `LightComponent`, `CutsceneBindingComponent`, `CameraComponent` (the `Camera` category with `FieldOfView`, `Near Plane`, `Far Plane`), physics components, any other `SceneComponent` (the `Transform` category), and any other component (a `Properties` category, or `No editable properties are available yet for this component.`). A `SceneComponent` editor starts with the `Transform` category:

| Row | Meaning |
|---|---|
| `Position` | The local position, three numbers. The reset button goes to 0, 0, 0. |
| `Rotation` | The local rotation as yaw, pitch and roll in radians. The reset button goes to 0, 0, 0. |
| `Scale` | The local scale. The reset button goes to 1, 1, 1. |

An unrotated component reads 0, 0, 0 in the `Rotation` row. Each box writes the three displayed angles back as one rotation, so changing one box leaves the other two as they are while the pitch stays between -π/2 and π/2. A pitch typed beyond that range is shown, after the write, as other angles of the same rotation (the pitch 2 reads as π − 2, with the yaw and the roll turned by half a turn). At a pitch of ±π/2 the roll reads 0 and the yaw holds the whole rotation.

The numeric rows follow the controls of [editor-inspector.md](editor-inspector.md). An edit of a component property is the history entry `Edit <display name> <property>`, for example `Edit Arrow Position` for the `Position` row of an `Arrow` component (the history entry takes the label of the row). The remote `property.set` names the property instead: its entry reads `Edit Arrow LocalPosition`. Each box of a vector row records its own entry, so typing in two boxes makes two entries. The `Near Plane` and `Far Plane` rows only have a lower bound, 0.001 and 0.01: nothing stops a near plane larger than the far plane (D19).

![The Arrow component selected: Transform with Position 3, 0, 1, Model Asset None, and the Inspector tree](../images/editor/world-editing-component-transform.png)

## Workflow

1. Open the project. The world opens in the viewport.
2. In the Hierarchy, click the world row, then the first toolbar button. An entity `Entity` appears, selected.
3. Rename it with `Rename` in the context menu.
4. In the Inspector, click the add-component button, choose a type, click `Add`.
5. Drag a handle of the gizmo, or edit `Position` in the `Transform` category.
6. Undo with Ctrl+Z, redo with Ctrl+Y.
7. Save with `File > Save` or Ctrl+S.

The [tutorial](../tutorials/first-world-in-the-editor.md) replays this path, says which steps went through the remote control, and shows what the file holds afterwards.

## Shortcuts

The gizmo keys work when the viewport has the keyboard focus. All of W, E, R, 4, O, I and P are ignored while Ctrl is held or while a handle is dragged; W, E and R are also ignored while the right mouse button is held (`EditorViewportGizmoInput.ReadModeKey`, `ReadToggleKey`).

| Keys | Action | Code |
|---|---|---|
| W, E, R | Move, Rotate, Scale (non-uniform) | `EditorViewportGizmoInput.cs` |
| 4 | Uniform scale: every handle gives the same factor to all the axes | `EditorViewportGizmoInput.cs` |
| O | Switch between local and world space | `EditorViewportGizmoController.cs` |
| I | Snapping on or off | `EditorViewportGizmoController.cs` |
| P | Next pivot | `EditorViewportGizmoController.cs` |
| Shift (held) | Precision, the hand and the snap step divided by 10 | `EditorViewportGizmoController.cs`, `TransformGizmo/GizmoGesture.cs` |
| Esc | Clear the gizmo selection | `EditorViewportGizmoController.cs` |
| Delete | Delete the selected entities, once per press, viewport focused | `EditorViewportGizmoInput.cs`, `WorldViewportPanel.cs` |
| Insert, Delete | With a component handle selected: insert or delete a point, never the entity | [viewport-component-handles.md](viewport-component-handles.md) |
| F | Frame the selected entity (right button up) | [viewport-camera-controls.md](viewport-camera-controls.md) |
| Ctrl+Z | Undo | `GameEditor.cs` |
| Ctrl+Y, Ctrl+Shift+Z | Redo | `GameEditor.cs` |
| Ctrl+S | Save the project, like `File > Save` | `GameEditor.cs` |
| F5, Shift+F5 | Start, stop Play | `GameEditor.cs` |
| Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V | Do not act on entities, like the `Duplicate`, `Cut`, `Copy` and `Paste` entries of the `Edit` menu (D9) | `GameEditor.cs` |

The editor-wide keys are ignored while a text box that can be edited, a context menu or a modal overlay has the keyboard (`GameEditor.IsEditorShellCapturingKeyboard`, which calls `ShouldCaptureGameplayInput` of MGUI). Behind an open modal window (a dialog) none of them acts, whatever has the focus in it (`GameEditor.ReadEditorShortcut`). A box of the Inspector commits its text on Enter or when it loses the keyboard focus; Enter does not take the focus away, so Ctrl+Z, Ctrl+Y and Ctrl+S are ignored after a typed value until another control takes the focus: a click in the World Viewport, a click on a row of the component tree or the opening of a menu of the menu bar does it; Escape and a click on an empty area of the window do not (read in the code, not tried in the editor). The keys of the camera are in [viewport-camera-controls.md](viewport-camera-controls.md).

## Saving

- `File > Save` and Ctrl+S call `GameEditor.SaveCurrentProject`: it refuses during Play and without a project, writes the modified asset documents, the modified game modes, the shared assets edited through [component handles](viewport-component-handles.md), then the current world and the project settings, then the asset catalog. The log gets `Project saved: <project file>` when nothing is left modified; when a UI screen, another asset document or a game mode was not written, it gets a warning naming what is left modified instead; a failed world write logs neither. The tab loses its ` *`. Before the save, `File > Save` and Ctrl+S ask about the UI screens and the entity assets that another program changed ([ui-screens-editor.md](ui-screens-editor.md#saving), [asset-documents.md](asset-documents.md)).
- The world is written to its file as JSON by `EditorWorldWriter.SaveWorld`. On `EmptyProject` the save also rewrote `AssetInfos.json` and `empty.json`; the [tutorial](../tutorials/first-world-in-the-editor.md#ordered-steps) lists the differences.
- An entity that references a `.entity` asset only saves its position, rotation and scale: its new name, its added components and the other property changes are lost on reload (D1). Child entities are not written (D5, and D18 of [the world and entities review](../audits/retrodoc-review-world-and-entities.md)).
- A locked or read-only world file does not close the editor: a `Save Project` box names the error, the log gets it, and the world stays modified (`GameEditor.TryPersistWorld`, `EditorWorldWriterTests`; replayed with a read-only world through `project.save`). The other asset documents written before the world keep their new content; the project settings and the asset catalog are not written.
- The remote command `project.save` does the save from outside, without the question about the files changed by another program. It fails when the world (or a game mode) or a UI screen was not written; a failed write of another asset document is only logged.

## Undo and redo

- Every edit above is one entry of the world history (context `World`, panel `World Viewport`), whichever panel made it; see [editor-history.md](editor-history.md). Entries seen: `Add Entity`, `Duplicate Entity`, `Delete Entity`, `Delete <n> Entities`, `Rename Entity`, `Add Component`, `Move Entity`, `Rotate Entity`, `Scale Entity`, `Drop Asset Entity`, `Edit <type> <property>`, `Change Entity Visibility`, `Pilot Camera`.
- Ctrl+Z, Ctrl+Y, and `Edit > Undo` and `Edit > Redo` act on the history of the active document. The menu entries carry the description of the entry: `Undo <description>`.
- Undoing an `Add Entity` removes the entity; undoing a `Delete Entity` puts the same entity back, with its components and children, at the place it had: among its siblings, in the Hierarchy and in the saved file ([ADR-0605](../decisions/0605-undoing-a-deletion-gives-the-entity-its-place-back.md)). For an entity that comes from a `.entity` asset, the reference to the asset is lost by this (D2).
- A drag of the gizmo that is interrupted, for example by a release outside a 2D view, is cancelled: the object goes back and there is no entry.
- The modified mark follows the save point: after the replay in the tutorial, undoing everything back to the empty world left the tab marked modified (` *`), and redoing the same entries brought it back to unmodified.
- Edits are refused during Play.

## Limitations

- D1: an entity of the world that references a `.entity` asset only saves its pose; rename, added components and changed properties are lost on reload, without a message. See [the review](../audits/retrodoc-review-world-editing.md).
- D2: Delete then Undo, and moving an entity under another one, turn such an entity into an inline entity and put it at the end of the list. See [the review](../audits/retrodoc-review-world-editing.md).
- D3: a `.entity` file dropped in the viewport becomes an inline copy with no link to the asset. See [the review](../audits/retrodoc-review-world-editing.md).
- D5: `Add Entity` with an entity selected, and `Duplicate` of a child, create a child that is shown but not saved. The remote `entity.create` with `parent_id` gave the same: the file was byte-identical after the save. See [the review](../audits/retrodoc-review-world-editing.md) and D18 of [the world and entities review](../audits/retrodoc-review-world-and-entities.md).
- D8: in the 2D views a drag of the gizmo is not captured; releasing the button outside the view cancels it. See [the review](../audits/retrodoc-review-world-editing.md).
- D9: Ctrl+D, Ctrl+C, Ctrl+X and Ctrl+V, and the `Duplicate`, `Cut`, `Copy` and `Paste` entries of the `Edit` menu that call the same methods, act only when the document in front is a cutscene or a UI screen, never on entities. Entities cannot be copied, cut or pasted; only the `Duplicate` of the Hierarchy exists. See [the review](../audits/retrodoc-review-world-editing.md).
- D13: a scale handle writes the local scale along the axes of the first selected object, also in World space. See [the review](../audits/retrodoc-review-world-editing.md).
- D14: the viewport can select several entities; the Hierarchy shows them, deletes and duplicates them all, but selects only one by a click, and the Inspector only edits the first. See [the review](../audits/retrodoc-review-world-editing.md).
- D15: there is no way with the pointer to remove a component or to move an entity under another one. See [the review](../audits/retrodoc-review-world-editing.md).
- D17: names with `[` in the Hierarchy and in component labels are read as markup. See [the review](../audits/retrodoc-review-world-editing.md).
- `Near Plane` and `Far Plane` of a camera refuse a value that would put the near plane at or beyond the far one: nothing changes and the log says why.
- A child component turned under a parent with a non-uniform scale can have its drawn axes sheared: the scale read gives the drawn length of each axis, not that shape; `Position` and `Orientation` compose like the matrices ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- The component list of the Add Component dialog is built when the dialog opens; the remote `component.types` keeps the list of its first call (X1 of [the review](../audits/retrodoc-review-world-editing.md)).
- Not verified: the menu entry `Create Gameplay Mode` and the `Mode Class` list were not clicked with a pointer: a temporary driver called the same methods and set the same list in the running editor.
- Not verified: no pointer was used in the editor. The panels, the toolbar and the results of edits were seen on captures taken through the remote control; the clicks, drags, keys, context menu, dialogs (`Add Component`, `Rename Entity`), drops from the Content Browser, the gizmo drag and the `Edit` menu come from the code. The `Play` and `Pause` buttons were not checked.

## Screenshots

| File | Shows |
|---|---|
| [world-editing-main-window.png](../images/editor/world-editing-main-window.png) | The editor window with `Crate` selected: Hierarchy, viewport with the move gizmo, Inspector with the entity properties. The name box label is cut to `Entit`. |
| [world-editing-component-transform.png](../images/editor/world-editing-component-transform.png) | The `Arrow` component selected after its position was set to 3, 0, 1: the Transform and Model categories. `Rotation` reads 0, 0, 0. |
| [world-gameplay-mode.png](../images/editor/world-gameplay-mode.png) | A gameplay mode created in `Modes`, and the world Inspector with `Gameplay Mode` and `Mode Class`. |
| [world-editing-camera-preview.png](../images/editor/world-editing-camera-preview.png) | A selected perspective camera: its yellow frustum and the corner preview labelled `Cam`. See [world-viewport-cameras.md](world-viewport-cameras.md). |
| [world-editing-add-component.png](../images/editor/world-editing-add-component.png) | The `Add Component` window filtered on `mesh`. |

The first and the camera pictures were taken on a temporary copy of `Projects/EmptyProject` and the gameplay mode picture on a copy of `Projects/PluginSample`; replaying the rows of [../images/README.md](../images/README.md) takes them again. Manual captures to take: the context menu of the Hierarchy, the `Rename Entity` dialog, and the gizmo in rotate and scale modes.

## Links

- [Engine guide: worlds and entities](../engine/world-and-entities.md) and [architecture of world editing](../architecture/world-editing.md)
- [Tutorial: First world in the editor](../tutorials/first-world-in-the-editor.md)
- [world-and-entities-editor.md](world-and-entities-editor.md), [editor-inspector.md](editor-inspector.md), [editor-history.md](editor-history.md), [editor-shell.md](editor-shell.md), [editor-remote-control.md](editor-remote-control.md)
- [viewport-component-handles.md](viewport-component-handles.md), [viewport-camera-controls.md](viewport-camera-controls.md), [world-viewport-cameras.md](world-viewport-cameras.md), [world-viewport-hidden-entities-and-up-axis.md](world-viewport-hidden-entities-and-up-axis.md), [editor-2d-viewport.md](editor-2d-viewport.md)
- Decisions: [ADR-0089](../decisions/0089-viewport-camera-navigation-follows-unreal.md) (viewport controls), [ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md) (remote control), [ADR-0252](../decisions/0252-the-editor-enters-an-entity-before-restoring-its-flags.md) (entity flags on undo)
- [Review of the system](../audits/retrodoc-review-world-editing.md)
