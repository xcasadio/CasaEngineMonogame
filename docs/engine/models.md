# Static and skinned 3D models

> **Status:** Implemented
> **Verified against:** `e249e3dc2`; the unlit mark of a glTF material against `d7474c7ac` with the change of ADR-0607; the per-model skeleton and clips against `f66aefe72` and the mesh range check against `7b6521bca` with the changes that add them; the reuse of the static mesh queue entries against `882fea7c9` with the change that adds it; what a reimport keeps of a rigged model against `8f08858df` with the change that adds it; the removal of instanced rendering against `f98e3e462` + this change; `RestoreMaterialOverrides` and the models attached under a model against `00311ce71` + the changes that add them; the release of the static model buffers (ADR-0637) against `2b755b412` + this change (tests)
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** Entry point of the 3D model system: the `.staticModel` asset and its `StaticModelComponent` (a generated hierarchy of sub-mesh components, material slots and slot overrides), the `.model` asset and its `SkinnedMeshComponent` (a glTF rigged model, a skeleton and clips), how glTF files are read, the skinning modes, and how the two mesh renderers draw them.
> **Code:** `CasaEngine/Framework/Rendering/Models/`, `CasaEngine/Framework/Scene/Entities/Components/` (`StaticModelComponent.cs`, `StaticModelSubMeshComponent.cs`, `SkinnedMeshComponent.cs`, `ArrowComponent.cs`), `CasaEngine/Framework/Assets/Animations/` (`GltfRiggedModelReader.cs`, `GltfRiggedMaterialReader.cs`, `SkinnedMeshAsset.cs`), `CasaEngine/Framework/Assets/Loaders/ModelLoader.cs`, `CasaEngine/Framework/Materials/Runtime/MaterialSlotOverride.cs`, `CasaEngine/Framework/Rendering/` (`SkinningMode.cs`, `SkinningModeSelection.cs`, `SkinningModeSelectionResolver.cs`), `CasaEngine/Framework/Application/Components/` (`StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`), `CasaEngine/Content/Shaders/skinEffect.fx`

The architecture of the system is in [the architecture page](../architecture/models.md); the editor side is in [the editor guide](../editor/models-editor.md). There is no OpenSpec spec for this system.

## Objective

A model is a mesh with the data needed to draw it in a world. CasaEngine has two kinds, and a game picks the one that fits:

- A **static model** (`.staticModel`) is a tree of nodes that point at meshes. It has no skeleton and no animation. A `StaticModelComponent` draws it.
- A **skinned mesh** (`.model`) names a glTF file (the rigged model), a skeleton and animation clips. A `SkinnedMeshComponent` draws it and plays its clips.

Both are drawn by a mesh renderer that queues what the components submit during `Draw` and flushes it per view (see [the render pipeline guide](render-pipeline.md)). The materials a model uses are described in [materials-workflow.md](materials-workflow.md); the clips and the animation runtime are described in [skinned-mesh-animation.md](skinned-mesh-animation.md).

## Concepts

