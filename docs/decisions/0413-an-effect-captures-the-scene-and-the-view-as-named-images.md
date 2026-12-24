# ADR-0413: An effect captures the scene and the view as named images

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: the OpenSpec changes [add-visual-effect-scene-captures](../../openspec/changes/add-visual-effect-scene-captures/design.md) and [add-view-captures-and-post-process](../../openspec/changes/add-view-captures-and-post-process/design.md), branch `chantier/effect-captures`
- **See also**: ADR-0086, ADR-0288, ADR-0289, ADR-0294, ADR-0322, ADR-0351, ADR-0378, ADR-0391, and ADR-0414 (amended for the colours of the run-time texture)

## Context

Two needs of a visual effect (`.vfx`) have no answer in the engine:

- An effect raises, digs or ripples the ground it is played on, whatever that ground is. A `mesh` element needs the picture of that ground, seen from above, instead of the texture of its model.
- An effect reuses the picture the player sees, under the interface: a project shader distorts it, or a frozen copy is laid on meshes.

Facts of the code at `b59012862`:

- No scene capture exists. `StaticModelEffectDraw` always takes the texture of the model material, and `StaticEffectMaterial` always draws in the transparent queue, without writing depth.
- The full-screen pass of ADR-0288 reads the final image, interface included. It is a single pass with a history, advanced by calls of the game, so a cutscene cannot start it nor replay it.
- ADR-0391 gives a view ordered screen-space layers, the interface among them.

Modern engines answer the first need with a camera that renders a chosen set of objects into a texture (Unreal `SceneCaptureComponent2D` and its `show_only_actors` list), and the second with a full-screen pass at an injection point (Unity Full Screen Pass Renderer Feature) or a shader that reads the screen from a canvas layer (Godot).

## Decision

- **One notion.** A `.vfx` declares named images in `captures`. An image is taken once, at `start_seconds`, and kept until the effect was drawn for the last time. A `mesh` shows one with `texture_capture`.
- **Two sources.**
  - `entities`: the entities of `targets` (names or roles), descendants included, drawn by a declared orthographic camera. A named entity is drawn even when it is hidden; a descendant follows its own visibility. The request is served before any view of the next drawn frame, so the meshes that use it never wait.
  - `view`: the scene of the view, without the interface nor any screen-space layer. It exists at the end of that view, so its meshes appear on the next displayed frame.
- **What a capture of entities holds.** Materials and world lights. No dynamic shadow, fog, depth warp, sky, ambient occlusion, bloom, camera occlusion or group tint: they depend on the player's view or on the moment.
- **A captured image is opaque.** Its alpha is written to 1 at the end of the pass: the lit shaders write the alpha of the texture even for an opaque material, so it is not a coverage.
- **Colours make the round trip.** Display colours in 8 bits when the view that decides (the active view of the world, else its first drawn view) uses the legacy pipeline; linear light in floating point, before the tone curve, when it uses the linear HDR one. An internal flag, set with the `TextureOverride` of ADR-0414, says that the image is linear: the effect shader then encodes the texel before its usual law, so any view, legacy or linear, reads it right and the tone curve applies once. This amends ADR-0414, which reads the run-time texture in display colours.
- **Life of the targets.** Pooled, and freed by the rule of the HDR targets once unused. When the device loses the content, an image of entities is taken again once; an image of the view is not shown any more.
- **Opaque effect meshes.** `surface: opaque` on a `mesh` puts it in the opaque queue with depth writes, an alpha cut at 0.5 and the depth warp of ADR-0322, so that its depth is the same in every pass. A stand-in for the ground sorted by its centre among the transparent draws would cover effects that stand on it.
- **A `post_process` element.** A project effect redraws the image of the view as a screen-space layer at `ScreenLayerOrder.PostProcess` = 50: after the scene, before the veil, the 2D layer and the interface. One layer per view draws every active element. Its shader parameters follow tracks in seconds. It has no history: the result depends on the time of the effect alone.
- **No new cutscene action.** `PlayEffect` starts both, on the clock of the world or of the game.
- **ADR-0288 is unchanged.** It stays the pass for an effect that reads its own output, interface included, at the pace of the game.
- **Format.** Additive, version 14 of `.vfx`. A file that uses none of these keys keeps its version and its bytes.

Set aside: a catalogued render texture asset (shared between plays, one more asset to manage); a capture key on each `mesh` (the same picture taken several times); rendering during the update (the middle of a step, outside the render scope); one more scope on `ScreenFeedbackService` (single, stepped by the game, with a history); a render group as the source and a perspective camera (no need asks for them); a named image as an input of a `post_process` shader (linear light mixed with display colours).

## Consequences

- One effect works on any ground, and a game writes no rendering code for it.
- The stand-in ground receives no shadow of the actors, and does not follow a tint of its group: it carries its own tint tracks.
- The author of the model writes the UV that match the capture camera.
- A view drawn straight into the back buffer goes through the scene target while a `post_process` runs or a view capture waits. A view that keeps its colour from frame to frame cannot be read: one warning, no effect.
- Under a 2D camera, a layer below order 100 makes the `BelowUI` veil a screen-space layer (ADR-0391) for as long as a `post_process` runs.
- The editor composes inside the HDR target in the linear pipeline, so the preview of a `post_process` can differ there from the game.
- An image of the view shows the scene as drawn at the step of the capture: hide the scene one step later. It does not hold the distortion of a `post_process`.
- Deferred: captures refreshed at every frame, captures outside an effect, scene depth as an input of a `post_process`.
