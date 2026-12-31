# Transform gizmo of the editor: state, defects, and what to do with GizmoTool

- Date: 2026-12-31
- Commit read and measured: `efed95ba1`
- Question of the author: audit the gizmo; if the changes are large, plan to delete the project and recreate everything in the editor project.
- Method: code reading; two throwaway programs outside the repository, one on the class alone and one on the real controller and component with a graphics device (section 9); public source and documentation of other tools. No fix, no production code changed, no editor launched.
- Reading: **[measured]** comes from a run, **[read]** from the code, **[estimate]** is not proven. "Gizmo" is the move, rotate and scale tool; "handle" is a part of it that can be grabbed.

## 1. Short answers

1. **Delete `GizmoTool` and recreate the gizmo in `CasaEngine.Editor` (option C).** Moving is sound since December 2026. Rotating, scaling, finding the handle under the pointer and the size on screen are each wrong in their principle, not in a detail.
2. **24 defects: 8 major, 8 medium, 8 minor** (section 3).
3. **The five that hurt most:** the angle of a rotation depends on the frame rate; in rotate and scale modes, invisible handles near the world origin catch the click; scaling flattens a mirrored object; the result of a scale depends on the camera distance and on the path of the pointer; about one press in four on a drawn axis line finds nothing.
4. **Nothing justifies a separate project any more.** Only the editor uses it.
5. **About 170 of its 1,755 lines are worth keeping as they are**, plus the rules and tests around them. Everything the author validated stays (section 6).
6. **The two approved selection changes stay, and go first.** They take the selection out of the gizmo, so there is less to recreate.

## 2. State of things [read]

### The project

| Item | Fact |
|---|---|
| Content | `GizmoTool/GizmoTools.csproj`, 10 C# files, 1,755 lines, of which `Gizmo.cs` has 1,480 |
| Origin | "XNA 3D Gizmo (Component)" by Tom Looman, Ms-PL according to the header of `Gizmo.cs`; added on 2023-02-21 (`5fe4c55dc`) |
| Written for CasaEngine | `GizmoDragPlane.cs` (130 lines) and `GizmoRay.cs` (41 lines) |
| Packages | MonoGame, and FontStashSharp, which no code uses |
| Users | `CasaEngine.Editor`, and `CasaEngine.Tests` through it. No demo, launcher or runtime code |

Game repositories were not searched. They cannot reach it through the runtime, which does not reference it.

**Why it is separate:** history. The runtime used to reference it, and ADR-0178 ended that. The separation now has a cost: `GizmoRay` repeats `RayHelper` of the engine only because the project cannot reference the engine.

### The layers

| Layer | Lines | Role |
|---|---:|---|
| `Gizmo` | 1,480 | input, selection, picking, maths, drawing |
| `TransformGizmoComponent` | 249 | applies the changes; its namespace still says `CasaEngine.Framework` |
| `GizmoTransformableAdapter` | 36 | wraps one interface in an identical one |
| `EditorViewportGizmoController` | 1,249 | gestures, history, component handles, selection |
| `EditorViewportGizmoInput` | 242 | keyboard and click rules, without graphics |

Duplicates:

- `ITransformable` (GizmoTool) and `ITransformableObject` (runtime) have the same members. The adapter exists only to join them.
- The mode and the space are kept in both the controller and the gizmo.
- The gizmo is updated by three paths: `Update`, `RefreshPresentation` and `DrawForView`.

Code with no effect: `CopyTriggered` (raised, no listener), `ToggleActiveSpace`, `SelectionBoxesIsVisible`, `SceneWorld` (always identity), the font loading, the X1 and X2 buttons, and a `Normalize()` applied to a copy (`Gizmo.cs:1463`).

## 3. Defects

Line numbers are those of `GizmoTool/Gizmo.cs` unless stated.

### Major: wrong result, or function not usable

