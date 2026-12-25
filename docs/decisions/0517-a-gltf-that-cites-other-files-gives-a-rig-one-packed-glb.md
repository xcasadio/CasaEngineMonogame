# ADR-0517: A glTF that cites other files gives a rigged model one packed .glb

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: the author's choice after the check of animated `.gltf` imports (branch `fix/gltf-missing-buffer`)

## Context

The Content Browser copies only the chosen file into the project (`FileOperationService.Import`), while the import reads the source next to its buffers and images. A rigged model keeps its geometry as a glTF file that the game reads again (`geometry_asset_id`), so a `.gltf` with a `.bin` or external images imported without an error and its `.model` did not load. A static model holds its geometry in the `.staticModel` and copies its images, so it is not affected.

## Decision

- When a rigged model is imported from a `.gltf` that cites at least one buffer or image in another file, the import writes one self-contained `.glb` next to the copied `.gltf` and makes it the geometry, as for a source converted by Assimp. A `.gltf` whose data is all in data URIs, and a `.glb`, are used as they are.
- The `.glb` is a repacking, not a conversion (`GltfExternalFiles.PackIntoGlb`): the JSON is written as it was, extensions and extras included, with the buffers and external images moved into the binary chunk. Assimp is not used: it would not keep the extras the engine reads (`duration_seconds`, `attach_point`, `blend_mode`).
- The naming rule is the one of converted geometry: a `.glb` of the same name with other bytes is never written over, the new one takes the next free name.
- The source files are only read. The copied `.gltf` stays in the project, as the source copy of an `.fbx` does.

## Consequences

- The project copy of the `.gltf` still cites files that are not there: it cannot be opened by itself (content browser preview). The `.glb` is the file to open.
- A `.gltf` imported before this change keeps its broken `geometry_asset_id` until it is imported again.
- An extension that stores buffer positions of its own is not rewritten. With `EXT_meshopt_compression` used but not required, the packed `.glb` keeps the extension pointing at buffers that no longer exist: the engine reader ignores it and reads the fallback data, another tool may not.
- A `.glb` that cites external files is not packed.
