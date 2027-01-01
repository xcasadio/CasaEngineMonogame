# Models architecture

> **Status:** Implemented
> **Verified against:** `e249e3dc2`; the off-screen shadow casters against `6f76fd28f`; the per-model skeleton and clips against `f66aefe72` and the mesh range check against `7b6521bca` with the changes that add them; the reuse of the static mesh queue entries against `882fea7c9` with the change that adds it; the reimport of a static model against `b92f7fb5e` and of a rigged one against `8f08858df` with the changes that add them; the reload in place against `7b79950c3` with the change that adds it and `88ab67e03` with the review fixes; the removal of instanced rendering against `f98e3e462` + this change; the release of the static model buffers (ADR-0637) against `2b755b412` + this change (tests)
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** How static and skinned 3D models work inside: the types that own the model data, the glTF reader and the import that feed them, the components that submit meshes, the two mesh renderers, the ownership of GPU and asset handles, the formats, and the places where the code duplicates itself or leaves state behind.
> **Code:** `CasaEngine/Framework/Rendering/Models/`, `CasaEngine/Framework/Assets/Animations/` (`GltfRiggedModelReader.cs`, `GltfRiggedMaterialReader.cs`, `SkinnedMeshAsset.cs`), `CasaEngine/Framework/Assets/Loaders/ModelLoader.cs`, `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs`, `CasaEngine/Framework/Scene/Entities/Components/` (`StaticModelComponent.cs`, `StaticModelSubMeshComponent.cs`, `SkinnedMeshComponent.cs`, `ArrowComponent.cs`, `PrimitiveComponent.cs`), `CasaEngine/Framework/Materials/Runtime/MaterialSlotOverride.cs`, `CasaEngine/Framework/Application/Components/` (`StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`), `CasaEngine/Framework/Rendering/` (`SkinningMode.cs`, `SkinningModeSelection.cs`, `SkinningModeSelectionResolver.cs`, `Shaders/SkinningModeShaderResolver.cs`), `CasaEngine/Content/Shaders/skinEffect.fx`, `CasaEngine.EditorServices/` (`EditorAssetImportService.cs`, `Import/AssimpToGltfConverter.cs`, `Import/RiggedModelToStaticModelConverter.cs`, `StaticModels/StaticModelAssetDocument.cs`), `CasaEngine.Editor/Controls/` (`StaticModelAssetDocumentPanel.cs`, `ModelPreviewViewport.cs`, `GltfModelPreview.cs`)

This page describes what the code contains. The usage is in [the engine guide](../engine/models.md) and the editor in [the editor guide](../editor/models-editor.md). The skeleton, the clips and the animation runtime are described by the skeletal animation system ([skinned-mesh-animation.md](../engine/skinned-mesh-animation.md)); the pass order and the render targets by [the render pipeline architecture](render-pipeline.md); the asset manager by [the assets architecture](assets.md); the material system by the materials pages ([materials-workflow.md](../engine/materials-workflow.md)). This page names those systems at the border and does not repeat them. There is no OpenSpec spec for this system.

## Solutions and projects

- `CasaEngine.MonoGame.sln` holds the runtime. All the model types are in the `CasaEngine` project (`CasaEngine/CasaEngine.csproj`): `CasaEngine.Framework.Rendering.Models` (`Rendering/Models/`), the readers in `CasaEngine.Framework.Assets.Animations`, the loader in `CasaEngine.Framework.Assets.Loaders`, the components in `CasaEngine.Framework.Scene.Entities.Components`, the renderers in `CasaEngine.Framework.Application.Components`. The shader is `CasaEngine/Content/Shaders/skinEffect.fx`.
- `CasaEngine.Editor.MonoGame.sln` holds the tooling: `CasaEngine.EditorServices` (import, writer, `StaticModelAssetDocument`) and `CasaEngine.Editor` (the document panel, the preview viewport, the component inspectors).
- Tests: `CasaEngine.Tests/Graphics/`, `CasaEngine.Tests/Animation/` (glTF reader and skinned component tests), `CasaEngine.Tests/Rendering/` (a part of the static model tests). Demos: `CasaEngine.Demos` (`StaticModelDemo`, `LoadingAModelDemo`, `SkinnedMeshDemo`). Real data: `Projects/WalkMeshSample/Models/box.staticModel`, `CasaEngine.Demos/Content/SkinnedMesh/kid_idle.model`.

## Runtime and editor boundary