| # | Defect | Proof |
|---|---|---|
| G1 | **The angle of a rotation depends on the frame rate.** The pointer step is multiplied by the duration of the frame (565-566). | [measured] The same 60 px gesture in 0.5 s turns 114.6° at 30 images/s, 57.3° at 60, 23.9° at 144, 14.3° at 240. 100 px during one 0.5 s stall turns 2,865°. A pointer that goes out in a slow image and returns in a fast one leaves 58°. |
| G2 | **A rotation does not follow the handle.** Only horizontal movement counts, whatever the ring and the point of view, and Z turns the other way (604). | [measured] 300 px down: 0°. 40 px right: +38.2° on X and Y, -38.2° on Z. |
| G3 | **In rotate and scale modes, part of the handles is tested near the world origin instead of on the gizmo.** The ray is converted to gizmo space in translate mode only (897-903). Rotate mode has invisible handles there, and the plane squares of scale mode are dead on the gizmo. | [measured] Object at (8,0,0): 34 % of the active area in rotate and 48 % in scale is more than 60 px from the gizmo. A press 251 px away from the object turned it by 47.7° and recorded "Rotate Entity". The XY square gives nothing, except when the object is at the origin. |
| G4 | **Scaling destroys a mirrored object.** Every negative scale is clamped to 0, on all axes (`TransformGizmoComponent.GizmoScaleEvent`). | [measured] From (-1,1,1): pulling Y gives (0, 1.139, 1); uniform gives (0, 1.055, 1.055). The object becomes flat. |
| G5 | **The result of a scale depends on the camera distance and on the path.** The scale adds world units instead of multiplying by a ratio, and accumulates each image. | [measured] Same gesture on screen, scale 1: 1.43 with the eye at 5, 2.74 at 20, 174.91 at 2,000. Scale 100 becomes 101.74 and 0.01 becomes 1.75. Uniform, 20 returns to the start: 0.092. Once at 0, it stays at 0 for the rest of the gesture. |
| G6 | **The grab zones are not where the handles are drawn.** The boxes start at the line and extend to one side only (114-124). | [measured] Pointer exactly on a drawn axis line, 600 directions: right axis 74.2 %, nothing 23.9 %, a plane 1.5 %. On the squares seen from the front: right plane 53.0 %. |
| G7 | **The size on screen is not constant.** It uses the camera distance only, not the field of view, the view height or the orthographic height (697). | [measured] Real 2D view: axis of 13, 78 or 546 px according to the zoom. In perspective: 56 px in a 300 px view, with a grab zone 2.9 px wide; 407 px in a 2,160 px view. |
| G8 | **No rotation around Z in 2D**, the only useful one there (951). X and Y are offered and tip the object out of its plane. Already noted as D21 of `retrodoc-review-world-editing.md`. | [measured] Handles found over the whole view: X and Y only. |

### Medium: surprising, or missing where it is expected

| # | Defect | Proof |
|---|---|---|
| G9 | **Local space is ignored in rotate and scale**, although the toolbar shows it as active. In scale, the handles follow the world but change the local axes. | [measured] Object turned 90° around Z: the world X handle changes the size along world Y. |
| G10 | **A mode key works during a gesture.** | [measured] E during a move: one gesture moves and turns the object by 38.2°, recorded as "Move Entity". |
| G11 | **The handle under the pointer is one image late**, and stays active when the pointer leaves the view. ADR-0089 accepts the delay as a limit; the effect is larger than it suggests. | [measured] A press 580 px away right after a fast move drags the object. After leaving the view, a press on an empty place dragged it by 3.5 units. |
| G12 | **Snap and pivot have no visible state or setting.** Steps are fixed at 5 units, 30° and 0.5 (185-187); keys I and P change them without feedback. Snap is relative: an object off the grid never joins it. | [measured] From X = 1.3, step 5: 6.3. [read] No toolbar control. |
| G13 | **Several objects scale in place** instead of around the pivot, while rotation does use the pivot. | [measured] Scale 2 around the centre: positions unchanged. |
| G14 | **A child under a mirrored or uneven parent turns wrongly on screen.** | [measured] +28.6° asked: -28.6° drawn under (-1,1,1), 17.1° under (3,1,1). An uneven parent has no exact answer; a mirrored one does. |
| G15 | **A multiple selection falls to one object after a command.** Already covered by the approved plan (task 1.2). | [read] `GameEditor.RefreshWorldSelectionViews` |
| G16 | **Weak readability.** One-pixel lines without anti-aliasing; pure red, green and blue; on hover only the line turns gold, not the cone. Rotation shows small arcs at the ends of the axes instead of rings around the object. Uniform hover turns every cube red. | [measured] screenshots; [read] the view target has no multisampling |

### Minor

| # | Defect | Proof |
|---|---|---|
| G17 | Far from the origin, small steps are rounded: +1.9 % at 10,000 units, and nothing moves by slow steps at 1,000,000. A calculation from the start of the gesture avoids the accumulation, not the limit of `float`. | [measured] |
| G18 | `Draw` throws when the view matrix is identity: camera at the origin looking at -Z (1119). | [measured] |
| G19 | Ctrl+O, Ctrl+P and Ctrl+4 act like O, P and 4, while W, E and R are ignored with Ctrl. | [measured] |
| G20 | A drag allocates 56 bytes (move, scale) or 104 bytes (rotate) per object and per image. | [measured] |
| G21 | Handles are drawn in the fixed order X, Y, Z with no depth between them: a far one can cover a near one. | [read], visible on the screenshots |
| G22 | Eye exactly on an axis: translate offers mostly nothing or a plane. Eye 0.05 away: no axis can be grabbed. | [measured] |
| G23 | Dead code, unused package, own mouse reader (section 2). | [read] |
| G24 | The Ms-PL text is not in `Licences/`. Already noted as D20 of `retrodoc-review-world-editing.md`. | [read] |

