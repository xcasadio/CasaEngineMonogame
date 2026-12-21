# ADR-0290: The glTF preview draws the model the runtime loads

- **Status**: Accepted
- **Date**: 2026-12-05
- **Source**: this chantier: `docs/tasks/gltf-preview-runtime-path-tasks.md` (decisions D1 to D4; the author took the recommended answers to questions Q1 to Q5 on 2026-12-05)

## Context

Verified on `main` at `bc32e684`:

- The runtime loads every `.gltf` and `.glb` asset through `ModelLoader`, which always calls `GltfRiggedModelReader` (`CasaEngine/Framework/Assets/Loaders/ModelLoader.cs:9-22`). A game uses such a file through a `.model` (`SkinnedMesh`) drawn by `SkinnedMeshComponent`, with or without a skeleton.
- `GltfRiggedModelReader` reads `COLOR_0` (encoded as a display colour, ADR-0157), the embedded and external images of the materials, the skeleton and the animations.
- The read-only preview of a glTF file (ADR-0120) reads it with `GltfStaticModelReader` (`CasaEngine.Editor/Controls/AssetPreviewPanel.cs:612`), which ignores `COLOR_0`, skips embedded images and reads no skeleton, and `ModelPreviewViewport` gives every mesh a neutral gray `LitDiffuseMaterial` (`ModelPreviewViewport.cs:261-286`). ADR-0120 records this as a consequence: "A raw glTF shows in neutral gray".
- A model without a texture whose colour comes from its vertices is therefore gray in the preview and coloured in the game.
- The editor already draws a `SkinnedMesh` with a `SkinnedMeshComponent` in a preview world (`AnimationClipPreviewPanel`).
- `GltfStaticModelReader` stays the reader of the editor import into a `.staticModel` (`EditorAssetImportService.cs:59`, `:437`).

Unity, Unreal and Godot each import a source file once into an engine asset (one default importer per extension in Unity, translator, pipelines and factories in Unreal's Interchange, an imported scene in Godot); the documentation pages are cited in the plan.

## Decision

Taken by the author on 2026-12-05 and accepted on the same day after the author's acceptance of the preview in the editor (task T2.1):

- **The read-only preview of a `.gltf` or `.glb` loads the model with the runtime loader** (`ModelLoader`, with the editor's asset content manager) and draws it with a `SkinnedMeshComponent`, with no material set by the preview: the default rendering of the runtime applies.
- **The model is shown in its bind pose**; the preview plays no animation.
- **The preview keeps its neutral lighting.** "The same colours as the runtime" means the same render under the same environment.
- **A file the runtime loader refuses shows the error and draws nothing**, as the runtime would; there is no fallback to the gray static view.
- This replaces the consequence "A raw glTF shows in neutral gray" of ADR-0120. The rest of ADR-0120 stands, the `.staticModel` document included.

## Consequences

- The preview shows the vertex colours, the embedded and external images and the skeleton of a glTF file, as the game does. A glTF file whose images the runtime refuses (neither PNG nor JPEG) or whose required extension it does not support no longer shows in the preview.
- The preview owns the loaded `RiggedModel` and disposes it when its tab closes: `SkinnedMesh.SetRiggedModel` takes no handle (`SkinnedMesh.cs:84-87`). The preview still holds no asset handle (ADR-0120).
- No asset format, no runtime file and no public API change. `GltfStaticModelReader`, the `.staticModel` import and the `.staticModel` document are unchanged: a `.staticModel` imported from a glTF file still loses its vertex colours and embedded images (a separate decision if one reader is wanted).
- Missing tangents are not generated in the preview, as in the runtime.
- Code: `CasaEngine.Editor/Controls/GltfModelPreview.cs`, `ModelPreviewViewport.ShowSkinnedModel`, `AssetPreviewPanel.BuildModelPreview`.
- Tests: `CasaEngine.Tests/Editor/GltfModelPreviewTests.cs` (the model read equals the one a game reads through a `.model`, the component has no material of the preview and plays nothing, a refused file gives no model) and `GltfModelPreviewRuntimeParityGpuTests.cs` (the preview and a game entity on a `.model` of the same file draw the same pixels through the real flush of the skinned renderer; with a gray material set on the preview the test fails).
