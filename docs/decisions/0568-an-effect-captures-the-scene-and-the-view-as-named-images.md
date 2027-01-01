# ADR-0568: An effect captures the scene and the view as named images

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: the OpenSpec changes [add-visual-effect-scene-captures](../../openspec/changes/add-visual-effect-scene-captures/design.md) and [add-view-captures-and-post-process](../../openspec/changes/add-view-captures-and-post-process/design.md), branches `chantier/effect-captures` and `feat/effect-captures`; updated images, render groups and the provided distortion added at the request of the author of 2026-12-25
- **See also**: ADR-0086, ADR-0288, ADR-0289, ADR-0294, ADR-0322, ADR-0351, ADR-0378, ADR-0391, ADR-0412, and ADR-0414 (amended for the colours and the opacity of the run-time texture)

## Context

Four needs of a visual effect (`.vfx`) have no answer in the engine:

- An effect raises, digs or ripples the ground it is played on, whatever that ground is. A `mesh` element needs the picture of that ground, seen from above, instead of the texture of its model.
- An effect reuses the picture the player sees, under the interface: a project shader distorts it, or a frozen copy is laid on meshes.
- An effect cuts an entity in two: its picture, as the player sees it, is frozen on two panels that slide apart for about half a second. It needs the entity alone, without its scenery.
- An effect shows a group of characters, moving or still, on a surface that moves. How many members the group has changes from one play to the next.

Facts of the code at `b59012862`:

- No scene capture exists. `StaticModelEffectDraw` always takes the texture of the model material, and `StaticEffectMaterial` always draws in the transparent queue, without writing depth.
- The full-screen pass of ADR-0288 reads the final image, interface included. It is a single pass with a history, advanced by calls of the game, so a cutscene cannot start it nor replay it.
- ADR-0391 gives a view ordered screen-space layers, the interface among them.

Modern engines answer the first need with a camera that renders a chosen set of objects into a texture (Unreal `SceneCaptureComponent2D` and its `show_only_actors` list), and the second with a full-screen pass at an injection point (Unity Full Screen Pass Renderer Feature) or a shader that reads the screen from a canvas layer (Godot).

## Decision

- **One notion.** A `.vfx` declares named images in `captures`. An image is taken once, at `start_seconds`, and kept until the effect was drawn for the last time; or drawn again at every render from then on, on request. A `mesh` shows one with `texture_capture`.
- **Two sources.**
  - `entities`: the entities of `targets` (names or roles), descendants included, drawn by a declared orthographic camera, or by the camera of the view. The entity of an effect element is refused. A named entity is drawn even when it is hidden; a descendant follows its own visibility. The request is served before any view, in the first render that draws the step of `start_seconds`, so the image and the meshes that use it appear together.
  - `view`: the scene of the view, without the interface nor any screen-space layer. It exists at the end of that view, so its meshes appear on the next displayed frame.
- **Updated on request** (`update: every_frame`, `once` by default; `entities` only). The image is drawn again before the views, into the same target, in each render that redraws a view of its world. It stops once no living nor coming element shows the image. Its camera anchor may then follow, and a `mesh` on the frame of the capture follows the frame. The source `view` refuses it: the mesh that shows the image is in the view, so the next image would hold it.
- **A render group as the source** (`group` in place of `targets`): the members of a group of ADR-0436, read each time the image is taken, for a group whose size varies. The group gives no centre: the anchor of the camera does. The hide of a render group ([ADR-0463](0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md)) does not keep a named entity or a member out of the image; `SetVisible` hides the original, entity or group, on the very image where the meshes appear.
- **Declared camera.** Its anchor is that of an element, without `bone_walk`, `camera` nor `capture`. It turns with the rigid axes of the anchor when the anchor asks for them (ADR-0385, ADR-0396), after its own rotation: a group is filmed from the front whatever its heading.
- **Camera of the view** (`camera.type: view`, `declared` by default). The capture gives a frame: a rectangle in metres, centred on its anchor and parallel to the image plane. The eye and the orientation are those of the view that decides the colours (the active view of the world, else its first drawn view), redrawn in that very render, and are read in its render frame, so that a shaken view (ADR-0417), or one seen by the free camera of the debug tools (ADR-0490), is captured as drawn; the projection is off-centre, so that the frame fills the image exactly, whatever the field of view and the window.
- **A `mesh` sits on that frame** with `anchor: { "capture": "<name>" }`: origin at its centre, x to the right, y up, z towards the eye, in metres, frozen in the world when the image is taken. The image is the projection of the entities on that rectangle from that eye, so a still panel covers the very pixels of the entity. The `position` track slides in the plane of the frame. In another view the panels are the same flat objects.
- **What a capture of entities holds.** Materials and world lights. With a declared camera, no dynamic shadow, fog, depth warp, sky, ambient occlusion, bloom, camera occlusion or group tint: they depend on the player's view or on the moment. With the camera of the view the image stands for what that view shows, so fog, depth warp and group tint are kept; the rest stays out.
- **A captured image is opaque by default.** Its alpha is written to 1 at the end of the pass: the lit shaders write the alpha of the texture even for an opaque material, so it is not a coverage.
- **Transparent background on request** (`transparent: true`). The coverage is measured on the colours, never read from the shaders: the entities are drawn over black, then over white, and the coverage is one minus the difference. An opaque surface has the same colour on both, hence 1, whatever the alpha of its texture. The image is kept premultiplied, so that filtering does not darken its edges, and an internal flag tells it to the effect shader: in the colour mode of the image it multiplies the texel by the decoded modulation, without any division; across modes it divides the filtered texel by its coverage, converts it, then applies its usual law. An opaque image is never divided.
- **Colours make the round trip.** Display colours in 8 bits when the view that decides (the active view of the world, else its first drawn view) uses the legacy pipeline; linear light in floating point, before the tone curve, when it uses the linear HDR one. The effect draw reads the image in place of the `TextureOverride` of ADR-0414, and an internal flag says that it is linear: the effect shader then encodes the texel before its usual law, so any view, legacy or linear, reads it right and the tone curve applies once. This amends ADR-0414, which reads the run-time texture in display colours and says that a captured image is always opaque.
- **Mipmaps, always.** The device fills the whole chain of an image each time it is taken. Measured on a ground seen from afar while the camera moves, an image without them flickers up to four times more than the ground it replaces, and about as much with them. The sampler of the model says how the image is filtered.
- **Life of the targets.** Pooled, and freed by the rule of the HDR targets once unused. When the device loses the content, an image of entities is taken again once, by the same camera; an image of the view is not shown any more. An image whose drawing fails is given up with one error that names it, and never stops the render.
- **Opaque effect meshes.** `surface: opaque` on a `mesh` puts it in the opaque queue with depth writes, a cut at 0.5 on the alpha of its texture, the fog of the view and the depth warp of ADR-0322, so that its depth is the same in every pass. A stand-in for the ground sorted by its centre among the transparent draws would cover effects that stand on it. Refused with an image of the camera of the view, which already holds the warp, with an image of the view, and with a transparent image. It needs no capture: it also serves an unlit mesh with morph shapes that overlaps itself.
- **A `post_process` element.** A project effect redraws the image of the view as a screen-space layer at `ScreenLayerOrder.PostProcess` = 50: after the scene, before the veil, the 2D layer and the interface. One layer per view draws every active element. Its shader parameters follow tracks in seconds. It has no history: the result depends on the time of the effect alone. The engine provides one such effect, `preset: distortion`, with a strength, a scale and a scroll; anything else is a shader of the project.
- **No new cutscene action.** `PlayEffect` starts both, on the clock of the world or of the game.
- **A preview that jumps takes the images on its way.** An editor preview can make many steps between two drawings (a seek, several frame steps, the steps before the start of a companion). Before each of its steps, the images taken `once` that wait are drawn from the state of the step just made, without the rest of the view, so the preview shows what the game shows. A step with no image due draws nothing. Images updated at every render are left to the next drawing.
- **ADR-0288 is unchanged.** It stays the pass for an effect that reads its own output, interface included, at the pace of the game.
- **Format.** Additive, version 14 of `.vfx`. A file that uses none of these keys keeps its version and its bytes. A file that also has a `beam` or `random_seed` (ADR-0416) is written in version 15. Version 13 is kept for an element that is not in the engine, and is refused until it comes.