### What works

- **Move:** follows the pointer exactly on axes and planes, at every angle, in world and local space (ADR-0433).
- **Gestures:** one history entry; Escape, focus loss, Play and a saved project handled (ADR-0441). Read, not re-run: see section 9.
- **Parent and child selected together:** only the parent is transformed.
- **Drift:** none measurable after 20,000 images at an even rate.
- **Drawing:** states restored; 5 draws (8 on uniform hover); 0 bytes per image when idle, hovering or drawing.
- **Always on top of objects:** a choice shared with the other editors read, not a defect.

## 4. Interaction: what exists, what is missing

| Function | Today | Other tools (section 5) |
|---|---|---|
| Axes and planes | yes | yes |
| Centre handle: move in the view plane, uniform scale | uniform scale through a separate mode | common |
| Rotation rings, ring facing the camera | small arcs, no view ring | common |
| World and local | move only | all |
| Parent space | no | rare; not needed now |
| Pivot | centre, object or world origin; P key, not shown | Unity, Blender |
| Snap | I key, fixed steps, not shown | all, with settings |
| Finer movement | Shift, ×0.1 | Blender |
| Value shown during the gesture | no | Godot, Blender |
| Numeric input during the gesture | no | Godot, Blender |
| Duplicate while dragging | no; Ctrl raises an event nobody hears | Unreal, Stride |
| Snap to a surface or a vertex | no | Unity, Unreal |
| Cursor change | no | not compared |
| Cancel with Escape | yes | common |

Handle priority: component handles and the gizmo come before the selection. This is the rule the author confirmed.

## 5. How the others calculate

The sources read share one principle: **keep the state at the press, and derive the result from the pointer position on an axis, a plane or a ring**. ImGuizmo and O3DE still pass from one angle to the next in rotation, but those angles come from geometry; none of the sources read multiplies by the duration of a frame as G1 does. Calculating from the press removes G1, G5 and the path effects at once.

