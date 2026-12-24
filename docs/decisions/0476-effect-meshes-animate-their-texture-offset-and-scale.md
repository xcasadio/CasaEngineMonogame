# ADR-0476: Effect meshes animate their texture offset and scale

- **Status**: Proposed, amended when `main` was merged (2026-12-24)
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-effect-mesh-uv-tracks/design.md` (decisions 1 to 7); approved on 2026-12-23 by the coordinator under the mandate of the author

## Context

A `mesh` element of a `.vfx` effect ([ADR-0351](0351-visual-effect-assets.md)) only moved its texture through `flipbook` ([ADR-0384](0384-effect-mesh-rotation-flipbook-and-particle-rows.md)): the cells of one grid, at a constant number of images per second. A texture could not scroll, and an image could not stay longer than another. The draw already had the value to write: `StaticModelEffectDraw.UvTransform`, scale then offset, applied to every textured slot of the model.

Modern engines (official documentation, read for this chantier):

- Unity scrolls a texture with [`Material.mainTextureOffset`](https://docs.unity3d.com/ScriptReference/Material-mainTextureOffset.html); the [Tiling And Offset](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Tiling-And-Offset-Node.html) node is "commonly used for detail maps and scrolling textures over Time".
- The Unreal [Panner](https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinates-material-expressions-in-unreal-engine) expression "outputs UV texture coordinates that can be used to create panning, or moving, textures".
- Godot has [`BaseMaterial3D.uv1_scale` and `uv1_offset`](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html): the scale "is multiplied by UV in the vertex function", the offset "will be added to UV in the vertex function". Its standard shader applies them first, then divides the result by the number of particle frames and adds the frame ([`material.cpp`, 4.5](https://github.com/godotengine/godot/blob/4.5-stable/scene/resources/material.cpp)).
- A key without interpolation is the constant tangent of [Unity](https://docs.unity3d.com/Manual/EditingCurves.html) and [Unreal](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-curve-editor-in-unreal-engine), and [`INTERPOLATION_NEAREST`](https://docs.godotengine.org/en/stable/classes/class_animation.html) of a Godot track.

## Decision

- **Two tracks.** A `mesh` element takes `uv_offset` and `uv_scale` (`VisualEffectProperty.UvOffset` and `UvScale`, added last). A key holds two numbers, `{x, y}`: a new track kind, `EffectTrackKind.Vector2`. The drawn coordinates are `uv × uv_scale + uv_offset`, from the top left of the texture. A missing track is the identity, (0, 0) or (1, 1). Any finite value is allowed; a negative scale mirrors the image. `scale_by`, `min` and `max` apply to each axis. No other element type takes the tracks.
- **Jumps.** An image held for its own duration is a track with the existing `step` interpolation: one key per change, at free times. The interpolation stays that of the whole track. A `linear` track that must also jump has two close keys, the value before and the value after.
- **With a flipbook.** The tracks act inside the cell, then the flipbook picks the cell: scale `cell × uv_scale`, offset `cell offset + cell × uv_offset`. An offset of 1 is the size of a cell. The flipbook keeps its clock, the age of the element; the tracks keep theirs, the time of the effect.
- **Render clock.** The value is drawn by step, as the opacity and the flipbook cell; it is not interpolated between two steps, which would blend the jumps.
- **Format.** `.vfx` version 11 (`UvTrackVersion`), written only when one of the tracks exists. Other files keep their version and their bytes. Under an older version the tracks are refused with "requires visual effect version 11" and their path; a reader of version 10 refuses a version 11 file.
- **Editor.** Both tracks are offered on a `mesh`, on the timeline and in the inspector, with two fields per key rounded to six decimals.
- **No allocation** by step, and no shader change.

Amended on 2026-12-24, when this branch took `main`: [ADR-0414](0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md) had added the same `uv_offset` track in version 12, without a flipbook, and interpolates it on a render clock. There is one track, that of ADR-0414. This decision adds to it, in version 13 (`UvTrackVersion`): the `uv_scale` track, and `uv_offset` on an element that has a `flipbook`. An offset alone is written at version 12 and interpolated; with a scale or a flipbook the value is drawn by step. A slide that must also jump may use the `step` curve of a key ([ADR-0437](0437-cutscenes-animate-entity-transforms-from-keyed-tracks.md)) instead of two close keys.

## Consequences

- One mechanism covers the endless scroll, the slide over an atlas and the image list with a free rhythm. There is no track of cell numbers: a constant `uv_scale` and a `step` `uv_offset` do the same.
- **Known limits.** A model keeps the sampler of its material: a scroll beyond the texture needs `Wrap`. Inside a flipbook the coordinates that leave 0 to 1 show the neighbouring cell, whatever the sampler. A frame that falls between two close keys shows a blend of the two values.
- **Deliberate difference.** Unity and Unreal choose the interpolation per key; here, as in Godot, it is chosen per track. A key interpolation would concern every track and is left to its own decision.
- The colours and shapes per vertex are not part of this decision.
