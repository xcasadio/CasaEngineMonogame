# Editor preferences

> **Status:** Implemented
> **Verified against:** `738f78376`; the safe writes and the copy of an unreadable file against the change that adds them; the gizmo block against `1d825f6a8` + this change (tests)
> **Verification:** code, tests, manual check missing
> **Summary:** The per-user mouse, camera and gizmo preferences of the editor viewports: the `Windows > Editor Preferences` panel and the `%APPDATA%/CasaEngine/editor.preferences.json` file with its keys, defaults and bounds.
> **Code:** `CasaEngine.Editor/Runtime/EditorPreferences.cs`, `EditorPreferencesSerializer`, `EditorPreferencesStore`, `CasaEngine.Editor/Controls/EditorPreferencesPanel.cs`

`Windows > Editor Preferences` edits the per-user mouse, camera and gizmo preferences of the editor's viewports. Decision: [ADR-0091](../decisions/0091-editor-user-preferences-file.md); the fly speed and grid keys: [ADR-0275](../decisions/0275-the-editor-viewport-scales-its-fly-speed-and-its-grid-with-the-camera-distance.md); the camera preview key: [ADR-0276](../decisions/0276-the-editor-viewport-shows-the-cameras-of-the-world-previews-and-pilots-the-selected-one.md). The controls themselves are described in [viewport-camera-controls.md](viewport-camera-controls.md).

## Panel

Windows > Editor Preferences docks the panel, or brings it to the front (see [editor-shell.md](editor-shell.md)). Each number field has a "−" button, a text box and a "+" button; a value typed or stepped is clamped to the bounds of the table below.

| Section | Label on screen | Key |
| --- | --- | --- |
| 3D viewport | "Rotation (rad/px)" | `camera_3d.rotation_sensitivity` |
| 3D viewport | "Pan (x distance/px)" | `camera_3d.pan_sensitivity` |
| 3D viewport | "Wheel step (x distance)" | `camera_3d.wheel_step_ratio` |
| 3D viewport | "Fly speed (units/s)" | `camera_3d.fly_speed` |
| 3D viewport | "Fly speed wheel factor" | `camera_3d.fly_speed_wheel_factor` |
| 3D viewport | "Fly speed follows the pivot distance" (check box) | `camera_3d.fly_speed_follows_distance` |
| 3D viewport | "Field of view rate (deg/s)" | `camera_3d.field_of_view_rate_degrees` |
| 3D viewport | "Click / drag threshold (px)" | `camera_3d.drag_threshold_pixels` |
| 3D viewport | "Near plane (units)" | `camera_3d.near_plane` |
| 3D viewport | "Invert Y (look and orbit)" (check box) | `camera_3d.invert_y` |
| 2D viewport | "Pan speed" | `camera_2d.pan_speed` |
| 2D viewport | "Zoom steps per notch" | `camera_2d.zoom_steps_per_notch` |
| 2D viewport | "Invert Y (pan)" (check box) | `camera_2d.invert_y` |
| Gizmo | "Size (px)" | `gizmo.size` |
| Gizmo | "Move step (units)" | `gizmo.translation_step` |
| Gizmo | "Rotate step (deg)" | `gizmo.rotation_step` |
| Gizmo | "Scale step (factor)" | `gizmo.scale_step` |

- Every change applies at once to every viewport: the world viewport, material viewports and asset previews.
- `Reset to defaults` restores every preference of the file, the five `viewport.*` toggles of the toolbar included (the panel itself has no row for them).
- The panel follows the fly speed changed with right button + wheel in any viewport.
- Over a numeric field, the mouse wheel scrolls the panel instead of changing the preference. Type the value or use the field buttons to edit it.
- The bottom line shows the path of the file in use.

## File

`%APPDATA%/CasaEngine/editor.preferences.json`, shared by all projects. Only the editor reads it; the demos and the runtime keep their own defaults.

```json
{
  "version": 1,
  "camera_3d": {
    "rotation_sensitivity": 0.005,
    "pan_sensitivity": 0.01,
    "wheel_step_ratio": 0.1,
    "fly_speed": 10.0,
    "fly_speed_wheel_factor": 1.25,
    "field_of_view_rate_degrees": 45.0,
    "drag_threshold_pixels": 4.0,
    "near_plane": 0.1,
    "invert_y": false,
    "fly_speed_follows_distance": true
  },
  "camera_2d": {
    "pan_speed": 1.0,
    "zoom_steps_per_notch": 1,
    "invert_y": false
  },
  "viewport": {
    "show_hidden_entities": true,
    "show_grid": true,
    "show_camera_preview": true,
    "show_joints": false,
    "show_parallax": false
  },
  "gizmo": {
    "size": 100.0,
    "translation_step": 5.0,
    "rotation_step": 30.0,
    "scale_step": 0.5
  }
}
```

