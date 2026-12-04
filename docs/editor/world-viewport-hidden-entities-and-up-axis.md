# World viewport: hidden entities and the up axis

> **Status:** Implemented
> **Verified against:** `15af0c4e`
> **Summary:** How the editor World Viewport draws hidden entities without changing them and follows the up axis of the world's space policy.
> **Code:** see the decisions cited below

Two behaviours of the "World Viewport" of the editor when it edits a world. Decisions: [ADR-0272](../decisions/0272-the-editor-viewport-draws-hidden-entities-without-changing-them.md) (hidden entities) and [ADR-0273](../decisions/0273-the-editor-viewport-follows-the-up-axis-of-the-worlds-space-policy.md) (up axis).

## Hidden entities

An entity whose `is_visible` is `false` (the start state of the game, ADR-0129) is drawn and selectable in the view while the world is edited.

| What | Behaviour |
| --- | --- |
| Drawing | The view asks the world to draw its hidden entities (`World.Draw(in frame, true)`). Nothing is changed: `is_visible` is read, never written. An entity is drawn when it is active in the world and either visible in the hierarchy (`IsVisibleInHierarchy`) or the view asks for the hidden ones; a disabled entity is never drawn, even on request. |
| Mark | An orange wireframe box around the bounds of every hidden entity drawn, including an entity under a hidden parent (a hidden entity hides its subtree). In the hierarchy the name is dimmed. |
| Button | "Hidden entities" in the toolbar of the view (eye icon), on by default. Off: hidden entities are neither drawn nor picked by a click in the view; the hierarchy still selects them. |
| Preference | The button is kept in `editor.preferences.json` as `viewport.show_hidden_entities` (default `true`), see [editor-preferences.md](editor-preferences.md). |
| Inspector | The "Visible in game" check box, first row of the entity section, writes `is_visible`. One history entry "Change Entity Visibility", with undo and redo; the hierarchy name follows. |
| Editing | Adding, duplicating, deleting (and undoing a deletion) and reparenting an entity keep its `is_visible`. |

### What the view still shows as the game does

- Hidden lights do not light, the background video of a hidden entity is not drawn, and the light and particle overlays of a hidden entity are absent.
- The Play, the Launcher and the runtime draw `is_visible` as before: the Play works on a copy of the world (ADR-0018) and the view draws hidden entities only outside the Play.
- The previews (material, 2D animation, cutscene, entity asset) never draw hidden entities, and neither does a view that shows a substituted world.

### Limits

- The mark is a box on the bounds of the entity, not a tint of its renderers.
- The editor reads the inherited flags of the entity (`IsEnabledInHierarchy`, `IsVisibleInHierarchy`), as the game does: the camera overlays and the camera pilot ignore a camera under a hidden or disabled parent, and the hierarchy greys a name by `IsVisibleInHierarchy`. The undo of a deletion puts an entity back with its `IsEnabled` and `IsVisible` (the own flags of the entity, kept through `LeaveWorld` and `EnterWorld`).
- The "Visible in game" row also appears in the inspector of the entity asset editor.

## Up axis

The perspective camera of the view (orbit, fly, pan, look) and the 3D grid follow the up axis of the render space of the space policy (`space_policy`) of the opened world.

| `space_policy` | Up axis of the view |
| --- | --- |
| `identity_3d_z_up` | Z |
| `Identity3d`, `Planar2d`, `TopDownElevation`, empty (under an `Identity3d` project) | Y (unchanged behaviour) |

- An empty name takes the policy of the project, as the physics world does. An unknown name, or a render space whose up is neither +Y nor +Z, gives Y and one warning in the Logs.
- The axis is resolved when the world or the name of its policy changes; a `space_policy` edited in the open world is taken at the next image.
- Z up: at yaw 0 and pitch 0 the camera looks along +Y, the right vector is +X, and a rightward drag turns the view to the right, as in Y up. The "up in the world" fly keys (E / Q) move along Z. The 3D grid lies in the XY plane, at Z = 0 (ADR-0275: it follows the pivot and scales with the distance, see [viewport-camera-controls.md](viewport-camera-controls.md)).
- The gizmo and the 2D view do not change: the gizmo handles work on the world axes, and the XY handle is the ground handle of a Z-up world.
- The axis is deduced from the world: it is not saved in the camera state, and `OrbitCameraComponent.UpAxis` is not serialized.
- Not covered (effect not measured): the shadow, the procedural sky, the image-based lighting, the atmosphere and the light and particle overlays in a Z-up world. The asset previews keep Y up.
- The sample `Projects/WalkMeshSample` is a Z-up world; `Projects/RPGDemo` is Y up.