| Tool | Move and scale | Rotate | Size | Licence |
|---|---|---|---|---|
| [ImGuizmo](https://github.com/CedricGuillemet/ImGuizmo/blob/5b473bc30438dc128520b90b688745bca85c4a91/src/ImGuizmo.cpp) | ray on a plane, from the origin stored at the press | angle on the plane of the ring | constant in clip space | MIT |
| [im3d](https://github.com/john-chapman/im3d/blob/3fd7afaf3192ed50bca29c191969aa41252b53d5/im3d.cpp) | nearest point between the ray and the axis | stored angle | set by the application | MIT |
| [transform-gizmo](https://github.com/urholaukkarinen/transform-gizmo/tree/07a951ec17ebff2de4608b711ee0544ff2c8063c) | from the start | angle on screen; view ring; angle drawn as a sector | pixels, with a pick tolerance in pixels | MIT or Apache 2.0 |
| [Stride](https://github.com/stride3d/stride/tree/7a3082660cb172ad6630d49b62051480b9434edc/sources/editor/Stride.Assets.Editor/AssetEditors/Gizmos) | from the click; a code comment says why not steps | from the click | constant in pixels, for perspective and orthographic views | MIT |
| [O3DE](https://github.com/o3de/o3de/tree/45f87d417b32832ccf0ba6a4475c65190fcb51c9/Code/Framework/AzToolsFramework/AzToolsFramework/Manipulators) | stored start state | plane of the axis, or of the view when the ring is seen edge-on; radians summed, then snapped | screen to world factor | see the repository |
| [Godot 4.5](https://github.com/godotengine/godot/blob/4.5-stable/editor/scene/3d/node_3d_editor_plugin.cpp) | ray at the click against the current ray | signed angle, or a line when the ring is seen edge-on | constant in pixels, smaller under 400 px | MIT |

Documentation only, calculation not verified:

- **Unity:** [positioning](https://docs.unity3d.com/6000.1/Documentation/Manual/PositioningGameObjects.html), [grid snapping](https://docs.unity3d.com/6000.0/Documentation/Manual/GridSnapping.html), [`GetHandleSize`](https://docs.unity3d.com/6000.1/Documentation/ScriptReference/HandleUtility.GetHandleSize.html), which gives a constant size on screen.
- **Unreal:** [transforming actors](https://dev.epicgames.com/documentation/unreal-engine/transforming-actors-in-unreal-engine), [snapping](https://dev.epicgames.com/documentation/en-us/unreal-engine/actor-snapping-in-unreal-engine). Seen through search extracts, not read in full. Scale is always local there.
- **Blender:** [precision](https://docs.blender.org/manual/en/latest/scene_layout/object/editing/transform/control/precision.html), [numeric input](https://docs.blender.org/manual/en/latest/scene_layout/object/editing/transform/control/numeric_input.html), [pivot](https://docs.blender.org/manual/en/latest/editors/3dview/controls/pivot_point/index.html). Same limit.

The formulas are ordinary geometry and can be written without copying. If code is copied from an MIT source, its notice goes in `Licences/`.

## 6. Choices that must stay

| Choice | Source |
|---|---|
| Move plane fixed at the press; limits of 10°, 20° and 5°; handles visible and usable at every angle; a change of space applies to the next drag | ADR-0433, trial by the author on 2026-12-24 |
| A gesture is one history entry, none if nothing changed; Escape cancels it first, then clears the selection; cancelled by Play, save, undo, another command, a dialog or focus loss; 2D exit rules; remote command rules | ADR-0441 (status still Proposed, fix asked by the author) |
| Component handles use the same gizmo and only move | ADR-0398 |
| W, E, R, 4; ignored with the right button or Ctrl; a gizmo press moves no camera; Delete once per press | ADR-0089 |
| Rays from the view, valid with an infinite far plane | ADR-0121 |
| World pose rules for children and bodies | ADR-0428, 0432, 0547 |
| Nested component turns correctly in world space | accepted 2026-12-23 (`2ce1b409d`) |
| Parent and child selected: only the parent is transformed; undo restores the local poses | accepted 2026-12-24 |
| 2D moves limited to X, Y and XY | tile map work, author trial still pending |
| No gizmo while piloting a camera; not affected by the up axis | ADR-0276, ADR-0273 |
| A handle under the mouse has priority over the selection; Ctrl+click does not remove | selection plan, 2026-12-31 |

ADR-0433 leaves the calculation of rotation out of its scope, so G1 and G2 contradict no validated choice.

## 7. Tests and reuse

Targeted tests run without a graphics device: **124 passed, 0 failed**. They pass because they do not cover what is wrong: no test checks the grab zones, the angle for a gesture, the meaning of a scale, the size on screen, or local space in rotate and scale. Several reach private fields by reflection or create the object without its constructor, because input, maths and drawing live in one class.

| Reused | What |
|---|---|
| As is | `GizmoDragPlane`; the ray, through the existing `RayHelper` or `GizmoRay` after a comparison at an infinite far plane |
| With small changes | `EditorViewportGizmoInput`; the gestures, history and component handles of the controller; `FollowsASelectedAncestor` |
| Tests kept | grazing angles, rays, gestures, parent and child, component handles, keyboard; the ones using reflection move to the new API |
| Gone | `Gizmo`, `Geometry`, `ITransformable`, `GizmoTransformableAdapter`, `TransformationEventArgs`, `TransformGizmoComponent`, the project and its unused package |

`ITransformableObject` stays in the runtime, which uses it in `World` and `SceneComponent`. Only its comment names GizmoTools.

## 8. Decision

### The three options

Line and commit counts are **[estimate]**.

| | A. Fix in place | B. Move, then fix | C. Delete and recreate |
|---|---|---|---|
| Work | about 9 commits; most of `Gizmo.cs` rewritten | the same, plus 1 or 2 to move | about 7 commits; 800 to 1,100 new lines for about 2,000 removed |
| Gain | the defects | the defects, one project less | the defects, one project and four layers less, maths tested without a graphics device |
| Risk | low at each step; each fix works around the mixed class | the same, and a large move that hides the changes | one switch commit to check with care |
| Left at the end | separate project, duplicate interface, third-party base | mixed class, third-party base | nothing old |

**Recommendation: C.** Rotation, scale, picking and size must be rewritten in all three options. A and B then keep a class built around the parts that were replaced. The risk of C is contained because move, gestures and history are kept, with their tests.

### Design

Three parts in `CasaEngine.Editor`, nothing in the runtime:

1. **Maths, pure.** Input: state at the press, handle, ray at the press, current ray, snap. Output: the new pose of each object. No accumulation, no time, no graphics.
2. **Handles, pure.** Place and size in pixels for a given camera; which handle is under the pointer, by distance in pixels. Drawing and picking read the same description, which prevents G3 and G6 from coming back.
3. **Drawing.** Lines with thickness, full rings, cones, cubes; states restored; no allocation.

The controller keeps the gesture and the history, and applies the poses. The mode, space, pivot and snap live in one place. No interface or service is needed.

### Order of the switch

The current gizmo works until step 4, so the editor is never without one.

| Step | Content |
|---|---|
| 1 | Maths and tests, beside the old code: move, rotate, scale, snap, pivot, 2D. `GizmoDragPlane` is used from where it is. |
| 2 | Handles and picking, with the measures of this audit turned into tests |
| 3 | Drawing, with a graphics test |
| 4 | Switch the controller and the tests. The old project is still there, so one revert is enough. |
| 5 | Move `GizmoDragPlane`, delete `GizmoTool`, update the solution, rules and documents |
| 6 | Toolbar: snap and its steps, pivot; value shown during the gesture |
| 7 | Independent review, then trial by the author |

### What the deletion touches

- **Projects:** `CasaEngine.Editor.MonoGame.sln`, `CasaEngine.Editor.csproj`, and the list of source folders in `MonoGameBasicEffectUsageTests.cs`.
- **Rules:** `AGENTS.md` section 6; `.claude/rules/editor-mgui.md` and its twin `.github/instructions/editor-mgui.instructions.md`, whose path lists cite the folder.
- **Serena notes:** `core.md` and `suggested_commands.md`, only if the author agrees.
- **Documents:** `docs/architecture/` (`overview.md`, `world-editing.md`, `input.md`), `docs/editor/` (`world-editing.md`, `editor-2d-viewport.md`), `docs/engine/overview.md`, and row S29 of `docs/documentation-coverage.md`.
- **ADRs:** one new ADR for the deletion and the calculation from the start of the gesture. ADR-0121, 0178 and 0224 cite GizmoTool as history and are not rewritten. The new ADR says which class now carries ADR-0433.
- **Licence:** G24 disappears with the code, provided nothing of the original is copied.

### The two approved selection changes

Audit `56496a6e1`, plan `aaffe6d61`. **Keep both as they are, in their order, before step 4.**

- `remove-viewport-selection-pool` fixes G15 and removes the pool from the gizmo.
- `pick-viewport-entities-precisely` removes the selection by click from the gizmo.
- The new gizmo then receives the selected objects and knows nothing about selection.
- Lost work is small: the edits of these two changes inside `Gizmo.cs` and `TransformGizmoComponent.cs`, mostly deletions.
- Merging them into the recreation would put two author trials and two kinds of risk in one switch. Recreating first would mean writing the old selection again.
- Steps 1 to 3 touch none of their files and can run in parallel in another worktree.

### Questions for the author

| # | Question | Advice |
|---|---|---|
| Q1 | Delete GizmoTool and recreate it in the editor? | Yes |
| Q2 | Keep the two selection changes first? | Yes, with steps 1 to 3 in parallel if wanted |
| Q3 | Rotation: full rings around the object, the object following the pointer around the ring, and a single Z ring in 2D? | Yes |
| Q4 | Scale: a ratio of the starting size, always on the local axes, mirror kept, never through zero? | Yes |
| Q5 | Scaling several objects: move them away from the pivot too? | Yes, as rotation already does |
| Q6 | Snap: relative to the start as today, or on the world grid? | Relative by default, with a grid option for moves; steps in the toolbar |
| Q7 | Which additions in the first version? | Value shown, snap and pivot in the toolbar. Later: numeric input, duplicate while dragging, surface and vertex snap |

## 9. Method and limits

- **Programs:** `E:/temp-ai/CasaEngineMonogame/gizmo-audit-20261231/bench/`; results in `pure.txt` and `gpu.txt` beside it, screenshots in `shots/`. Debug build. The percentages of G6 use a 1920x1080 view.
- **Graphics tests not run:** the existing ones (`GizmoGestureCancelGpuTests`, `GizmoParentChildGpuTests`, `GizmoDrawStateGpuTests`, `GizmoMissedRayGpuTests`, `HandleDragGpuTests`) were left out because other test processes were running on the machine.
- **Overlap:** the graphics program ran for about 3 seconds while another test process had just started. Its counts and positions do not depend on load; it measured no time.
- **Not checked:** the editor on screen, display scaling (DPI), several views side by side, and the feel of the gizmo with a real mouse. By reading, the gizmo works in pixels of the view and has no scaling rule of its own.
- **Shared state between views [read]:** pivot and snap belong to each view, so two views can differ without showing it.