- **`StaticModel`** (`CasaEngine/Framework/Rendering/Models/StaticModel.cs`): a `RootNode` (`StaticModelNode`, a local position, rotation, scale and a `MeshIndex`, -1 when the node has no mesh) and a list of `StaticModelMesh`. A mesh holds vertices (`VertexPositionNormalTexture`), `uint` indices, optional tangents ([ADR-0123](../decisions/0123-a-static-model-asset-keeps-the-tangents-of-its-meshes.md)) and optional vertex colours ([ADR-0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md)), a primitive type, and optional sub-meshes.
- **`SubMesh`**: a slice of the indices of a mesh (`index_start`, `primitive_count`, `vertex_offset`) that has its own material slot.
- **Material slot** (`StaticModelMaterialSlot`): one entry per mesh that has no sub-mesh, or one per sub-mesh. `StaticModelMaterialSlots.EnsureMetadata` gives every slot a name and an index. The name is the slot name of the mesh, or the mesh name; a sub-mesh without a name is called `<mesh> [n]`; a duplicate name gets the suffix ` 2`, ` 3`. A new index is the largest index in use plus one.
- **Material slot override** (`MaterialSlotOverride`, `CasaEngine/Framework/Materials/Runtime/MaterialSlotOverride.cs`): what a `StaticModelComponent` stores to replace the material of a slot for this instance only (`SlotName`, `SlotIndex`, `MaterialAssetId`, and `MaterialInstanceData`, the property overrides of the material). The names of all the slots are matched first, then each override left goes by its number to a slot that nothing took ([ADR-0541](../decisions/0541-material-overrides-find-their-part-by-name-before-number.md)); an override that finds no slot is kept and listed.
- **Material of a static mesh.** At initialisation `StaticModelMaterialResolver` takes, in this order: the `material_asset_id` of the mesh (or of its sub-mesh), then the fallback texture of the mesh (`texture_asset_id`), wrapped in a lit diffuse material, then a magenta "[Missing Material]". The slot overrides of a component come on top at draw time.
- **`SkinnedMesh`** (`SkinnedMesh.cs`): the runtime of a `.model` asset. It holds the ids of the geometry, of the skeleton and of the clips, and acquires the `RiggedModel` through a counted handle ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)) when `Initialize` is called.
- **`RiggedModel`**: the model read from a glTF file: meshes (`RiggedModelMesh`), a node tree, the bones, the skeleton definition and the clips. It carries at most 128 bones in the matrix palette (`RiggedModel.MaxGlobalBones`).
- **Skinning mode.** `SkinningModeSelection` is the choice stored on a `SkinnedMeshComponent`: `RiggedModelDefault` (0), `LinearBlend` (1) or `DualQuaternion` (2). The renderer uses `LinearBlend` when dual quaternion skinning is requested and the model cannot do it (`SkinningModeSelectionResolver.ResolveEffective`).

## Features

- Static models read from a `.staticModel` file, or built in code (`StaticModelDemo`), with per-mesh and per-sub-mesh materials, tangents, vertex colours and a node tree with local transforms.
- Per-instance material overrides by slot, saved with the world (`material_slot_overrides`), with a list of overrides that no longer match a slot of the model (`GetOrphanMaterialOverrides`), kept so that a re-import does not lose them.
- Skinned meshes with linear blend or dual quaternion skinning, a palette of up to 128 bones, and root motion settings (described in [skinned-mesh-animation.md](skinned-mesh-animation.md)). The runtime can apply morph targets to a skinned mesh, but no reader gives it any: the targets of a glTF are read for static models only, and `RiggedModel.OverrideRuntimeMorphAssets` has no caller in the repository ([animation-deformer-support-policy.md](animation-deformer-support-policy.md)).
- Per-component appearance of a skinned mesh, set from code and never saved: a lit material (`Material`), a lit PBR material (`PbrMaterial`, [ADR-0111](../decisions/0111-a-skinned-mesh-may-carry-a-lit-pbr-material.md)), a tint (`TintColor`, `TintAmount`, [ADR-0295](../decisions/0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md)), a base colour tint (`BaseTintColor`, `BaseTintAmount`, [ADR-0296](../decisions/0296-per-component-base-colour-tint-for-skinned-meshes.md)), a blend mode override (`BlendModeOverride`), `Opacity`, and `BlendLayering` (`AllLayers` or `NearestLayer`, [ADR-0316](../decisions/0316-skinned-meshes-can-blend-their-nearest-layer-only.md)).
- Reading of glTF 2.0 files (`.gltf` and `.glb`) through SharpGLTF, by one reader shared by the game and the editor ([ADR-0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md)): geometry, skin, node names (a node without a name is called `node-<index>`, [ADR-0291](../decisions/0291-the-gltf-reader-names-the-nodes-that-have-no-name.md)), materials (alpha modes `OPAQUE`, `MASK`, `BLEND`; the glTF extra `blend_mode` with `alpha`, `additive` or `subtractive`, [ADR-0292](../decisions/0292-a-rigged-material-declares-additive-or-subtractive-blending.md)), vertex colours (`COLOR_0`, [ADR-0157](../decisions/0157-skinned-meshes-multiply-their-vertex-colour-and-draw-without-a-texture.md)), PNG and JPEG images, and smooth normals computed when a mesh has none.
- Both renderers draw shadow casters and a scene depth pass, and send their transparent meshes to the shared transparent queue of the view (see [the render pipeline guide](render-pipeline.md)).

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the absence of bilinear texture filtering: a glTF base colour sampler that asks for NEAREST filtering makes the skinned renderer sample with `SamplerState.PointClamp`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S13.

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (polygons drawn without back-face culling, and cut-outs by an alpha threshold: the reader copies `doubleSided`, the `MASK` cut-off and the sampler filter of the material into flags of each skinned mesh, which the renderer applies as `RasterizerState.CullNone`, an alpha test and point sampling). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S13.