- Runtime (`CasaEngine`): reading a `.staticModel` (`StaticModel.Load`) and a `.model` (`SkinnedMesh.Load`), reading a glTF file (`GltfRiggedModelReader` through `ModelLoader`), the components, the renderers and the shaders. The runtime reads a `.staticModel` and a `.model`, but never writes one: the saving of a model asset is in `CasaEngine.EditorServices` (`EditorAssetJsonSerializer.SaveStaticModel`, `SkinnedMeshAssetJsonWriter.Save` called from there). The world and entity serializers of the components live in `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (save); the load is in the components.
- Tooling (`CasaEngine.EditorServices`): the import (`EditorAssetImportService`, `AssimpToGltfConverter`, `RiggedModelToStaticModelConverter`) and `StaticModelAssetDocument` (reads and writes the document of the editor).
- Editor (`CasaEngine.Editor`): `StaticModelAssetDocumentPanel`, `ModelPreviewViewport`, `GltfModelPreview`, `StaticModelComponentEditor`, `StaticModelSubMeshComponentEditor`. The glTF preview calls the runtime path (`ModelLoader`, `SkinnedMeshComponent`), so that the editor draws what the game draws ([ADR-0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md)).
- The runtime reads no data reserved to the editor. The editor reads the glTF through the runtime reader ([ADR-0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md)), with two read options the game does not use (`ReadUnplacedMeshes`, `ReadUnusedMaterials`).

## Dependencies

- The model types depend on MonoGame (`GraphicsDevice`, `VertexBuffer`, `IndexBuffer`, `Effect`), on SharpGLTF (the reader), on StbImageSharp (the decoding of embedded images in `RiggedMaterialImage`), on Newtonsoft.Json (the assets), on the asset manager (`AssetContentManager`, [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)) and on the material runtime (`MaterialBase`, `LitDiffuseMaterial`, `LitPbrMaterial`, `MaterialRuntimeResolver.TryLoadRuntimeMaterial`, the pipeline passes, `RenderItem`, `ViewTransparentQueue`).
- `SkinnedMeshComponent` depends on the animation system (`SkinnedMeshAnimationRuntime`, `AnimationClip`, `SkeletonDefinition`, `RootMotionMode`, the constraints and the foot lock).
- The editor import depends on AssimpNetter (`AssimpToGltfConverter`).
- Who depends on the model types: the render pipeline (the static mesh renderer owns a `ForwardRenderPipeline`), the world (the bounding boxes of the components), the editor (the inspectors and the preview). Other users were not searched.
- Graph limit: the dependency list above comes from reading the `using` lines and the type references of the files of the system; CodeGraph was not used.

## Responsibilities

| Type | Duty |
| --- | --- |
| `StaticModel`, `StaticModelNode`, `StaticModelMesh`, `SubMesh` (`Rendering/Models/`) | The data of a `.staticModel`, its load from JSON, the creation of GPU buffers (`StaticModelMesh.Initialize`), the once-only initialisation (`StaticModel.Initialize`). |
| `StaticMorphTarget`, `StaticMorphClip`, `StaticMorphJsonSerializer`, `StaticMorphSampler`, `StaticMorphBlender`, `StaticMorphMeshInstance` | The morph targets and clips of a `.staticModel`, the reading of their JSON (written by `StaticMorphJsonWriter`, `CasaEngine.EditorServices`), the weights at a time, the blend on the CPU, and the vertex buffer of one mesh for one effect element ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md)). |
| `StaticModelMaterialSlots`, `StaticModelMaterialSlot` | Naming and indexing of the material slots, the match between an override and a slot (`FindMatchingOverride`), the orphan overrides (`FindOrphanOverrides`). |
| `StaticModelMaterialResolver` | The material of a mesh or sub-mesh: material asset, then fallback texture, then magenta "[Missing Material]". |
| `StaticModelMaterialOverrideResolver` (internal) | The materials and property blocks of the overrides of a component, per slot index. |
| `MaterialSlotOverride`, `MaterialSlotOverrideJsonSerializer` | An override and the reading of its JSON; the editor writes it with `MaterialSlotOverrideJsonWriter` (`CasaEngine.EditorServices`). |
| `StaticModelComponent`, `StaticModelSubMeshComponent` | The component that owns the model asset id and the overrides and generates one sub-mesh child per node; the child that submits a mesh to the renderer. |
| `ArrowComponent` | A `StaticModelComponent` that builds its own `StaticModel`. |
| `SkinnedMeshAsset`, `SkinnedMesh` | The data of a `.model` and its runtime, with the handles on the rigged model, the skeleton and the clips. |
| `RiggedModel`, `RiggedModelMesh`, `RiggedModelMaterial`, `VertexPositionTextureNormalTangentWeights` | The model read from a glTF file: meshes, bones, materials, skeleton and clips, plus the palettes of matrices. It also has lists of morph targets and morph clips, but the reader fills none: they are set only by `RiggedModel.OverrideRuntimeMorphAssets`, which has no caller in the repository ([animation-deformer-support-policy.md](../engine/animation-deformer-support-policy.md)). |
| `GltfRiggedModelReader`, `GltfRiggedMaterialReader`, `ModelLoader` | The glTF read and the loader registered for `RiggedModel`. |
| `SkinnedMeshComponent` | The component that owns `SkinnedMeshAssetId`, the skinning mode, the tint, material and blend state, and submits the model to the skinned renderer. |
| `SkinningModeSelectionResolver`, `SkinningModeShaderResolver` | The effective skinning mode, and the technique of `skinEffect.fx` for a mode and a material. |
| `SkinnedMaterialCoverage`, `SkinnedBlendLayering`, `SkinnedMeshBounds` | The blend and coverage state of a skinned mesh, the nearest-layer choice, the bounding boxes per joint. |
| `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent` | The queues of meshes and their flush per view. |
| `StaticModelAssetDocument`, `StaticModelAssetDocumentPanel`, `ModelPreviewViewport`, `GltfModelPreview` | The editor document and its preview. |

The area has a lot of code that is not used. `RiggedModel` keeps a legacy immediate draw and a legacy animation path (about 400 lines): they are called only by tests, and the immediate draw dereferences an `Effect` that no runtime path assigns. Fields and helpers have no reader (`FirstRealBoneInTree`, `CreateStaticAnimationLookUpFrames`, `AssimpToGltfConverter.EnsureGltf`), a `TODO` block at the top of the file speaks of Assimp, and `StaticModelSubMeshComponent.Load` only calls the base. See [the review](../audits/retrodoc-review-models.md) (D11).

## Entry points

- Creation by asset: `AssetContentManager.Acquire<T>(id)` and `LoadFromFile<T>(path)`, with the loaders registered in `AssetLoaderRegistry` (`RiggedModel` to `ModelLoader`, `SkinnedMesh` and `StaticModel` to `AssetLoader<T>`). `ModelLoader.IsFileSupported` accepts `.gltf` and `.glb`.
- Creation by world: `StaticModelComponent.InitializeWithWorld`, `SkinnedMeshComponent.InitializeWithWorld`, both called when the world initialises a component.
- Creation by code: `new StaticModelComponent { StaticModel = model }`, `new SkinnedMeshComponent { SkinnedMesh = skinnedMesh }`, `StaticModel.CreateFromPrimitive`, `SkinnedMesh.SetRiggedModel` (used by the preview, which keeps the model owned by its caller).
- Draw: `StaticModelSubMeshComponent.Draw` calls `StaticMeshRendererComponent.AddMesh`; `SkinnedMeshComponent.Draw` calls `SkinnedMeshRendererComponent.AddMesh`.
- Editor: `GameEditor.TryOpenStaticModelAsset` for a `.staticModel`; `AssetPreviewPanel` for a `.glb` or `.gltf`; `EditorAssetImportService.ImportFile` for the import.

## Lifecycles

**`StaticModel`**:

1. `StaticModel.Load` reads the nodes and meshes. `StaticModelMesh.Load` reads the vertices, optional tangents and colours, indices, sub-meshes and ids, then checks the indices and sub-mesh ranges against the buffers.
2. `Initialize(AssetContentManager)` runs once (`_isInitialized`): `StaticModelMaterialSlots.EnsureMetadata`, `mesh.Initialize(GraphicsDevice)` (creates a `VertexBuffer` and an `IndexBuffer`, the vertex type depends on the presence of colours and tangents), then `StaticModelMaterialResolver.ResolveMeshMaterial` and `ResolveSubMeshMaterial`.
3. `RefreshResolvedMaterials` resolves the materials again (after a material change); it also sets `_isInitialized` to true, even when `Initialize` never ran (D12).
4. `Dispose` gives back the texture handles of the meshes. It does not release the buffers (D5).

**`StaticModelComponent`**: `InitializeWithWorld` takes an `AssetHandle<StaticModel>` when `StaticModelAssetId` is not empty and `StaticModel` is null, initialises the model, normalises the overrides (`NormalizeMaterialOverrides`), deletes the children generated before and rebuilds them (`BuildHierarchy`). Setting `StaticModelAssetId` on a component in a world does the same at once, and `SkinnedMeshComponent.SkinnedMeshAssetId` loads its mesh at once ([ADR-0533](../decisions/0533-a-model-chosen-in-a-world-is-loaded-at-once.md)). `Detach` gives the handle back.

**`SkinnedMesh`**: `Load` reads the ids; `Initialize` acquires the `RiggedModel` by id and, when a skeleton and clips are named, acquires them and keeps them as its own `SkeletonDefinition` and `AnimationClips` after `RiggedModel.CheckRuntimeAnimationAssets`; the shared model is not changed ([ADR-0492](../decisions/0492-each-model-has-its-own-skeleton-and-clips.md)). The clips that get the `animation_events` of the model are copies held the same way. `Dispose` gives all the handles back.

**`SkinnedMeshComponent`**: `InitializeWithWorld` acquires the `SkinnedMesh`, then `EnsureAnimationRuntime` creates the runtime of the animation. `Update(elapsedTime)` advances the runtime. `Draw` submits the mesh. `Detach` releases the handle and the runtime.

## Update and render order

- `Update`: `SkinnedMeshComponent.Update` runs the animation runtime and marks the bounding box dirty when the pose changes. `StaticModelComponent` and its sub-meshes have no update of their own.
- Draw: the world calls `Draw` on the components, which only queue (`AddMesh`). An entity that the camera does not see but that stands in the shadow map is walked by `SubmitShadowCasters` instead, which queues into the shadow-only lists (`AddShadowCaster`; see [the render pipeline architecture](render-pipeline.md)). The meshes are drawn when the renderers are flushed, in the order of the renderer list built by `CasaEngineGame.Initialize` (`MeshRendererComponent`, then `SkinnedMeshRendererComponent`, among others: see [the render pipeline architecture](render-pipeline.md)). That list fixes which mesh renderer flushes first.
- Inside `StaticMeshRendererComponent.Flush`: items are sorted by `RenderItemOrder` and drawn by the `ForwardRenderPipeline` owned by this renderer (shadow, scene depth, sky, opaque, transparent). Transparent items go to the `ViewTransparentQueue` of the view, with the centre computed by `StaticModelMesh.GetDrawCenter`.
- Inside `SkinnedMeshRendererComponent.Flush`: `DrawShadowCasters` (visible and shadow-only meshes), `DrawSceneDepth` (meshes that are not blended), then `DrawRiggedModel` for each model: opaque meshes are drawn at once, blended meshes are kept in a list and sorted by view depth or given to the `ViewTransparentQueue`; `DrawNearestLayerDepth` serves `SkinnedBlendLayering.NearestLayer`.
- Outside that order: the skinned renderer also registers `DrawShadowCasters` as a post-shadow callback on the static renderer (`RegisterPostShadowCallback`), and calls it again in its own `Flush`. The shadow casters of a skinned mesh may therefore be drawn twice in a frame (D13, an open question of [the review](../audits/retrodoc-review-models.md)). The immediate draw `RiggedModel.Draw` is not part of the frame; only tests call it (D11).

## Data flows

```mermaid
flowchart LR
    A[".gltf / .glb"] --> B[GltfRiggedModelReader]
    B --> C[RiggedModel]
    I[EditorAssetImportService] --> A
    I --> S[".staticModel + .material + .texture"]
    I --> M[".skeleton + .skeletonAnim + .model"]
    S --> D[StaticModel]
    M --> E[SkinnedMesh]
    E --> C
    D --> F[StaticModelComponent]
    F --> G[StaticModelSubMeshComponent]
    E --> H[SkinnedMeshComponent]
    G --> J[StaticMeshRendererComponent]
    H --> K[SkinnedMeshRendererComponent]
    J --> L[ForwardRenderPipeline]
    J --> N[ViewTransparentQueue]
    K --> N
    K --> O["skinEffect.fx"]
