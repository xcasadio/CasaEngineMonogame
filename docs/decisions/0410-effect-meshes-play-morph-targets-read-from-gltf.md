# ADR-0410: Effect meshes play morph targets read from glTF

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-effect-mesh-morph`](../../openspec/changes/archive/2026-12-31-add-effect-mesh-morph/design.md)

## Context

- The shape of a `mesh` element of a `.vfx` ([ADR-0351](0351-visual-effect-assets.md)) is fixed. Effects need a shape that turns into another and holds, a rippling grid, and bursts computed beforehand in the authoring tool: about a hundred shapes, one per key, two non-zero weights at a time, up to about 480 vertices, weights outside [0, 1], and animated vertex colours.
- A morph runtime exists for skinned models ([ADR-0026](0026-animation-deformer-support-policy-and-motion-matching-rd.md)), but the one glTF reader ([ADR-0298](0298-one-gltf-reader-for-the-game-and-the-editor.md)) reads no target and no weight channel, and a `.staticModel` has no place for them. A file whose only animation is a weight animation is imported as a rig.
- glTF 2.0 limits neither the number of targets nor the value of the weights, and asks for `COLOR_0` to be clamped after the blend ([specification](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/Specification.adoc), "Morph Targets").
- MonoGame DesktopGL 3.8.5.1, the version of the engine, sets `SupportsVertexTextures` to false ([`GraphicsCapabilities.OpenGL.cs`](https://github.com/MonoGame/MonoGame/blob/v3.8.5.1/MonoGame.Framework/Platform/Graphics/GraphicsCapabilities.OpenGL.cs), line 117).
- Measured with a prototype outside the repository, on one core of the development machine: blending positions and colours of 480 vertices with 100 targets takes 2.6 µs with 2 active targets and 43 µs with 100. The upload to the graphics card was not measured.

## Decision

- **Morph targets blended on the CPU**, not a vertex animation texture. A target whose weight is 0 costs memory only. A baked sequence is a clip where key `i` gives the weight 1 to target `i`; there is no special mode.
- **Import.** `POSITION` and `COLOR_0` deltas and weight animations (`LINEAR`, `STEP`) of a glTF without a skeleton go into the `.staticModel`. Normal and tangent deltas are ignored, since an effect is unlit; other attributes give one warning. A file whose only animations are weights is a static model.
- **`.staticModel`.** Optional `morph` per mesh (named targets, optional vertex indices, deltas) and `morph_clips` per model. A key stores its non-zero weights only. Deltas are written as text rows of numbers: 1.9 MiB and 22 ms to read for the reference case, against 5.1 MiB and 108 ms as indented JSON arrays.
- **`.vfx`.** A `mesh` takes `morph`: `clip`, `speed`, `loop`, `start_seconds`. Without a loop the last shape is held. Version 12, shared with ADR-0411, ADR-0412, ADR-0414 and ADR-0415.
- **Drawing.** Each element has its own dynamic vertex buffer and shares the rest of the model; the renderer and the shaders do not change. The deformed shape is in the vertex buffer, so the depth and shadow passes, which read the same buffer, draw it as the colour pass does. The blend runs at most once per frame, whatever the number of views, and allocates nothing.
- **Clock.** On a render clock the clip time is interpolated between the two last steps, unfolded, and the clip is evaluated at that time: a loop plays its end then its start, and a `STEP` key placed on a step shows as it does by step. The state of a step is one number.
- **Amends.** [ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md), where the values of an effect are drawn by step and morph weights keep the logic rate: for the morph of an effect mesh only. [ADR-0026](0026-animation-deformer-support-policy-and-motion-matching-rd.md), which kept morph targets for skinned models and lists cache-driven deformation as unsupported: a sequence of shapes baked as glTF morph targets is now played by an effect mesh. Other caches stay unsupported.
- **A blender of its own.** `MorphChannelSampler` allocates when it loops and knows no `STEP`, and `MorphVertexApplicator` takes absolute targets on another vertex format. They stay as they are for skinned models; the clip data here are separate.
- **Bounds.** The union of the shapes at every key of the clip, computed at load; it contains every shape in between.

## Consequences

- A burst is an ordinary glTF that any 3D tool opens and edits. It is the same at every play.
- Heavy assets are heavy text files: about 2 MiB for a hundred shapes of 480 vertices with colours.
- Colours blend as 8-bit display colours, as elsewhere in the engine ([ADR-0299](0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md)), not in linear light.
- The model is loaded when the effect starts, on the calling thread: a game that plays a heavy one in the middle of the action acquires it beforehand.
- The supported source is glTF. An FBX goes through a conversion that does not guarantee its shapes.
- Not covered: targets of skinned models read from glTF, a model that animates both its nodes and its weights, morphing outside an effect, bursts computed during the game.
- To reopen if a real scene spends more than 0.5 ms per frame on blending and uploading.