## Prerequisites

- A project catalogue (`AssetInfos.json`) that lists the model assets: a `.model` names its geometry (a `.glb` or `.gltf` asset), its skeleton (`.skeleton`) and its clips (`.skeletonAnim`) by asset id, and a `.staticModel` names its materials and textures by asset id. The asset types seen in the catalogues of `Projects/WalkMeshSample`, `CasaEngine.Demos` and `Projects/SkinnedAnimationSample` are `glb`, `model`, `skeleton`, `skeletonanim`, `staticmodel` and `material`; only `Projects/SkinnedAnimationSample` has `.skeleton` and `.skeletonAnim` entries. An entry with no `asset_type` (the `.glb` and `.model` entries of `CasaEngine.Demos/Content/AssetInfos.json`) gets its type from the file extension (`AssetInfo.InferAssetType`, called by `AssetCatalog`).
- A world with a view and a light, and the two mesh renderers created by the game (`StaticMeshRendererComponent` and `SkinnedMeshRendererComponent`, see [the render pipeline guide](render-pipeline.md)).
- Models come from the editor import (a glTF, FBX, OBJ or similar file dropped into the project), described in [the assets guide](assets.md) and [the assets editor guide](../editor/assets-editor.md). The import is not repeated here.

## Configuration

### `.staticModel` file

A JSON object (`StaticModel.Load`, `StaticModelMesh.Load`, `StaticModelNode.Load`, `SubMesh.Load`; written by `EditorAssetJsonSerializer`). The sample `Projects/WalkMeshSample/Models/box.staticModel` has one root node `Root`, one mesh `Mesh` (`TriangleList`, `material_index` -1), 24 vertices and 36 indices, and no `material_asset_id`.

| Key | Where | Meaning |
| --- | --- | --- |
| `root_node` | model | The root `StaticModelNode`, or null. |
| `meshes` | model | The list of meshes. |
| `name`, `mesh_index`, `position`, `rotation`, `scale`, `children` | node | Name, index in `meshes` (-1 for none), local transform, child nodes. |
| `name`, `slot_name`, `material_slot_index`, `primitive_type`, `material_index`, `texture_asset_id` | mesh | Name, slot name and index, primitive type, a legacy material index, the id of the fallback texture. |
| `material_asset_id` | mesh, sub-mesh | The material of the mesh or sub-mesh. Written only when not empty. |
| `sub_meshes` | mesh | Written only when the mesh has sub-meshes. Each has `slot_name`, `material_slot_index`, `index_start`, `primitive_count`, `vertex_offset`, and `material_asset_id` when not empty. |
| `vertices`, `indices` | mesh | The vertices (position, normal, texture coordinates) and the `uint` indices. |
| `tangents` | mesh | One tangent per vertex, in the order of `vertices`. Written only when the mesh has tangents. |
| `colors` | mesh | One `[r, g, b, a]` of bytes (0 to 255) per vertex. Written only when the mesh has vertex colours. |
| `morph` | mesh | `targets`: a list of `name`, optional `vertices` (the indices of the vertices the target touches; every vertex without it), `positions` and `colors` (deltas, as rows of numbers in a text). Written only when the mesh has targets. |
| `morph_weights` | node | The weights at rest, `{ "target index": weight }`, the ones that are not zero. |
| `morph_clips` | model | A list of `name`, `duration_seconds` and `channels`: `nodes` (paths of the nodes that follow it), `interpolation` (`step`; linear without it) and `keys` (`t` in seconds, `w` the weights that are not zero). |