Set aside: a catalogued render texture asset (shared between plays, one more asset to manage); a capture key on each `mesh` (the same picture taken several times); rendering during the update of a game (the middle of a step, outside the render scope; an editor preview draws between two whole steps, and has no render clock); one more scope on `ScreenFeedbackService` (single, stepped by the game, with a history); a declared perspective camera (no need asks for it); a cutscene action that captures (it would name the image, its time and its meshes: a second `.vfx` format); the whole picture of the view on panels anchored to the camera (the cut would not follow the entity, and the depth of the panels would be a guess); `facing: camera_plane` for the panels (their `position` track would follow the axes of the world); an alpha forced to 1 in the opaque shaders (it changes every material and misses the blended parts); a coverage read from the depth (blended parts write none); a named image as an input of a `post_process` shader (linear light mixed with display colours).

## Consequences

- One effect works on any ground, and a game writes no rendering code for it.
- The stand-in ground receives no shadow of the actors, and does not follow a tint of its group: it carries its own tint tracks.
- The author of the model writes the UV that match the capture camera.
- A transparent capture draws its entities twice, once per play. An additive or subtractive glow outside the silhouette is exact when the image and the view are in linear light, shows as an ordinary blend when the image is in display colours, and is lost when a linear image is shown in a legacy view. A multiplicative blend loses its colour.
- The panels hold no dynamic shadow: an entity that stands in a shadow brightens when they take over. While the view that decides is not redrawn, another view can show neither the entity nor the panels. They lie at the depth of the frame, and what stands out of the frame is cut.
- A view drawn straight into the back buffer goes through the scene target while a `post_process` runs or a view capture waits. A view that keeps its colour from frame to frame cannot be read: one warning, no effect.
- Under a 2D camera, a layer below order 100 makes the `BelowUI` veil a screen-space layer (ADR-0391) for as long as a `post_process` runs.
- The editor composes inside the HDR target in the linear pipeline, so the preview of a `post_process` can differ there from the game.
- An image of the view shows the scene as drawn at the step of the capture: hide the scene one step later. It does not hold the distortion of a `post_process`.
- An updated image costs one more drawing of its entities per render, two with a transparent background.
- A member of a captured group is drawn even when it is hidden: a member that is absent has to be disabled, or out of the group.
- Deferred: captures outside an effect, a refresh rate for updated images, scene depth as an input of a `post_process`.

## Not built at acceptance

The author accepted this decision on 2027-01-01. The acceptance covers the decision, not its realisation. Checked on the code of `d7474c7ac`:

- The **`view` source** of a capture: `VisualEffectCaptureSource` only has `Entities`.
- The **`post_process` element** and its `distortion` preset.
- The captures of entities and of a render group, their camera modes and the opaque effect meshes are built.
- The rest is carried by the OpenSpec change [`add-view-captures-and-post-process`](../../openspec/changes/add-view-captures-and-post-process/tasks.md).
