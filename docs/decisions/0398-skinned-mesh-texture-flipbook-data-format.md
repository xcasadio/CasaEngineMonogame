# ADR-0398: Skinned mesh texture flipbook data format

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-mesh-texture-flipbook-and-bone-attachment/` (`design.md` decision 3, which leaves the final names to this record; Q3 answered (a) by the author on 2026-12-23), branch `chantier/mesh-flipbook-and-bone-attachment`.

## Context

- `SkinnedMeshComponent.Load(JObject)` reads `skinned_mesh_id` and `skinning_mode_selection`; the editor writes the component with `EditorEntityJsonSerializer.SaveSkinnedMeshComponent`.
- The serialization of the engine is additive: a new key has a default that keeps the existing files (`openspec/config.yaml`, `AGENTS.md` §9.7).
- A mesh of a skinned model has a `TextureName`: the glTF material name, or the mesh name when the material has none (`GltfRiggedModelReader.BuildMesh`).

## Decision

Two optional keys of a skinned mesh component:

```json
"texture_flipbooks": [
  {
    "texture": "Face",
    "source": [64, 32, 16, 8],
    "frames": [
      { "rect": [64, 32], "seconds": 2.0 },
      { "rect": [80, 32], "seconds": 0.08 },
      { "rect": [96, 32, 16, 8], "seconds": 0.08 }
    ],
    "mode": "Loop",
    "hold_min_seconds": 1.0,
    "hold_max_seconds": 3.0,
    "auto_start": true
  }
],
"texture_flipbook_seed": 1234
```

- `texture` (required): the `TextureName` of the meshes the flipbook applies to (ordinal comparison); every mesh with that name gets it.
- `source` (required): `[x, y, width, height]` in texels of the mesh texture, origin top left; `x`, `y` at least 0, `width`, `height` at least 1.
- `frames` (required, at least one): `rect` is `[x, y]`, or `[x, y, width, height]` whose size must be the size of `source`; `seconds` is finite and greater than 0.
- `mode`: `Loop` (default) or `Once`, case-insensitive.
- `hold_min_seconds`, `hold_max_seconds`: finite, 0 or more, minimum not above maximum; 0 and 0 by default; used in `Loop` only.
- `auto_start`: true by default.
- `texture_flipbook_seed`: optional integer seed of the random generator of the component (ADR-0416).
- Invalid data fails the load with an `InvalidDataException` that names the component, the texture and the faulty key. A `texture` that names no mesh of the model fails when the model is bound to the component (its initialization in a world, or the first update after the model is assigned by code), with an error that names the component and the texture.
- The editor writes `texture_flipbooks` only when the list is not empty, and `texture_flipbook_seed` only when a seed is set, so a file saved before this change is saved unchanged.

## Consequences

- Texel coordinates are exact and readable in an image editor; the conversion to texture coordinates happens at draw time, with the size of the bound texture.
- A frame rectangle outside the texture is not detected at load (the texture size is not known then); the clamp of ADR-0415 keeps the sample inside the texture.
- Runtime reading and editor writing share `SkinnedMeshTextureFlipbookJsonSerializer`, as `MaterialSlotOverrideJsonSerializer` does for the slot overrides.

See also: ADR-0415, ADR-0416.