```

- **Static model to draw call.** A `.staticModel` is loaded by `AssetLoader<StaticModel>`; `StaticModelComponent` initialises the model and builds the children; each child's `Draw` calls `AddMesh` with the mesh, the world matrix, the material overrides by slot index and the property blocks; `Flush` builds a `RenderItem` per sub-mesh or slot (the material of the override, then of the sub-mesh, then of the mesh), sorts, and the pipeline passes draw them.
- **Skinned model to draw call.** A `.model` is loaded by `AssetLoader<SkinnedMesh>`; `SkinnedMesh.Initialize` acquires the glTF through `ModelLoader`; the component gives the renderer a pose provider (the animation runtime, or `RiggedModelPoseProvider` for the bind pose). `Flush` writes the palette of the pose, picks the technique of `skinEffect.fx` (`RiggedModelDraw`, `RiggedModelDrawDualQuaternion`, `RiggedModelDrawPbr`, `RiggedModelDrawPbrDualQuaternion`, `RiggedModelSceneDepth`) through `SkinningModeShaderResolver` and draws indexed triangle lists.
- **Reimport of a static model.** `EditorAssetImportService.PlanStaticModelReimport` reads the original file with the reading and the refusals of the import, and returns a `ModelReimportPlan` without writing anything: the new contents of files, the catalog entries of new files, the record of `ImportSources.json`, the report and the warning. `FileReplacement.TryApply` writes it. What follows the source and what is kept is [ADR-0514](../decisions/0514-a-reimport-follows-the-source-and-keeps-what-the-author-changed.md). Neither plan lets an exception out: the reason comes back in `error`.
- **Reimport of a rigged model.** `EditorAssetImportService.PlanRiggedModelReimport` returns the same kind of plan. It reads the `.model` of the record, or the one named after the source copy, and keeps its id and the ids of its files. The geometry, the skeleton and the movement of the clips follow the source; the `events` of a `.skeletonAnim`, the `animation_events` of the `.model`, its default clip and the clips added by hand are kept, and new clips go at the end of the list. A clip the source no longer has keeps its file; it stays in the `.model` while it loads with the new skeleton. Bones that are gone are listed. A clip of the source whose kept event places a sound on a gone bone refuses the whole reimport. A skeleton the author gave the `.model` is kept and not written. Only the geometry the import made is written over; a `.model` whose geometry is its `.gltf` copy and needs a `.glb` (ADR-0517) gets one under a free name.
- **Reimport in the editor.** `ModelReimportTarget.Find` says which file of the project can be reimported and from which source copy. `ModelReimport.Plan` calls the plan of the kind of model; `ModelReimport.TryApply` refuses during Play and over an unsaved document (`ModelReimportHost`), writes with `FileReplacement`, reloads with `ReloadModelAssets` (ADR-0515), puts the files back when that fails, and returns the `AppliedModelReimport` that the history entry of the Content Browser undoes and redoes. Nothing runs between the plan and the write: the files are not checked again.
- **Import.** `EditorAssetImportService.ImportFile` reads the model file (a non-glTF file is converted first: `AssimpToGltfConverter.Convert` builds an in-memory binary glTF, then writes it as a temporary `.glb` file, which the runtime reader then reads). A model with more than one bone or with animations is a rig: it is written as `.skeleton`, `.skeletonAnim` and `.model`, with the `.glb` kept when the source was converted. Any other model goes through `RiggedModelToStaticModelConverter.Convert` and is written as `.staticModel` with `.material` and `.texture` files ([ADR-0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md), [ADR-0320](../decisions/0320-tooling-reads-a-static-model-through-the-import-read.md)).

## Memory and ownership

- **Asset handles.** The components take counted handles (`AssetHandle<T>`) on the model, `SkinnedMesh`, `RiggedModel`, skeleton and clips, and give them back in `Detach` and `Dispose` ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)). A `SkinnedMesh` or `StaticModel` set directly by code has no handle on the component.
- **Duplicated skinned entity.** The copy constructor of `SkinnedMeshComponent` copies `SkinnedMeshAssetId` and the `SkinnedMesh` reference. The copy takes its own handle when it enters a world (`InitializeWithWorld`).
- **GPU buffers of a static model.** `StaticModelMesh.Initialize` creates the buffers. The asset manager releases them where it frees the model (the collection at a world change, a replaced instance, a removed loader), except for a mesh another model of the manager also holds ([ADR-0637](../decisions/0637-a-freed-static-model-releases-its-gpu-buffers.md)); `StaticModel.Dispose` only gives back the texture handles. The editor releases the buffers of its own models by hand (`StaticModelAssetDocumentPanel.ReleaseModel`, `MaterialPreviewViewport.Dispose`). `StaticModelMesh.Initialize` does not release buffers it replaces. `ArrowComponent` builds a new model per instance with no handle, so its buffers are never released (D5, X5).
- **Skinned buffers and textures.** `RiggedModel.Dispose` releases the buffers of its meshes (`ReleaseMeshGraphicsResources`) and the images it owns (`RiggedMaterialImage`). After a device reset `AssetContentManager.OnDeviceReset` calls `RiggedModel.OnDeviceReset`, which loads the images again and remaps the textures of the meshes; `TrackedTexture` assigns the texture slots again.
- **Reload in place** ([ADR-0515](../decisions/0515-a-model-is-reloaded-in-place-by-evicting-its-cached-instances.md)). `CasaEngineGame.ReloadModelAssets(ids)` (`ModelAssetReloader`) evicts the listed assets and the cached ones made of them from `AssetContentManager`, loads the new models, then initialises again the `StaticModelComponent`, `SkinnedMeshComponent` and mesh-particle users of the current world and of the view worlds; the current clip starts over. A failed load, an unreadable changed image, texture or material included, puts the old instances and compiled materials back; a component that cannot take its new model shows none and is logged. Old textures of compiled materials go at the next `CollectUnreferenced`. An evicted instance keeps the count of its own holders and is disposed when it reaches zero, a `StaticModel` with its buffers (also at `CollectUnreferenced`). In the editor, `GameEditor.ReloadModelAssets` also reloads the open static model (when saved), animation clip and `.glb` preview documents. Nothing calls it yet: the reimport command is a later task of `openspec/changes/add-model-reimport`.
- **Shared `RiggedModel`.** One instance per glTF asset is shared by the `SkinnedMesh` objects that name it; a call to `OverrideRuntimeAnimationAssets` changes it for every model without clips of its own.
- **Per-frame allocations.** Both renderers take their queue entries (`MeshInfo`, `SkinnedMeshInfo`) from a pool and give them back when the queue is cleared, and `StaticModelSubMeshComponent.GetBoundingBox` reads the vertices by index, so neither allocates per call. The renderers still allocate a `RenderStats` and a `GraphicsStateGuard` when none is given (D4; the guard allocation is also in [the render pipeline review](../audits/retrodoc-review-render-pipeline.md), X1). The queues themselves are kept and cleared.

## Threading

No threading found in the model types, the readers, the components or the two renderers: no `Task`, `Parallel`, lock or thread-local use in these files. Loading happens on the thread that calls the asset manager; the editor panel builds its buffers on the thread that owns the graphics device.

## Events

- `RiggedModel.AnimationEventTriggered` and `RiggedModel.PosePostProcessing`: events of the animation system, described by the skeletal animation documents.
- `StaticMeshRendererComponent.RegisterPostShadowCallback(Action<RenderContext>)`: one subscriber in the code, `SkinnedMeshRendererComponent.LoadContent`.
- `AssetContentManager.OnDeviceReset` (subscribed to `GraphicsDevice.DeviceReset`) calls `OnDeviceReset` on every cached asset that implements `IAssetable`, `RiggedModel` among them.
- Editor: `StaticModelAssetDocumentPanel.DirtyStateChanged`, subscribed by `GameEditor` to update the tab title.

## Serialization

- `.staticModel`: written by `EditorAssetJsonSerializer.SaveStaticModel`, `SaveStaticModelNode`, `SaveStaticModelMesh` and `SaveSubMesh`; read by `StaticModel.Load`, `StaticModelNode.Load`, `StaticModelMesh.Load` and `SubMesh.Load`. The keys are in [the engine guide](../engine/models.md). Optional blocks (`material_asset_id`, `sub_meshes`, `tangents`, `colors`, `morph`, `morph_weights`, `morph_clips`) are written only when not empty.
- `.model`: written by `SkinnedMeshAssetJsonWriter.Save` (`CasaEngine.EditorServices`), read by `SkinnedMeshAssetJsonSerializer.Load`; the older key `rigged_model_asset_id` is still read when `geometry_asset_id` is missing.
- Components: `EditorEntityJsonSerializer` writes `static_model_asset_id`, `cast_shadows`, `receive_shadows` and `material_slot_overrides` for a `StaticModelComponent` (the generated children are skipped), and `skinned_mesh_id`, `cast_shadows`, `receive_shadows` for a `SkinnedMeshComponent`. The serializer also writes `skinning_mode_selection` for a `SkinnedMeshComponent` when the choice is not `RiggedModelDefault`. It writes `root_motion_mode` when the chosen mode (`RootMotionMode`, not the one a bridge forces) is not `Observe`; `SkinnedMeshComponent.Load` reads it.
- A malformed value in a model file raises a bare `FormatException`, or, for a missing key, an `ArgumentNullException` or a `NullReferenceException`, that does not name the mesh or the key: see [the review](../audits/retrodoc-review-models.md) (D7) and [the assets review](../audits/retrodoc-review-assets.md) (D1, D15).
- A change of key or structure of these formats was not found in the code; there is no version field.

## Asset pipeline

- Import (S09 border): described in [the assets architecture](assets.md) and [the assets editor guide](../editor/assets-editor.md); this page only gives the model-specific steps. `ReadModelForImport` calls the runtime reader with `ReadUnplacedMeshes` and `ReadUnusedMaterials`; a rig is detected when the model has more than one bone or any animation (`IsRig`).
- Catalogue and load: the `.model`, `.staticModel`, `.glb`, `.skeleton`, `.skeletonAnim` and `.material` assets are catalogue entries (asset types `model`, `staticmodel`, `glb`, `skeleton`, `skeletonanim`, `material`), loaded by id. The `RiggedModel` is built from the `.glb` at load, so the `.model` stays a small JSON file.
- glTF reading (`GltfRiggedModelReader`): validation is skipped at load and extension checks are done by `GltfRiggedMaterialReader.ValidateExtensions`; node names for unnamed nodes are `node-<index>`; a file with a single top-level node uses it as the root, otherwise the reader makes a root named `__GltfRoot__`; the bones are the joints of the skins; the winding of every triangle is reversed; `COLOR_0` is encoded as a display colour; a mesh with no NORMAL gets smooth area-weighted normals and an information log line. The palette index of a bone is the length of `FlatListToBoneNodes` at its creation, without a check against `MaxGlobalBones` (D3). The bounds of a mesh start from the origin (D8). A node animated and written as a matrix without a TRS form fails the load (D9). With several skins, the first inverse bind matrix of a joint wins (D15).

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (no bilinear filtering of textures: a glTF sampler that asks for NEAREST sets `RiggedModelMesh.UseNearestFiltering`, which the skinned renderer draws with `SamplerState.PointClamp`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S13.

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (polygons without back-face culling and alpha cut-outs: `GltfRiggedModelReader.ApplyMaterialFlags` copies `doubleSided`, the `MASK` cut-off and the sampler filter into `IsDoubleSided`, `AlphaCutoff` and `UseNearestFiltering`, applied by the skinned renderer as `RasterizerState.CullNone`, an alpha test and point sampling). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S13.

- Materials in glTF: `GltfRiggedMaterialReader` reads the alpha mode (`OPAQUE`, `MASK`, `BLEND`), the extra `blend_mode`, the base colour, metallic, roughness and emissive factors, the normal, occlusion, emissive and specular textures and the sampler. It reads more than the skinned renderer draws: the renderer uses only the alpha, double-sided flag, cut-off and filter of the material (D10, an open question).

## Errors

- `ModelLoader.LoadAsset` catches every exception of the reader, logs it and returns null; the caller sees a missing model, not the exception.
- A glTF with an unsupported required extension returns null with an error; an unsupported used extension is a warning. Out-of-range material values are bounded with a warning.
- `StaticModelMesh.Load` logs an error and loads the mesh without tangents or colours when their count does not match the vertex count. Indices or sub-mesh ranges outside the buffers are reported once with the mesh name, and `StaticMeshRendererComponent` never takes that mesh (`AddMesh`, `AddShadowCaster`). The format of ids is not checked (D7).
- A skinned model with more than 127 joints is refused by the reader before anything is written into the palette arrays, with the file, the count and the limit in one logged error.
- An unresolvable material becomes the magenta "[Missing Material]" with an error in the log; this is a visible default, not an exception.
- `AssimpToGltfConverter.Convert` throws `NotSupportedException` when the export format `glb2` is missing in AssimpNetter (deliberate, per the review).
- The editor panel reports a failed save or a failed material change in its status line and does not throw.

## Extension points

- A new asset loader: `AssetLoaderRegistry` registers the loader of each asset type (`RegisterAssetLoader`).
- A new pose source for the skinned renderer: implement `ISkinnedMeshPoseProvider` (the two implementations are `SkinnedMeshAnimationRuntime` and `RiggedModelPoseProvider`).
- A new material channel for a skinned mesh: `SkinnedMeshComponent.Material` and `PbrMaterial`, and `SkinnedMaterialCoverage` for blend state.
- A new skinning technique: `SkinningModeShaderResolver` and the techniques of `skinEffect.fx`.
- A new inspector for a component: `ComponentEditorRegistry` lists the editors by component type (`StaticModelComponentEditor`, `StaticModelSubMeshComponentEditor`); `SkinnedMeshComponent` falls to `TransformComponentEditor` (the transform, then a generic "Properties" section).
- A new editor document route: the list built by `GameEditor.GetAssetDocumentRoutes` (`.staticModel` is one entry).

## Performance constraints

- Hot paths of AGENTS.md section 9.3: `Update`, `Draw`, `Flush`. The code breaks the allocation rule in these places: a `RenderStats` and a `GraphicsStateGuard` per flush when none is given; and `StaticModelSubMeshComponent.GetBoundingBox` transforms every vertex of the mesh when the world asks for the bounds of a dynamic entity (D4). The renderers keep their lists between frames.
- The skinning palette is limited to 128 matrices (`Bones[128]` in `skinEffect.fx`, `RiggedModel.MaxGlobalBones`) and 256 `Vector4` for dual quaternions.
- `VertexPositionTextureNormalTangentWeights.VertexDeclaration` is built with a static mutable counter (`VertexElementByteOffset.CurrentByteSize`), and declares the tangent and bitangent with the usage `Normal` and indices 1 and 2; correctness depends on the order of evaluation of the static initialiser (D14).
- State is restored: `SkinnedMeshRendererComponent` restores the blend, depth, rasterizer and sampler state in a `finally` after drawing. The states of the static passes are described in [the render pipeline architecture](render-pipeline.md).

## Patterns in use

- **Counted handle** for shared assets ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)) in `StaticModelComponent`, `SkinnedMeshComponent` and `SkinnedMesh`.
- **Generated children** in `StaticModelComponent` (`IsGeneratedFromModel`): a derived hierarchy that is rebuilt from the asset at load and never saved.
- **Per-frame submission queue**: components queue `AddMesh` in `Draw`, the renderer draws in `Flush`; a transparent queue shared per view.
- **Strategy by key**: the technique of the skinned effect is chosen by `SkinningModeShaderResolver` from the mode and the material.
- **Wrapper over a document**: `StaticModelAssetDocument` carries the model of the editor; `DocumentInspectorHistory` carries its undo.

Duplicates and leftovers listed by [the review](../audits/retrodoc-review-models.md), stated as facts:

- **X1.** The test "is this file a glTF" is written four times: `ModelLoader.IsFileSupported`, `GltfRiggedModelReader.IsFileSupported`, `AssimpToGltfConverter.RequiresConversion` and `AssimpToGltfConverter.EnsureGltf` (this one has no caller).
- **X2.** The flags of a glTF material (double-sided, alpha cut-off, nearest filter) are stored twice: in `RiggedModelMesh` and in `RiggedModelMaterial`; `SkinnedMaterialCoverage.Resolve` reads both.
- **X3.** The draw of a skinned model is written twice, with two sorts of the transparent meshes: `RiggedModel.Draw` (only tests call it) sorts by clip-space depth, the renderer sorts by view depth.
- **X4.** The rule "an override belongs to a slot" is written in `StaticModelMaterialSlots` (`Match` for all the slots, `FindMatchingOverride` for one slot of a list already matched, [ADR-0541](../decisions/0541-material-overrides-find-their-part-by-name-before-number.md)) and in `StaticModelComponent.IsMatchingSlot` (name or number), which clearing and `HasMaterialOverride` use.
- **X5.** The release of the buffers of a static model is written in two editor classes (`StaticModelAssetDocumentPanel.ReleaseModel`, `MaterialPreviewViewport.Dispose`).
- **X6.** The submission of a skinned sub-mesh is written three times in `SkinnedMeshRendererComponent` (`DrawSceneDepthMesh`, `DrawRiggedMesh`, `DrawRiggedMeshShadowCaster`).
- **C1 (candidate).** Two lifecycles of textures: `RiggedMaterialImage` and `TrackedTexture` on one side, the `Texture` assets taken by handle on the other. The material runtime (`Materials/Runtime/`) was not compared.
- **C2 (candidate).** The legacy animation sampling of `RiggedModel.RiggedAnimation` and the tracks of `AnimationClip` are built from the same keys; the legacy path is reached only by tests.
- **D11.** Dead code and global state in `RiggedModel`: `public static Texture2D DefaultTexture` is set by `SkinnedMeshRendererComponent.LoadContent` for the direct draw of tests.

## Related ADRs

- [ADR-0514](../decisions/0514-a-reimport-follows-the-source-and-keeps-what-the-author-changed.md): a model reimport keeps ids and what the author changed.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles replace Load and categories.
- [ADR-0106](../decisions/0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md): display colours decoded to linear light.
- [ADR-0111](../decisions/0111-a-skinned-mesh-may-carry-a-lit-pbr-material.md): a skinned mesh may carry a lit PBR material.
- [ADR-0515](../decisions/0515-a-model-is-reloaded-in-place-by-evicting-its-cached-instances.md): a model is reloaded in place by evicting its cached instances.
- [ADR-0112](../decisions/0112-the-gltf-static-model-reader-keeps-the-gltf-pbr-material-channels.md): the glTF static model reader keeps the PBR material channels.
- [ADR-0116](../decisions/0116-a-scene-depth-pre-pass-feeds-screen-space-ambient-occlusion.md): a scene depth pre-pass feeds SSAO.
- [ADR-0123](../decisions/0123-a-static-model-asset-keeps-the-tangents-of-its-meshes.md): a static model keeps the tangents.
- [ADR-0157](../decisions/0157-skinned-meshes-multiply-their-vertex-colour-and-draw-without-a-texture.md): skinned meshes multiply their vertex colour.
- [ADR-0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md): the glTF preview draws what the runtime loads.
- [ADR-0291](../decisions/0291-the-gltf-reader-names-the-nodes-that-have-no-name.md): the glTF reader names the nodes without a name.
- [ADR-0292](../decisions/0292-a-rigged-material-declares-additive-or-subtractive-blending.md): additive or subtractive blending of a rigged material.
- [ADR-0295](../decisions/0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md): per-component tint and blend mode override.
- [ADR-0296](../decisions/0296-per-component-base-colour-tint-for-skinned-meshes.md): per-component base colour tint.
- [ADR-0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md): one glTF reader for the game and the editor.
- [ADR-0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md): a static model keeps the vertex colours and embedded images.
- [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md): a viewable asset opens in the standard viewport.
- [ADR-0316](../decisions/0316-skinned-meshes-can-blend-their-nearest-layer-only.md): skinned meshes can blend their nearest layer only.
- [ADR-0320](../decisions/0320-tooling-reads-a-static-model-through-the-import-read.md): tooling reads a static model through the import read.