| Key | Meaning | Default | Bounds |
| --- | --- | --- | --- |
| `camera_3d.rotation_sensitivity` | Look, turn and orbit, radians per pixel. | 0.005 | 0.0005 – 0.05 |
| `camera_3d.pan_sensitivity` | Pan, track and left-drag move, fraction of the pivot distance per pixel. | 0.01 | 0.001 – 0.1 |
| `camera_3d.wheel_step_ratio` | Wheel step, fraction of the pivot distance. | 0.1 | 0.01 – 0.5 |
| `camera_3d.fly_speed` | Fly speed (right button + keys), units per second. Saved when right button + wheel changes it. | 10 | 0.1 – 1000 |
| `camera_3d.fly_speed_wheel_factor` | Fly speed factor per wheel notch with the right button held. | 1.25 | 1.05 – 3 |
| `camera_3d.fly_speed_follows_distance` | The fly speed is multiplied by the pivot distance divided by 10, so the fly keeps its scale in a world with large units (ADR-0275). False: a fixed speed in units per second. A check box of the panel. | true | — |
| `camera_3d.field_of_view_rate_degrees` | Z / C field-of-view change, degrees per second. | 45 | 5 – 180 |
| `camera_3d.drag_threshold_pixels` | Pointer travel that turns a left press into a camera drag. | 4 | 1 – 20 |
| `camera_3d.near_plane` | Distance under which the 3D views cut what they draw, in units. A smaller value lets the camera come closer to an object, but two almost coplanar surfaces far away can flicker. The camera of the game keeps its own near plane. | 0.1 | 0.01 – 10 |
| `camera_3d.invert_y` | Inverts look and Alt orbit. | false | — |
| `camera_2d.pan_speed` | 2D pan multiplier (1 = the world follows the cursor). | 1 | 0.1 – 10 |
| `camera_2d.zoom_steps_per_notch` | 2D zoom steps per wheel notch. A whole number, taken when Enter is pressed or the field is left (also by leaving the tab, closing the panel or closing the editor); any other text puts the value back. Escape while typing puts the value of before back. | 1 | 1 – 5 |
| `camera_2d.invert_y` | Inverts the vertical 2D pan. | false | — |
| `viewport.show_hidden_entities` | The "Hidden entities" toolbar button of the world viewport: draws, marks and picks the entities whose `is_visible` is false (ADR-0272). Set by the button, not by the panel. | true | — |
| `viewport.show_grid` | The "Grid" toolbar button of the main view: shows or hides the grid (3D and 2D) (ADR-0275). The asset previews always draw their grid. Set by the button, not by the panel. | true | — |
| `viewport.show_joints` | The "Joints" toolbar button of the world viewport: draws the bones and attach points of the skinned models (ADR-0381, see [world-viewport-joints-and-attach-points.md](world-viewport-joints-and-attach-points.md)). The cutscene and visual effect previews follow it. Set by the button, not by the panel. | false | — |
| `viewport.show_camera_preview` | The "Camera preview" toolbar button of the main view: shows in a corner what the selected perspective camera sees (ADR-0276, see [world-viewport-cameras.md](world-viewport-cameras.md)). Set by the button, not by the panel. | true | — |
| `viewport.show_parallax` | The "Parallax" toolbar button of the main view: the parallax layers move with the camera of the view, as in the game; off, each one is shown at the place of its sprite (ADR-0612, see [parallax-layers.md](../engine/parallax-layers.md#in-the-editor)). Set by the button, not by the panel. | false | — |
| `gizmo.size` | Length of a gizmo axis on the screen, in pixels (ADR-0599). | 100 | 50 – 200 |
| `gizmo.translation_step` | Snap step of a move, in units. Also chosen in the toolbar. | 5 | 0.1 – 50 |
| `gizmo.rotation_step` | Snap step of a rotation, in degrees. Also chosen in the toolbar. | 30 | 1 – 90 |
| `gizmo.scale_step` | Snap step of the scale factor. Also chosen in the toolbar. | 0.5 | 0.1 – 0.5 |

- A missing key takes its default.
- A value out of its bounds is clamped; a value of the wrong type takes its default. Both are reported once as a warning naming the key.
- A `version` other than 1 is reported as a warning: the known keys are read, the others are ignored.
- A file that cannot be read loads the defaults with a warning, is copied to `editor.preferences.json.invalid` (replacing an older copy) and is left as it is until a preference changes. The warning names both files. The next change rewrites the file in version 1 with the known keys only. A file of a newer version is therefore copied to the same `.invalid` file when it is read, with a warning that names both files: its keys stay there.
- The file is written beside the old one and then exchanged, so a write that fails leaves the old content whole. The layout (`.casaeditor/layout.editor.json`) and the viewport state (`.casaeditor/viewport.editor.json`) are written the same way, and a copy `<name>.invalid` is kept when one of them cannot be read. A file that reads but cannot be applied is reported and not copied, so it does not replace an older copy.
- The file is written once, a second after the last change (checked once per editor frame), and when the editor closes (only if the exit is not cancelled by a question). Typing a value does not write the file at each keystroke. A write error is logged as a warning with the path and does not stop the editor.

## Limits

- An editor started from inside the Claude desktop app writes `%APPDATA%` in a virtualised location, invisible elsewhere. Start the editor outside the app to edit the real file.
- Editor automation runs use a temporary file (`%TEMP%/CasaEngine/editor.preferences.automation.json`) and leave the user's file untouched. An editor started only with `--project`, `--open-asset` or `--remote` is not an automation run and uses the user's file.
- A value is applied while it is typed: "0.005" goes through "0", clamped to the minimum, before the last digit. Only the final value is saved.
- A Z / C field-of-view change is not a preference: it is lost when the viewport is resized. This sentence and the one about the Claude desktop app above were kept from the earlier version of the document and were not re-traced in this pass.