When `tangents` or `colors` does not have one entry per vertex, `StaticModelMesh.Load` logs an error and loads the mesh without them.

#### Morph targets of a static model

The import of a glTF without a skeleton reads the `POSITION` and `COLOR_0` deltas of its targets, whatever their number, and each animation of weights as a clip ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md)). A file whose only animations are weights is a static model. Deltas of normals and tangents are ignored; another attribute gives one warning. Two nodes of the same path are refused, since a clip names its nodes by their path. Wrong morph data refuses the `.staticModel` with the place of the error. The supported source is glTF: an FBX goes through a conversion that does not guarantee its shapes. The clips are played by a `mesh` element of a visual effect (see [visual-effects.md](visual-effects.md#morph-clips)); a static model placed in a world keeps its own shape.

### `.model` file

A JSON object (`SkinnedMeshAsset`, `SkinnedMeshAssetJsonSerializer`). `CasaEngine.Demos/Content/SkinnedMesh/kid_idle.model` contains `id`, `name` and `rigged_model_asset_id` only.

| Key | Meaning |
| --- | --- |
| `id`, `name` | The identity of the asset. |
| `geometry_asset_id` | The id of the glTF asset. The older key `rigged_model_asset_id` is still read when `geometry_asset_id` is absent. |
| `skeleton_asset_id` | The skeleton asset. |
| `default_animation_clip_asset_id` | The clip put first in the list of clips (index 0) by `SkinnedMesh.Initialize`. Nothing plays it by itself: the component creates its animation runtime without starting a clip, and a clip plays only after a call to `PlayAnimation` (`LoadingAModelDemo` calls `PlayAnimation(0)`). Written only when not empty. |
| `animation_clip_asset_ids` | The other clips. |

The skeleton and clip ids are applied only when the skeleton id and at least one clip are set (`SkinnedMesh.ApplySeparatedAnimationAssets`); a `.model` with a geometry id alone keeps the skeleton and clips found in the glTF file.

### Components in a `.world` or `.entity` file

| Component | Keys written | Keys read and not written |
| --- | --- | --- |
| `StaticModelComponent` | `static_model_asset_id`, `cast_shadows`, `receive_shadows`, `lighting_layers` and `ambient_override` (only when set), `material_slot_overrides` (only when not empty) | none |
| `SkinnedMeshComponent` | `skinned_mesh_id`, `cast_shadows`, `receive_shadows`, `lighting_layers` and `ambient_override` (only when set), `skinning_mode_selection` (the name of the value, only when it is not `RiggedModelDefault`; an integer is read too), `root_motion_mode` (the author's choice, only when it is not `Observe`) | none |

The sub-mesh children of a `StaticModelComponent` are not saved (`IsGeneratedFromModel`); they are rebuilt from the model at load. An override entry in `material_slot_overrides` is `{ "slot_name": "Mesh", "slot_index": 0, "material_asset_id": "<guid>" }` in `Projects/WalkMeshSample/WalkMeshWorld.world`, with an optional `material_instance` block for property overrides (the older key `property_overrides` is also read, `MaterialSlotOverrideJsonSerializer`).

`SkinnedMeshComponent.Load` reads `skinning_mode_selection`, and the editor serializer (`SaveSkinnedMeshComponent`) writes it only when the choice differs from `RiggedModelDefault`, so a component that keeps the default is saved as before.

## Required components

- `StaticModelComponent` is a primitive component (`PrimitiveComponent`) and a scene component: it is the root component of an entity or a child of a scene component. It needs a model (`StaticModelAssetId`, or `StaticModel` set in code). When the world initialises it, it deletes the sub-mesh children it generated before, and builds one `StaticModelSubMeshComponent` per node of the model tree, with the local transform of the node, the mesh of the node and the overrides of the component. These children draw the meshes.
- `StaticModelSubMeshComponent` is generated; its shadow flags, its [lighting layers](light-component.md#lighting-layers) and its [ambient](light-component.md#the-ambient-of-a-model) come from the parent `StaticModelComponent`.
- `SkinnedMeshComponent` needs a `.model` (`SkinnedMeshAssetId`) or a `SkinnedMesh` set in code. Its animation is run by the runtime described in [skinned-mesh-animation.md](skinned-mesh-animation.md). `SkinnedMeshComponent.Draw` does not draw the child components of the component. See [the review of the world and entities system](../audits/retrodoc-review-world-and-entities.md) (D10).
- Setting `StaticModelAssetId` or `SkinnedMeshAssetId` on a component that is in a world loads the asset at once; `Guid.Empty` removes what was shown, and an asset that cannot be used (not a `.model` or a `.staticModel`, unreadable, or without the texture of a flipbook of the component) is logged and the current one is kept ([ADR-0533](../decisions/0533-a-model-chosen-in-a-world-is-loaded-at-once.md)).
- `ArrowComponent` derives from `StaticModelComponent` and builds a small model of its own.

## Visible lifecycle

1. The world loads the entity. A component that has an asset id takes a counted handle on the asset (`AssetContentManager.Acquire`, [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)) when `InitializeWithWorld` runs, and gives it back in `Detach`.
2. A `StaticModelComponent` initialises the model once (`StaticModel.Initialize`: slot metadata, GPU buffers, materials), then builds its sub-mesh children.
3. Each frame, every drawing component calls `AddMesh` on its renderer during `Draw`. `Flush` runs once per view: it draws shadow casters, the scene depth, then the opaque meshes, and puts the transparent ones in the queue of the view.
4. A skinned mesh draws the pose of the animation runtime of the component. Without an animation runtime it draws the bind pose.
5. On unload the components give their handles back. The vertex and index buffers of a static model nobody holds are released when the asset manager frees it, at a world change.

## C# usage

Namespaces: `CasaEngine.Framework.Rendering.Models` (`StaticModel`, `StaticModelMesh`, `StaticModelNode`, `SkinnedMesh`), `CasaEngine.Framework.Scene.Entities.Components` (`StaticModelComponent`, `SkinnedMeshComponent`), `CasaEngine.Framework.Scene.Entities` (`Entity`).

A static model built in code, adapted from `CasaEngine.Demos/Demos/StaticModelDemo.cs` (`Initialize`, which has three meshes and more nodes). `StaticModelComponent` initialises the model itself when the world initialises it, so the code does not call `Initialize` on the meshes:

```csharp
var model = new StaticModel { Name = "DemoModel" };
model.Meshes.Add(boxMesh);                       // index 0

var rootNode = new StaticModelNode { Name = "Root", MeshIndex = -1 };
rootNode.Children.Add(new StaticModelNode { Name = "Cube A", MeshIndex = 0, Position = new Vector3(-2f, 0.5f, 0f) });
model.RootNode = rootNode;

boxMesh.Material = new LitDiffuseMaterial { DiffuseColor = new Color(160, 120, 80) };

var entity = new Entity { Name = "StaticModelEntity" };
entity.RootComponent = new StaticModelComponent { StaticModel = model };
world.AddEntity(entity);
```

`boxMesh` is created in the demo by `CreateMesh`: `new StaticModelMesh { Name = name }` then `mesh.SetData(primitive.Vertices.ToArray(), primitive.Indices.ToArray())`.

A skinned mesh loaded from an asset, from `CasaEngine.Demos/Demos/LoadingAModelDemo.cs` (`Initialize`):

```csharp
SkinnedMesh skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>("SkinnedMesh\\kid_idle.model");
skinnedMesh.Initialize(game.AssetContentManager);

var entity = new Entity { Name = "kid" };
var character = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
entity.RootComponent = character;
character.LocalScale = new Vector3(0.1f);
character.PlayAnimation(0);
world.AddEntity(entity);
```

Slot naming and override lookup, from `CasaEngine.Tests/Graphics/StaticModelMaterialSlotsTests.cs`: `StaticModelMaterialSlots.EnsureMetadata(model)` names the slots (`Body`, `Door [1]`, `Door Panel`); `StaticModelMaterialSlots.FindMatchingOverride(overrides, slot)` returns the override whose slot name matches (without regard to case) before one whose index matches. On a component, `SetMaterialOverride(slot, materialAssetId)`, `ClearMaterialOverride(slot)` and `GetMaterialSlots()` are the calls the editor uses. `RestoreMaterialOverrides(overrides)` puts the whole list back, the `material_instance` settings of each entry included: the undo of the editor uses it, because `ClearMaterialOverride` drops those settings with the entry. The overrides of a `StaticModelComponent` apply to the sub-meshes it generated; a `StaticModelComponent` attached under it, at any depth, keeps and draws its own.

A glTF file read directly, as the tests do (`CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs`): `new GltfRiggedModelReader().LoadAsset(path)` returns a `RiggedModel`; `GltfRiggedModelReader.IsFileSupported(path)` checks the extension. `ModelLoader` (registered for `RiggedModel` in `AssetLoaderRegistry`) calls the reader, catches every exception, logs it and returns null.

## Verified examples

- `StaticModelDemo` ("Static model demo", `CasaEngine.Demos/Demos/StaticModelDemo.cs`): run from a copy of the demo output with `CASAENGINE_START_DEMO="Static model demo"`; the capture shows a ground box with a checkerboard texture, a brown cube and a blue sphere.

![The static model demo: a checkerboard ground, a brown cube and a blue sphere](../images/engine/models-static-model-demo.png)

- `LoadingAModelDemo` ("Loading a model", `CasaEngine.Demos/Demos/LoadingAModelDemo.cs`): run the same way; the capture shows the animated `kid` character loaded from `SkinnedMesh/kid_idle.model`.

![The loading a model demo: an animated character loaded from a .model asset](../images/engine/models-loading-a-model-demo.png)

- Tests run with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build` and filters on the glTF reader (`GltfRiggedModelReaderTests`), the import (`StaticModelImportReadTests`, `AssimpToGltfConverterTests`, `EditorAssetImportServiceTests`), the static model (material slots, resolvers, component handles, tangent and vertex colour serialisation) and the skinned mesh (`SkinnedMesh*`, `SkinningModeSelectionResolverTests`, GPU tests of tint, blend mode and PBR): 290, 147 and 29 passed in three runs, none failed.
- Only read, not run: `SkinnedMeshDemo` (`CasaEngine.Demos/Demos/SkinnedMeshDemo.cs`).
- Not exercised by hand: the effect on a game of a changed skinning mode, and the loading of a glTF file with more than 127 joints.

## Editor integration

- A `.staticModel` opens in a "Static model" document with a 3D preview and a "Meshes" inspector in which the material of each mesh or sub-mesh is set. See [the editor guide](../editor/models-editor.md).
- In the world editor, a `Static Model` component shows a "Model" category (the model asset) and a "Materials" category (one group per slot, with an override picker and a summary of the default material), a `Sub Mesh` component shows its mesh (read-only) and a "Materials" category with the slots of that mesh, whose chosen materials the parent `Static Model` keeps ([ADR-0538](../decisions/0538-a-sub-mesh-sets-the-material-its-model-keeps.md); it cannot be added from the editor or the remote commands; one found in a world is loaded and saved), and a `Skinned Mesh` component uses the transform editor (the transform, then a generic "Properties" section). The remote-control types `Static Model`, `Skinned Mesh` and `Arrow` appear in `component.types`.
- The import of a glTF, FBX or OBJ file creates a `.staticModel` plus materials and textures, or, for a file with a skeleton or animation, a `.skeleton`, `.skeletonAnim` and `.model` ([the assets editor guide](../editor/assets-editor.md)).
- A `.glb` or `.gltf` file opens in a read-only preview that draws the model through the runtime path ([ADR-0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md)). A `.model` file has no document of its own.

## Constraints

- A model keeps its own units: the engine does not scale it. `LoadingAModelDemo` scales its character by 0.1 on the component.
- The palette has 128 matrices (`RiggedModel.MaxGlobalBones`, `Bones[128]` in `skinEffect.fx`); the dual quaternion palette has 256 `Vector4`. Index 0 is a dummy bone, so a glTF with more than 127 joints does not load (see Limitations).
- Triangle winding of a glTF mesh is reversed on read (the indices of each triangle become A, C, B) to match the culling of the engine. The skinned renderers draw triangle lists only.
- Several `.model` files may name the same geometry: each keeps its own skeleton, clips and added events (`SkinnedMesh.AnimationClips`, [ADR-0492](../decisions/0492-each-model-has-its-own-skeleton-and-clips.md)).
- The `RiggedModel` of a `.model` is shared by every component that uses it. Do not edit its meshes, bones or clips from game code.
- A required glTF extension the reader does not know makes the load fail with an error; a used extension it does not know is logged as a warning. Supported: `KHR_materials_specular`, `KHR_materials_clearcoat` (parameters only; clear-coat textures are not supported), `KHR_materials_unlit` (a skinned model draws the marked material without lighting, see [Unlit materials](skinned-mesh-animation.md#unlit-materials); a static import logs a warning and gives a lit material) and `KHR_mesh_quantization`.
- A `blend_mode` extra on a glTF material is accepted only with the alpha mode `BLEND`, and only the values `alpha`, `additive` and `subtractive`; anything else is an error.
- Only PNG and JPEG images are read from a glTF file.

## Limitations

Defects found by [the review of the models system](../audits/retrodoc-review-models.md) that touch the behaviour above:

- **Joint limit.** A glTF with more than 127 joints does not load: one error gives the file, the number of joints and the limit, and `ModelLoader` returns null.
- **D4.** `StaticModelSubMeshComponent.GetBoundingBox` transforms every vertex of the mesh at each request. The queue entries of both renderers are reused, so submitting allocates nothing. See [the review](../audits/retrodoc-review-models.md).
- **D5.** The asset manager releases the vertex and index buffers of a `StaticModel` it frees ([ADR-0637](../decisions/0637-a-freed-static-model-releases-its-gpu-buffers.md)). A model made by code and never registered in the manager keeps its buffers until the finalizer: an `ArrowComponent` builds one per instance. See [the review](../audits/retrodoc-review-models.md).
- **Bad index ranges.** A mesh whose indices or sub-mesh ranges leave its buffers logs one error at load, with its name, and is never drawn; it keeps its place and material slots, and the other meshes of the model are drawn.
- **D7.** A malformed `material_asset_id` raises a `FormatException` that does not name the mesh or the key. See [the review](../audits/retrodoc-review-models.md).
- **D8.** The bounds of a glTF mesh always include the origin: a mesh entirely on the positive side of an axis has a `Min` of 0 on that axis. See [the review](../audits/retrodoc-review-models.md).
- **D9.** A glTF node that an animation targets and whose transform is a matrix without a translation-rotation-scale form makes the whole load fail. See [the review](../audits/retrodoc-review-models.md).
- **D10 (open question).** The skinned renderer uses only the alpha mode, the double-sided flag, the cut-off, the sampler filter and the unlit mark of a glTF material; the base colour factor is drawn for a material marked unlit only. A lit model with a red base colour factor and no texture is drawn white; the address modes of the sampler are drawn as clamp; the normal, occlusion, emissive and PBR maps are not drawn unless the component carries its own material. The preview in the editor has the same limits. Whether it is a limit or a defect is left to the author. See [the review](../audits/retrodoc-review-models.md).
- **D12.** `StaticModel.RefreshResolvedMaterials` marks the model as initialised without creating the buffers; a model refreshed before its first `Initialize` would never be drawn. The two callers in the repository initialise first. See [the review](../audits/retrodoc-review-models.md).
- **D13 (open question).** The shadows of skinned meshes may be drawn twice in a frame: once by a callback registered on the static renderer, and once by `Flush` of the skinned renderer. See [the review](../audits/retrodoc-review-models.md).
- **D15 (open question).** With several skins in one glTF file, the first inverse bind matrix of a joint is used for all skins. See [the review](../audits/retrodoc-review-models.md).
- **X4.** `ClearMaterialOverride` removes every override with the name or the number of the slot, while drawing and `SetMaterialOverride` take the name before the number (ADR-0541). See [the review](../audits/retrodoc-review-models.md).
- A sub-mesh component does not save its own `cast_shadows` and `receive_shadows`; they come from the parent `StaticModelComponent`. See [the review of the assets system](../audits/retrodoc-review-assets.md) (D6).
- The clips and the animation runtime of a skinned mesh are in [skinned-mesh-animation.md](skinned-mesh-animation.md); the root motion mode chosen for a `SkinnedMeshComponent` (`RootMotionMode`) is saved as `root_motion_mode` when it is not `Observe`; an absent key gives `Observe`, an unknown value is refused. The mode a `CharacterControllerRootMotionBridgeComponent` forces while the world runs, in the game or in the edited world, is in force but is never saved ([ADR-0524](../decisions/0524-the-file-keeps-what-the-author-chose.md)).
- A skinned mesh drawn by code with a material (`Material`, `PbrMaterial`, tint, opacity) loses that state when the world is saved: these properties are not serialized.
- A rigged model can be computed again from its source (the Content Browser command **Reimport**, [assets editor guide](../editor/assets-editor.md)). Clips keep their name and id, so what names them still finds them. A clip renamed in the 3D software is seen as one gone and one new, and a renamed bone the same way: a clip that animated it and is no longer in the source leaves the `.model`, its file stays.

## Performance

- `StaticMeshRendererComponent` sorts its items by `RenderItemOrder`. Each item is one draw call; there is no hardware instancing (ADR-0519). Skinned meshes are drawn one by one too: each has its own palette.
- The cost per frame is listed in D4 above. The renderers keep their queues between frames and clear them in `Flush`; an exception in `Flush` leaves the static queue uncleared.
- A skinned mesh is drawn in the colour pass, in the scene depth pass (its non-blend meshes) and in the shadow pass; `CastShadows` and `ReceiveShadows` are saved on the component.
- The dual quaternion palette is 256 `Vector4`; linear blend skinning uses 128 matrices. Both go through the same vertex declaration (`VertexPositionTextureNormalTangentWeights`).
- No measure was taken for this page.

## Common errors

- A `.model` that does not load: `ModelLoader` returns null and writes the exception to the log. The glTF file is missing, is not a valid glTF, has a required extension that is not supported, or has too many joints.
- A model appears magenta: the material was not found (`[Missing Material]`) and the mesh has no fallback texture.
- A model appears white or untextured when it should not: the skinned renderer ignores the base colour factor of the material (D10).
- A skinning mode of `DualQuaternion` has no effect: `SkinningModeSelectionResolver.ResolveEffective` falls back to `LinearBlend` when the model cannot use dual quaternion skinning.
- A skinned mesh without a component material draws with the default material of its renderer (white, anisotropic clamp sampling).
- A `material_slot_overrides` entry that no longer matches any slot (after a re-import that renamed the mesh) is kept and ignored; the editor lists it under the "Materials" category.

## Links

- [Architecture of the models system](../architecture/models.md)
- [The models editor guide](../editor/models-editor.md)
- [Skinned mesh animation](skinned-mesh-animation.md) and [the skeletal animation editor guide](../editor/skeletal-animation-editor.md)
- [Assets](assets.md) and [the assets editor guide](../editor/assets-editor.md)
- [Render pipeline](render-pipeline.md)
- [Materials workflow](materials-workflow.md)
- [Review of the models system](../audits/retrodoc-review-models.md)
- ADRs: [0037](../decisions/0037-counted-handles-replace-load-and-categories.md), [0111](../decisions/0111-a-skinned-mesh-may-carry-a-lit-pbr-material.md), [0123](../decisions/0123-a-static-model-asset-keeps-the-tangents-of-its-meshes.md), [0290](../decisions/0290-the-gltf-preview-draws-the-model-the-runtime-loads.md), [0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md), [0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md)
