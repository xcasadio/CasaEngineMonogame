# ADR-0298: One glTF reader for the game and the editor

- **Status**: Proposed
- **Date**: 2026-12-09
- **Source**: this chantier: [gltf-single-reader-tasks.md](../tasks/gltf-single-reader-tasks.md) (decisions D1 to D10 of the author, 2026-12-09)

## Context

Verified on `main` at `80f5b44c`:

- The runtime reads every `.gltf` and `.glb` asset through `ModelLoader`, which calls `GltfRiggedModelReader` (`CasaEngine/Framework/Assets/Loaders/ModelLoader.cs:16-29`). A world uses such a file through a `.model` (`SkinnedMesh`) drawn by `SkinnedMeshComponent`. The editor's world view, the editor's play mode, the read-only glTF preview (ADR-0290), the editor import of skeletons and animations (`EditorAssetImportService.cs:376-432`) and the demos all read glTF files with the same reader.
- One path still reads glTF files with a second reader: the editor import of a `.gltf` or `.glb` into a `.staticModel` (`EditorAssetImportService.cs:59-65`, `:437-456`) uses `GltfStaticModelReader`, which ignores `COLOR_0`, skips embedded images and reads no skeleton. Files in other formats are first converted to a temporary `.glb` (`AssimpToGltfConverter`) and then read by one of the two readers. When the rigged reader refuses a file, the import reads it again with the static reader (`EditorAssetImportService.cs:402-412`); the rigged reader refuses a file that requires an extension other than `KHR_materials_specular`, `KHR_materials_clearcoat` or `KHR_mesh_quantization` (`GltfRiggedMaterialReader.cs:32-41`, `:231-233`) and a file with a material it rejects: an image that is neither PNG nor JPEG (such as a DDS or TGA texture that `AssimpToGltfConverter` embeds from an FBX source), an invalid image, sampler or texture coordinate reference, an unreadable image, invalid blend `extras`, a non-finite factor (`GltfRiggedMaterialReader.cs:85-91`, `:170-183`, `:218-225`, `:238-240`, `:269-273`, `:306-321`, `:325-328`, `:340-343`, `:365-368`). The static reader accepts all of these (`GltfStaticModelReader.cs:42-95`, `:174-219`, `:269-294`).
- Two other pieces of code open glTF files without building a model: `AssetPreviewReader` reads the GLB header and the glTF JSON to show counts in the asset information sheet, and `AssimpToGltfConverter` reads Assimp's intermediate GLB with SharpGLTF (`AssimpToGltfConverter.cs:112-115`), restores material properties and writes it again.
- Two editor defects observed on a game project with skinned meshes were studied with this question and come from elsewhere: the editor serializer writes the rigged model id where the runtime reads the skinned mesh id (`EditorEntityJsonSerializer.cs:844`), and the resolved environment cache of a view survives a change of world (`ResolvedEnvironmentCache.cs:13-34`). They are fixed by the same chantier without a format or architecture change.

## Decision

Taken by the author on 2026-12-09 (D1 to D7 of the plan):

- **`GltfRiggedModelReader` is the only code that builds a model from a glTF file** in the engine, the editor and the tools. `AssetPreviewReader` (counts) and `AssimpToGltfConverter` (glTF to glTF) stay as they are: they build no model. The editor import into a `.staticModel` reads the file once with it and builds the static model from the `RiggedModel` with a converter in `CasaEngine.EditorServices`.
- **`GltfStaticModelReader` is removed** (D3).
- **The `.staticModel` produced by the import does not change**: same geometry, nodes, names and material metadata as before, pinned by reference outputs, except for the files below. Vertex colours and embedded images are then added to the `.staticModel` (D4), a format change recorded in its own decision (ADR-0299).
- **A file the runtime reader refuses is no longer imported as a static model**: the import shows the reader's error (D6).
- Fields the static import needs and that the `RiggedModel` does not carry yet are added to the reader or the model additively; no asset format changes.

## Consequences

- One place to support a glTF feature (an extension, an attribute, a naming rule such as ADR-0291): the game, the editor preview and every import see it.
- An import reads each glTF file once instead of up to twice (a rigged attempt, then a static read).
- Breaking change of a public runtime type (`GltfStaticModelReader`); no game code in the repository uses it outside the import.
- The import becomes dependent on the runtime reader's tolerance: a file that requires an extension the runtime reader does not read, or whose materials it rejects (for example an FBX source with DDS or TGA textures), was imported as a static model before and is refused after.
- Files the runtime reader refuses and the former static reader imported also include a file without a skin where two nodes share a name (the reader's duplicated joint name check). A node matrix without a TRS form (skewed, which glTF forbids) is still read by the runtime; the static import refuses it, since a static model node stores TRS (the former static reader threw).
- Support for `KHR_materials_unlit` is left to later work (D5).
- Code: `CasaEngine.EditorServices/EditorAssetImportService.cs` reads a model source once (`ReadModelForImport`) and builds the static model with `CasaEngine.EditorServices/Import/RiggedModelToStaticModelConverter.cs`.
- Additive fields of the reader and the model, used only by the import (the field-by-field mapping of the two former readers is in the plan, section "Table d'équivalence"):
  - `RiggedModelNode.SourceName`, `SourceTranslation`, `SourceRotation`, `SourceScale`: the node name and TRS of the file (the reader names an unnamed node `node-<index>`, ADR-0291, and keeps a matrix whose decomposition would not give back the same floats);
  - `RiggedModelMesh.SourceMeshIndex`, `SourcePrimitiveIndex`, `SourceTangents`: the static model has one mesh per glTF primitive, shared by the nodes that use it, and keeps the tangent handedness;
  - `RiggedModelMaterial.SourceIndex`, `HasMetallicRoughness`, `RiggedMaterialImage.SourcePath`: the material index, the specular power default, and the path of an external texture;
  - two reader options, false by default, set by the import only: `ReadUnplacedMeshes` (meshes no node uses, in `RiggedModel.UnplacedMeshes`, never drawn) and `ReadUnusedMaterials` (materials no primitive uses, in `RiggedModel.UnusedMaterials`). With them, a mesh or a material the reader refuses but the scene does not use is left out with a warning, so the import refuses exactly the files the runtime refuses.
- Remaining output differences, all on values or files outside what the runtime reads: a base colour, emissive factor or occlusion strength outside [0, 1] (glTF forbids them; the runtime reader bounds them, the former static reader kept them); a primary image in an extended format such as `EXT_texture_webp` (the texture path is the one of the fallback image the runtime reader uses); a glTF file without any scene (the static model gets an empty `Root` node instead of no root).
- Tests: `StaticModelImportOutputTests` pins the static import output of seventeen sources before the change; after it, the fourteen sources the runtime reader accepts give the same output and the three it refuses are refused. `StaticModelImportReadTests` (the former static reader tests) and `GltfRiggedModelReaderSourceTests` cover the converter and the new reader fields.
