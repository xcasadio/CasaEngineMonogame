# Skeletal animation architecture

> **Status:** Implemented
> **Verified against:** `de39d5746`; the declared attach points against `ee5e82177`; the layer times and the paused cross-fade against `93f59cb71` with the changes that fix them; the per-model skeleton and clips against `f66aefe72` with the change that adds them; the warnings for missing asset values against `dadaad7cc` with the change that adds them; the rig import next to files of the same name against `0a13dc7c7` + this change; the root motion against `7cd9413a5` with the change of ADR-0495; the root motion across the loop against `7dfed7f0d` with the change of ADR-0579; the events of the layers against `91dfda85c` with the change of ADR-0579; the start rotation of each clip and the order of the root motion and the events against `9b622ac57` + this change
> **Verification:** code, build, tests, demo
> **Summary:** How the skeletal animation runtime is built: the clip and pose types, the `AnimationController` and its three modes (state, graph, idle), the sampler, transitions and inertialization, layers, root motion, the conversion from assets to runtime objects, the `SkinnedMeshAnimationRuntime` that turns a pose into a skinning palette, and the order of one frame.
> **Code:** `CasaEngine/Framework/Animations/` (`AnimationController`, `AnimationState`, `AnimationClip`, `AnimationClipSampler`, `AnimationPoseBlender`, `SkeletonPoseLocal`, `SkeletonPoseModel`, `SkinnedMeshAnimationRuntime`, `InertializationMath`, `IkSolverTwoBone`, `IkSolverLookAt`, `FootLockController`, `RetargetProcessor`), `CasaEngine/Framework/Assets/Animations/` (`AnimationAssetDataConverter`, `AnimationClipAsset`, `SkeletonAsset`, `SkinnedMeshAsset`), `CasaEngine/Framework/Assets/Loaders/` (`AnimationClipLoader`, `SkeletonDefinitionLoader`, `RetargetProfileLoader`), `CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`

The usage of the system is in [the engine guide](../engine/skeletal-animation.md). This page describes how it works. It names no design intent that the code does not show; where the code shows how and not why, it says so.

## Solutions and projects

| Project | Solution | What it holds for this system |
|---|---|---|
| `CasaEngine` | `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln` | All the runtime types: `CasaEngine/Framework/Animations/` (55 files, no sub-folder), the 3D part of `CasaEngine/Framework/Assets/Animations/`, the three loaders, `SkinnedMeshComponent`, `SkinnedMesh`, `RiggedModel`, `SkinnedMeshRendererComponent` |
| `CasaEngine.EditorServices` | `CasaEngine.Editor.MonoGame.sln` | The import that writes `.model`, `.skeleton` and `.skeletonAnim` (`EditorAssetImportService`), the list of engine asset extensions that includes `.model`, `.skeleton`, `.skeletonAnim` and `.retargetProfile` (`AssetPreviewClassifier`), the writer of `.retargetProfile` files (`RetargetProfileAssetJsonWriter`, called by `EditorAssetWriterService.SaveAsset`) |
| `CasaEngine.Editor` | `CasaEngine.Editor.MonoGame.sln` | The clip document, `Controls/AnimationClipPreviewPanel.cs` (preview, events, their Inspector) and `Controls/AnimationClipTimelinePanel.cs`, and its route in `GameEditor.cs` |
| `CasaEngine.Demos` | `CasaEngine.MonoGame.sln` | `AnimationBlendDemo`, `AnimationIkDemo`, `SkeletalAnimationBlendingDemo`, `SkinnedMeshDemo`, `RigidCharacterDemo` |
| `CasaEngine.Tests` | none: the project is in neither solution; run it by its `.csproj` | `CasaEngine.Tests/Animation/`, namespace `CasaEngine.Tests.Animation` (38 files, which include the 2D animation tests) |

`CasaEngine.EditorServices`, `CasaEngine.Editor`, `CasaEngine.Demos` and `CasaEngine.Tests` each reference `CasaEngine.csproj`.

## Runtime and editor boundary

- The runtime owns everything that plays an animation, and the readers of the four asset types. It has the writers too: each `...AssetJsonSerializer` has a `Save`, and `AnimationAssetDataConverter` converts both ways (`CreateSkeletonAsset`, `CreateAnimationClipAsset`, `CreateSkeletonDefinition`, `CreateAnimationClip`).
- The editor side owns the production of assets from a source file: `EditorAssetImportService` reads the file into a `RiggedModel`, compresses each clip with `AnimationClipCompressor` (a runtime type that only the import calls) and writes the assets. The editor does not author the motion of a clip nor a skeleton; it edits the events of a clip and saves only them ([ADR-0557](../decisions/0557-the-events-of-a-skeletal-clip-are-edited-in-its-timeline.md)).
- The clip preview in `CasaEngine.Editor` builds a `SkinnedMeshComponent` and drives it with the runtime API. It adds no animation logic of its own, except the application of root motion to the preview entity (`AnimationClipPreviewPanel.Update`; the displacement is scaled and rotated by the character orientation, `GetRootMotionTranslation`). It plays the clip as a graph, which raises no clip event, so it finds the events its clip node crossed by itself (`FindLastCrossedEvent`).
- The runtime does not depend on editor types. The decision to keep sampling, blending and constraints in the runtime is visible in the project references; no document states a reason.

## Dependencies

```mermaid
flowchart LR
    subgraph Assets
        SK[".skeleton"] --> SD[SkeletonDefinition]
        AN[".skeletonAnim"] --> AC[AnimationClip]
        RP[".retargetProfile"] --> RPR[RetargetProfile]
        MD[".model"] --> SM[SkinnedMesh]
    end
    SM -->|Initialize| RM[RiggedModel]
    SM -->|clips and skeleton by id| AC
    SD --> AC
    SMC[SkinnedMeshComponent] --> SM
    SMC --> RT[SkinnedMeshAnimationRuntime]
    RT --> CT[AnimationController]
    CT --> SAMP[AnimationClipSampler]
    CT --> POSE[SkeletonPoseLocal]
    RT --> MP[SkeletonPoseModel]
    RT -->|SkinningPalette| REND[SkinnedMeshRendererComponent]
```

- Depends on: MonoGame math types (`Microsoft.Xna.Framework`), `CasaEngine.Core.Logging` and `ObjectBase` (assets), `AssetContentManager` (loaders), `Line3dRendererComponent` (`SkeletonDebugVisualizer`), and, at the S13 boundary, `RiggedModel`, `ISkinnedMeshPoseProvider`, `SkinnedMeshRendererComponent`, `VertexPositionTextureNormalTangentWeights` (morphs).
- Depended on by: `SkinnedMeshComponent` (the only owner of a runtime); `RiggedModel`, which builds a `SkeletonDefinition` and clips for a glTF file and keeps a second playback loop of its own (X3 of [the review](../audits/retrodoc-review-skeletal-animation.md)); the cutscene player (`CutsceneActionCoroutineFactory` calls `SkinnedMeshComponent.DriveAnimation`, ADR-0304); the character controller bridge, through `IRootMotionDeltaSource` (`CharacterControllerRootMotionBridgeComponent`); the editor preview ([editor guide](../editor/skeletal-animation-editor.md)); the demos.
- Method and limit: the callers were found with `rg` and by reading the types, not with CodeGraph or Serena. A caller `rg` did not find would be missing here.

## Responsibilities

| Type | Duty |
|---|---|
| `SkeletonDefinition`, `SkeletonJointDefinition` | The joints: parent-first order, one root, unique names, bind transform, inverse bind matrix, skin palette index, declared attach point (`IsSkeletonBone` is false for it and for a joint outside the palette, [ADR-0395](../decisions/0395-declared-attach-points-are-not-skeleton-bones.md)). Creates bind poses (`CreateLocalBindPose`) |
| `AnimationClip`, `JointAnimationTrack`, `Vector3AnimationTrack`, `QuaternionAnimationTrack`, `AnimationEventTrack` | The immutable animation data. A clip holds one optional `JointAnimationTrack` per joint index, a duration, a loop period and an optional event track; it may hold its skeleton through an asset handle (`HoldSkeleton`) |
| `AnimationClipSampler` | Writes the pose of a clip at a time into a `SkeletonPoseLocal` |
| `AnimationState` | One clip being played: time, speed, loop, paused flag, end reached |
| `AnimationController` | The playback state machine (see Lifecycles), the transitions, the layers, the graph, root motion and the events |
| `AnimationLayer`, `BoneMask` | A layer: a state, a mask, a weight and a blend mode |
| `IAnimationGraphNode`, `IAnimationGraphRuntimeNode` and the node classes | The graph: `Evaluate` writes a pose, `Advance` moves time |
| `AnimationPoseBlender` | Blends two poses (`Blend`: lerp, slerp, lerp) or N poses by weight (`BlendWeighted`) |
| `SkeletonPoseLocal`, `SkeletonPoseModel` | The pose per joint relative to its parent, and in model space. Both carry the dirty tracking described under Data flows |
| `SkinnedMeshAnimationRuntime` | One per component. Owns the controller and the model pose, runs the post-processing hook, builds the skinning palettes and the morph weights, relays the events |
| `IkSolverTwoBone`, `IkSolverLookAt`, `SimpleBoneConstraintSolver`, `FootLockController` | The constraints applied to the evaluated pose (static solvers, and a stateful controller for the foot lock) |
| `RetargetProfile`, `RetargetProcessor` | The mapping between two skeletons and the conversion of a clip |
| `AnimationAssetDataConverter`, `RetargetProfileAssetDataConverter`, the `...AssetJsonSerializer` classes | Asset data to runtime objects and back |
| `AnimationClipLoader`, `SkeletonDefinitionLoader`, `RetargetProfileLoader` | The asset loaders |
| `SkinnedMesh` | The `.model` asset at runtime: ids of the geometry, skeleton and clips, and their acquisition |
| `SkinnedMeshComponent` | The entity-facing API, the constraint lists, the foot lock attachment, the bounds refresh |

## Entry points

- Loading: `AssetLoaderRegistry` registers `SkeletonDefinitionLoader`, `AnimationClipLoader`, `RetargetProfileLoader` and `AssetLoader<SkinnedMesh>`.
- Entity side: `SkinnedMeshComponent.InitializeWithWorld` acquires the `SkinnedMesh` by `SkinnedMeshAssetId` and calls `SkinnedMesh.Initialize`; `EnsureAnimationRuntime` builds the runtime when the model, its skeleton or its clip count changes.
- Playback: `SkinnedMeshComponent.PlayAnimation`, `CrossFadeToAnimation`, `PlayAnimationGraph`, `SetAnimationLayer`, and the constraint setters.
- Per frame: `SkinnedMeshComponent.Update` calls `SkinnedMeshAnimationRuntime.Update`.
- Without an entity: the controller and the types below it can be used directly (`new AnimationController(skeleton)`; the tests do), and `RetargetProcessor.RetargetClip` is a static call.

## Lifecycles

### Skeleton, clip and model

1. `SkeletonDefinitionLoader` reads the JSON and returns `AnimationAssetDataConverter.CreateSkeletonDefinition`.
2. `AnimationClipLoader` reads the clip asset, refuses a missing `skeleton_asset_id`, acquires the skeleton by id (a counted handle, ADR-0037), converts the asset to an `AnimationClip` and gives the handle to the clip (`HoldSkeleton`). `AnimationClip.Dispose` gives it back. If the conversion throws, the handle is disposed at once.
3. `RetargetProfileLoader` does the same with two skeletons (`HoldSkeletons`).
4. `SkinnedMesh.Load` reads a `.model` through `SkinnedMeshAsset`. `Initialize` acquires the `RiggedModel` (geometry), then `ApplySeparatedAnimationAssets` acquires the skeleton and each clip (the default clip first, without duplicates) and checks them with `RiggedModel.CheckRuntimeAnimationAssets` (node count, joint names against the model nodes, skeleton instance of every clip). The `SkinnedMesh` keeps them as its own skeleton and clip list; the shared `RiggedModel` is not changed ([ADR-0492](../decisions/0492-each-model-has-its-own-skeleton-and-clips.md)).
5. `SkinnedMesh.Dispose` gives back the model, skeleton and clip handles.

### The runtime

`SkinnedMeshAnimationRuntime` is built in `SkinnedMeshComponent.EnsureAnimationRuntime`. Its constructor copies the clip list of the model, indexes the morph clips by name, creates the controller, the model pose and the two palettes, and refreshes the pose once. It subscribes to three controller events. `Dispose` unsubscribes and disposes the morph vertex buffers. The component rebuilds the runtime when `EnsureAnimationRuntime` sees another model, another skeleton instance or another clip or morph clip count, and releases it in `Detach`.

### The controller

`AnimationController` has three modes, set by what was last called:

- **State mode** (`Play`, `CrossFade`): `_currentState`, and `_targetState` while a transition runs.
- **Graph mode** (`PlayGraph`): `_graphRoot`, with `_graphPlaying` and `_graphTimeSeconds`. `Play` and `Stop` clear it (`ClearGraphPlayback`); `PlayGraph` clears the states.
- **Idle**: no state and no graph. `Update` resets the output pose to the bind pose and stops there.

Calls that set the output pose discontinuously (`Play`, `PlayGraph`, `Stop`, `Seek`) sample or evaluate once, reset the root motion tracking, clear the delta, and capture the pose history with a zero duration.

A transition (`CrossFade`) creates a target `AnimationState`, resets the transition clock and, for inertialization, captures the offsets at once (`BeginInertializedTransition`). When the transition is complete the target replaces the current state (promotion). A new `CrossFade` during a transition replaces the target and restarts the clock from the current state.

## Update and render order

One frame of an animated character:

```mermaid
sequenceDiagram
    participant C as SkinnedMeshComponent
    participant R as SkinnedMeshAnimationRuntime
    participant K as AnimationController
    participant P as PosePostProcessing
    C->>R: Update(elapsedTime)
    R->>K: Update(elapsedTime)
    Note over K: state mode: advance layers, advance state, sample, layers, root motion read, events, signals collected, root motion applied, history, layer events
    K-->>R: signals raised last (Finished, Looped)
    R->>R: ModelPose from OutputPose
    R->>P: foot lock, two-bone IK, look-at, bone rotation
    R->>R: ModelPose again, morph weights, skinning palettes, CurrentFrame
    C->>C: bounds marked if PoseVersion changed
    C->>C: Draw: AddMesh with the runtime as pose provider
```

`AnimationController.Update` in state mode:

1. Advance every layer state (`AnimationLayer.Update`).
2. `EvaluateStateTransition(elapsed, forced: false)`: advance the current state; with no target, sample it into `OutputPose`; with a target, advance it, add to the transition clock, then either `EvaluateInertializedTransition` or sample both clips, preserve the root velocity if asked, and blend with the eased weight.
3. `ApplyLayers`, then the move of the clips is read (`ReadStateRootMotion`, or the mix of both states in a transition), then `DispatchAnimationEvents` for the current state, then the collection of the finished and looped signals, then `UpdateRootMotionDelta` (which removes the root from the pose in `Apply` mode), then the promotion if the transition is complete.
4. `CaptureOutputPoseHistory`: the history keeps the sampled root, also when `Apply` has put the root of the output pose back to its bind transform, so an inertialized transition starts from the clip in both modes.
5. `DispatchLayerEvents`: the events each active layer crossed, by layer number. `AdvanceLayers` recorded the state and the two times of each layer before any handler ran (`AnimationLayer.EventState`), so a handler that changes a layer changes the next step, not this one ([ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)).
6. `RaisePendingSignals`: looped first (once per turn), then finished, then the finished signal of a promoted target.

In graph mode: advance the root node and the graph clock if `_graphPlaying`, advance every layer state, evaluate the graph, `ApplyLayers`, `UpdateRootMotionDelta`, `CaptureOutputPoseHistory`, and return. Two things the state path does are absent: the clips of the graph raise no event (D3) and no signal is collected. `DispatchLayerEvents` still runs after the history capture. The clip preview of the editor takes this path for every clip, and computes the last event crossed from the time of its clip node. `Advance` is the same two paths without the pause gate, layers included (`AnimationLayer.AdvanceForced`). `DriveCurrentState` applies the layers without advancing them.

`Pause` raises a controller flag that `Resume`, `Play`, `CrossFade`, `PlayGraph` and `Stop` lower. While it is raised, `Update` does not add to the transition clock `_crossFadeElapsedSeconds`, and keeps the last root offset of `PreserveRootTranslationVelocity`, so the pose does not move. The flag does not read `AnimationState.IsPlaying`, which is also false for a finished clip: a finished source clip does not stop a transition. `Advance` bypasses the pause and moves the clock.

Drawing: `SkinnedMeshComponent.Draw` calls `SkinnedMeshRendererComponent.AddMesh` with the runtime as `ISkinnedMeshPoseProvider`. The renderer reads `SkinningPalette` (or `DualQuaternionSkinningPalette` when `CanUseDualQuaternionSkinning`), `GetMeshNodeTransform` and `GetVertexBufferOverride` (the morph buffer). That code belongs to the models system.

What fixes this order: the call sequence in the three methods above. The order of the entity components inside a world update, and the position of the root motion bridge relative to the mesh component in that order, were not read here and are not stated.

Other paths that move the pose outside `Update`: `Play`, `CrossFade`, `PlayGraph`, `Stop`, `Seek`, `Pause`, `Resume` and `AdvanceAnimation` each call `RefreshEvaluatedPose`, so the model pose, constraints and palettes follow at once. `DriveAnimation` (cutscenes) plays the current state to a time chosen by the caller: it samples, applies layers, dispatches the events crossed, collects and raises the signals, and does nothing in graph mode or during a transition.

## Data flows

```mermaid
flowchart TD
    A[AnimationClip + time] -->|AnimationClipSampler.Sample| B[SkeletonPoseLocal]
    B -->|ApplyLayers: override or additive per BoneMask| B
    B -->|root motion: delta, then bind root if Apply| B
    B -->|ModelPose.UpdateFromLocalPose| C[SkeletonPoseModel]
    C -->|PosePostProcessing: foot lock, IK, look-at, rotation target| B
    B -->|UpdateFromLocalPose again| C
    C -->|inverse bind x model, per SkinPaletteIndex| D[SkinningPalette Matrix array]
    D -->|DualQuaternion.TryWriteSkinningPalette| E[DualQuaternionSkinningPalette]
    D --> F[SkinnedMeshRendererComponent shader parameters]
```

**Sampling.** `AnimationClipSampler.Sample(clip, time, destination, loop)`: the period is `LoopPeriodSeconds` when looping and `DurationSeconds` otherwise; the time is wrapped (loop) or clamped; for each joint, a joint without a track gets its bind transform, and each channel is sampled by a linear search for the pair of keys around the time. When looping and the time is past the last key (or before the first), the channel interpolates from the last key to the first over the rest of the period. `Step` channels return the lower key's value until the next key's time. Translation and scale use `Vector3.Lerp`, rotation uses `Quaternion.Slerp`.

**Blending.** `AnimationPoseBlender.Blend` is a per-joint lerp, slerp and lerp. `BlendWeighted` normalizes the weights by their sum (when the sum is not above `float.Epsilon` it copies the first pose, D7). The cross-fade, `LinearBlendAnimationNode` and `BlendSpace1DNode` use `Blend`; `WeightedBlendAnimationNode` and the triangle case of `BlendSpace2DNode` use `BlendWeighted` (C1 of the review).

**Dirty tracking.** `SkeletonPoseLocal` has a `Version` and a `DirtyStartIndex`. The sampler and the blender write through `SetTransformDirect` and call `MarkDirtyFrom`; the solvers write through `SetTransform`; both raise the version. `SkeletonPoseModel.UpdateFromLocalPose` returns at once when the version is the one it last read, and otherwise recomputes the matrices from the dirty start index, which is valid because a parent precedes its children. The sampler always marks from joint 0. At runtime the recomputation always starts at joint 0: `MarkDirtyFrom` only lowers `DirtyStartIndex`, and nothing outside the tests calls `ClearDirty`, so the index stays 0 after the first sampling and the partial update never applies. The result is correct, only the saving is lost. See [the review](../audits/retrodoc-review-skeletal-animation.md) (D27).

**Layers.** For each enabled layer with a state and a weight above 0, `ApplyLayers` samples the layer clip at its own state time into a scratch pose, then `ApplyLayerPose` writes into the output pose, joint by joint, with the weight `mask weight x layer weight`: override mode lerps and slerps towards the layer pose; additive mode adds the translation and scale difference between the layer pose and the reference pose and multiplies the rotation by the weighted rotation difference. The reference pose is the skeleton bind pose, created once and never rewritten. Layers are applied before the root motion measure, so a layer that moves the root changes the delta.

**Root motion.** The root joint is `RootJointIndex` (the skeleton root by default). `UpdateRootMotionDelta` compares the root local transform of `OutputPose` with the one of the previous step: the delta is the step of the character that shows the root at its bind transform, in the frame this character had at the previous step (`ComputeRootMotionDelta`, ADR-0495). Its rotation is `bind * inverse(previous) * current * inverse(bind)`; its translation is the difference of the two positions, turned from the model to the character, plus the part due to the turn about a root bound away from the origin. The two frames are the same when the playback starts (`_rootMotionStartRotation`, set by `Play`, `PlayGraph` and `Stop`, kept by `Seek`), so a clip that does not turn gives the plain difference. `ModelTranslation` is always that plain difference, in the frame of the model, for a component that does not turn. In `Apply` mode the root of the output pose is then set to its bind transform. The delta accumulates nothing: `ConsumeRootMotionDelta` returns it and sets it to identity, and the next step overwrites it, so a delta that is not consumed in a frame is lost.

In state mode the move is read from the clips, not from the output pose (`ReadStateRootMotion`, [ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)). `ComputeClipRootMotion` samples the root joint alone (`AnimationClipSampler.SampleJointClamped`, held at the last key) at the previous and current times; a looping step that leaves a turn composes the move to the end of the clip, the whole turns, and the move from its start. In a transition, `BlendRootMotion` mixes the moves of both states by `CrossFadeBlendWeight`. What is mixed is a `RootMotionStep` ([ADR-0618](../decisions/0618-the-sway-of-a-looping-clip-follows-the-blend-weight.md)): for a swaying clip (`IsSwaying`, decided once per clip) the move without the sway, and the sway before and after the step; for any other clip the move as it is. `ApplySway` then turns the character by the difference between the sway it was last given (`_appliedSway`) and that of the blend. `_appliedSway` is cleared when a playback starts or seeks and when the move is read from the pose. The clip of a state is read in the frame of the rotation its root has at time 0 (`ClipStartRotation`), the clip of a graph node in that of the time it had at `PlayGraph` or when it joined the graph (`HoldGraphClipFacing`, kept by the controller because a node can be shared); a transition read from the clips sets `_rootMotionStartRotation` to that of the target at the promotion, for later measures on the output pose. The move is read before the events, so a `CrossFade` from a handler does not change it; after `Play`, `PlayGraph`, `Stop` or `Seek` from a handler of the step, the delta is identity. The output pose is still used when a layer writes the root joint (an `Additive` layer whose clip has no root track does not). A graph gives its move through the internal `IAnimationGraphRootMotionNode`: `AnimationClipNode` reads its clip over the time played since `BeginRootMotionStep`, and the blend nodes mix their inputs; a node without it sends the whole graph back to the output pose.

**Inertialization.** At the start of an `Inertialize` transition the controller samples the target clip at 0 and, for each joint, takes the offset between the previous output pose and that sample (translation clamped per axis by `InertializeMaxTranslationOffset`; rotation as one signed angle around a fixed axis, shortest path), and the velocity estimated from the two last output poses and the last frame duration (`_previousOutputPose`, `_prePreviousOutputPose`, `_lastFrameDeltaSeconds`). `InertializationMath.ComputeEffectiveDuration` shortens the decay if the offset closes faster than the requested duration, and `ComputeCoefficients` gives the quintic coefficients (zero start acceleration, zero end value, speed and acceleration). Each frame the target clip is sampled and the decayed offsets are added; scale is not decayed. The transition ends when the linear weight reaches 1; the easing mode is not used by this transition. The source state keeps advancing and dispatching its events during the transition even though its pose is not used. The comment of `InertializationMath` names David Bollo, GDC 2018.

**Skinning palette.** `UpdateSkinningPalette` writes, for each joint with `SkinPaletteIndex >= 0`, `ModelPose.GetSkinningTransform(joint)` (inverse bind times model matrix) into `SkinningPalette[index]`. It raises `PoseVersion` when a matrix changed, and fills the dual quaternion palette when `DualQuaternion.TryWriteSkinningPalette` accepts the matrices (`CanUseDualQuaternionSkinning`). It throws `InvalidOperationException` if a palette index is outside the array.

**Morph weights.** `UpdateMorphWeights` resets the per-mesh weights to their defaults, then, in state mode, samples the morph clip with the same name as the playing clip, and blends source and target weights linearly by the cross-fade weight during a transition. In graph mode, and with no state, the weights stay at their defaults (D10). The deformation itself is in `MorphVertexApplicator` and `GetVertexBufferOverride`: see [animation-deformer-support-policy.md](../engine/animation-deformer-support-policy.md).

**Retargeting.** `RetargetProcessor.RetargetClip` builds one joint track per mapping that has a source track: translation deltas against the source bind pose are converted between the axis bases and scaled, rotation deltas are re-expressed on the target bind rotation (axis conversion on the root only, D21), scale deltas are added to the target bind scale; the clip keeps duration, events and loop period.

## Memory and ownership

- `SkinnedMeshComponent` owns one `SkinnedMeshAnimationRuntime` and its subscriptions; `SkinnedMeshAnimationRuntime` owns its controller, `ModelPose`, palettes and the `DynamicVertexBuffer` of each morphed mesh (disposed in `Dispose`).
- `AnimationController` allocates at construction its pose buffers (source, target, transition, layer, reference, the two history poses) and one `JointInertializationState` per joint. Graph nodes allocate their scratch poses at construction.
- Per play call it allocates a new `AnimationState` (`Play`, `CrossFade`, `AnimationLayer.Configure`). `Update` allocates nothing in the code read.
- Shared assets are held through counted handles (ADR-0037): `SkinnedMesh` holds the model, skeleton and clips; an `AnimationClip` holds its skeleton; a `RetargetProfile` holds both skeletons. Handles are given back by `Dispose` of the holder.
- `AnimationCrossFadeSettings.Default` is one shared static instance: it is the controller's setting while no transition runs and the setting of a `CrossFade` call without settings.
- The `AnimationClip` objects of a model are shared between every component that uses it; a clip is immutable after construction, apart from the skeleton hold.

## Threading

No threading found: `rg` finds no `Task`, `Thread`, `lock`, `Interlocked` or `Parallel` in `CasaEngine/Framework/Animations/`, `CasaEngine/Framework/Assets/Animations/` or `AnimationClipLoader`. Which thread calls `Update` and `Draw` was not read here. The static solvers keep no state; `FootLockController`, `AnimationController` and the runtime do, and nothing guards it.

## Events

| Event | Declared on | Raised from | Subscribers found |
|---|---|---|---|
| `AnimationEventTriggered` | `AnimationController`, relayed by `SkinnedMeshAnimationRuntime` and `SkinnedMeshComponent` | `DispatchAnimationEvents`, for the current state and then for the layers | The runtime; the component; the demos |
| `AnimationFinished`, `AnimationLooped` | same three types | `RaisePendingSignals`, last in `Update` and `Advance` | The runtime and the component; the component raises them only when `RaisesGameplayNotifications` is true |
| `PosePostProcessing` | `SkinnedMeshAnimationRuntime` (and `RiggedModel`, for its own loop) | `RefreshEvaluatedPose`, between two model pose updates | `SkinnedMeshComponent.OnAnimationRuntimePosePostProcessing`, the only subscriber found |

- The component subscribes to the runtime in `EnsureAnimationRuntime` and unsubscribes in `ReleaseAnimationRuntime`. The runtime subscribes to the controller in its constructor and unsubscribes in `Dispose`.
- A handler may stop or replace the state: the controller re-reads `_currentState` after dispatching events and skips the signals and the promotion for a replaced state.
- The component relays `AnimationEventTriggered` without testing the execution policy, while it filters the two signals (D25 of [the review](../audits/retrodoc-review-skeletal-animation.md)).
- The crossing test is `start < time <= end`, so the events at time 0 are dispatched apart: at the first advance of a state (`AnimationState.StartEventsPending`, cleared by an advance or a `Seek`) and at each turn ([ADR-0617](../decisions/0617-an-event-at-time-zero-fires.md)).

## Serialization

JSON, with Newtonsoft `JObject`, snake_case keys, read by the `...AssetJsonSerializer.Load` methods and written by their `Save`. The key lists are in [the engine guide](../engine/skeletal-animation.md#configuration). Notes on how the code reads them:

- `.skeletonAnim` writes `loop_period_seconds` only when above 0, and a channel's interpolation key only for `Step`. The converter writes the loop period only when it is above the duration.
- Vectors, quaternions, bone transforms and matrices are read by `AnimationAuthoringJsonSerialization` (`LoadBoneTransform`, `LoadMatrix`; vectors by `GetVector3`): in the sample files a vector is an object with `x`, `y`, `z`, a bone transform has `translation`, `rotation` and `scale`, and a matrix has `m11` to `m44`. That helper was not read in full.
- No version field is read in any of the four asset types, and `.model` accepts `rigged_model_asset_id` as an older name of `geometry_asset_id`. No migration step exists in the code read.
- The events of a clip share `AnimationEventAssetJsonSerializer` with the 2D animation data (S16): it also reads `sprite_asset_id` and `target_part_id`, which the 3D conversion drops.
- A missing field takes its default and a keyframe without `value` is ignored; each reader logs one warning per file (`AnimationAssetWarnings`).

## Asset pipeline

1. Import: `EditorAssetImportService.ImportFile` reads a glTF file (other formats are converted to glTF first, `AssimpToGltfConverter`; one reader for the game and the editor, ADR-0298) into a `RiggedModel`, then writes `<name>.skeleton`, one `<name>_<clip>.skeletonAnim` per clip, compressed by `AnimationClipCompressor` with `AnimationClipCompressionSettings.Default`, and the `.model` that lists their ids. A file of another content is never rewritten: the new one takes the next free name, so a `.model` the author gave events to (ADR-0445) stays; identical files of the same model are reused. Each file is registered in the asset catalog (`EnsureAssetInfo`). The compressor reduces the keys of each track within a tolerance (0.001 for translation and scale, 0.25 degrees for rotation, by default); a track whose keys all match keeps one key, and a track left with one key that equals the bind value is dropped, so that joint takes its bind transform.
2. Load: the registry loaders above, through `AssetContentManager.Acquire`.
3. Cache and lifetime: counted handles (ADR-0037); the asset manager and its cache belong to the assets system, see [assets.md](assets.md).
4. Direct load: a demo may load a `.glb` into a `RiggedModel` and call `OverrideRuntimeAnimationAssets` with clips it built (`AnimationBlendDemo.CreateRiggedModel` rebinds the clips of three files onto one skeleton).

## Errors

- Constructors and calls validate and throw for programming errors: a clip of another skeleton, a different skeleton between graph inputs, unsorted keys, a loop period shorter than the duration, an invalid settings value. `ValidateClip` does not test for null (D16).
- Loaders catch every exception, log it with the file name (`Logs.WriteException`) and return null. The converter throws on an unknown joint name, which fails the whole clip.
- Missing or unknown values take their default, with one warning per file naming the file and the fields; a keyframe without `value` is ignored. An unknown interpolation name has its own warning.
- `UpdateSkinningPalette` throws if a skin palette index is outside the palette; it runs every frame.
- `Update` itself does not log. Retargeting a clip with two mappings to one target joint throws late, in the `AnimationClip` constructor (D14).

## Extension points

- A graph node: implement `IAnimationGraphNode` (`Evaluate`), and `IAnimationGraphRuntimeNode` (`Advance`) if it has time. The controller and the composite nodes test `is IAnimationGraphRuntimeNode`.
- A constraint: subscribe to `SkinnedMeshAnimationRuntime.PosePostProcessing` and edit the local pose. The component's three constraint lists are the built-in subscriber.
- Foot contacts: the `FootLockContactsProvider` delegate.
- A source of root motion for a consumer: `IRootMotionDeltaSource`.
- A new transition mode or easing: add an enum value and a branch in `AnimationController.EvaluateStateTransition` or `AnimationTransitionEasing.Evaluate`. No registry exists.
- A new asset type: a loader implementing `IAssetLoader`, registered in `AssetLoaderRegistry`.

## Performance constraints

AGENTS.md section 9.3 names `Update`, animation update and `Draw` as hot paths. What the code does:

- The controller, sampler, blender and layer code use `for` loops and preallocated poses; none of the files read uses LINQ or string formatting in `Update`. `Dictionary.Values` is enumerated with `foreach` in the morph code (a struct enumerator).
- Key search is linear per channel and per sample (D17); a transition with root velocity preservation samples the source clip a second time into `_transitionPose` and reads only the root.
- `BlendSpace2DNode` searches all triples of samples at each evaluation (D8).
- `FinalizeMorphWeights` marks a morphed mesh dirty at every refresh, so its vertices are deformed and uploaded every frame (D18). The palette is recomputed every frame and the dual quaternion palette even when no matrix changed (D18).
- `SkinnedMeshComponent` constraint solving uses `stackalloc` spans for the foot lock.
- `SkinnedMeshAnimationRuntime.CurrentFrame` and `CurrentAnimationFrameTime` are computed on every refresh; the review found no reader of `CurrentFrame` outside the class (D11).

## Patterns in use

- **Preallocated buffers and a history ring of two poses** in `AnimationController` (`CaptureOutputPoseHistory`).
- **Dirty versioning** between `SkeletonPoseLocal` and `SkeletonPoseModel`.
- **Composite graph** of `IAnimationGraphNode` (`LinearBlendAnimationNode`, `BlendSpace1DNode`, `BlendSpace2DNode`, `WeightedBlendAnimationNode` take other nodes).
- **Asset and runtime pairs with converters**: `SkeletonAsset` and `SkeletonDefinition`, `AnimationClipAsset` and `AnimationClip`, `RetargetProfileAsset` and `RetargetProfile` (`AnimationAssetDataConverter`, `RetargetProfileAssetDataConverter`). The pairs are deliberate (review, answers 10 to 12).
- **Counted handle held by the dependent** (`HoldSkeleton`, `HoldSkeletons`, `SkinnedMesh`).
- **Deferred signals**: the finished and looped signals are collected during the step and raised after it (`RaisePendingSignals`).
- **Static solvers** for IK, look-at and bone rotation.

Duplicates, as listed by [the review](../audits/retrodoc-review-skeletal-animation.md):

- X1: the two IK solvers carry copies of the same rotation helpers, and six functions normalize a quaternion or return identity.
- X2: wrapping a time into a cycle and blending between two keys are written seven times, with two divergences on the cycle length (the morph sampler and the editor preview use the duration, the others the loop period).
- X3: `SkinnedMeshAnimationRuntime.Update` and `RefreshEvaluatedPose` are copied in `RiggedModel.Update`, which also keeps an older frame-by-frame path.
- X4: root motion application is written three times, in the editor preview, in `AnimationBlendDemo` and in `CharacterControllerRootMotionBridgeComponent`, with the same rule since ADR-0495: the translation is turned by the orientation, then the rotation is composed with it; without `ApplyRotation`, the bridge turns `ModelTranslation` instead and composes nothing.
- X5: `LinearBlendAnimationNode` with more than two inputs repeats `BlendSpace1DNode` on positions 0 to N-1.
- X6: the hip, knee, ankle chain check exists in `FootLockFoot.Validate` and `IkSolverTwoBone.ValidateConstraint`.
- C1: two pose blends, `Blend` (slerp) and `BlendWeighted` (normalized sum). C2: two models of clip time, `AnimationState` and `AnimationClipNode`; the second is what D1 and D3 come from.

## Related ADRs

- [ADR-0221](../decisions/0221-backfill-modern-animation-system.md): the decisions of the plan that built this runtime (backfilled, status Proposed).
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles for the assets.
- [ADR-0158](../decisions/0158-an-animation-track-can-hold-its-values-between-keyframes.md): step tracks.
- [ADR-0159](../decisions/0159-a-skinned-mesh-chooses-looping-keeps-its-speed-and-signals-the-end-of-an-animation.md): looping choice, kept speed, finished and looped signals.
- [ADR-0026](../decisions/0026-animation-deformer-support-policy-and-motion-matching-rd.md): deformer policy and motion matching as research.
- [ADR-0291](../decisions/0291-the-gltf-reader-names-the-nodes-that-have-no-name.md): glTF nodes without a name become joints named `node-<index>`.
- [ADR-0298](../decisions/0298-one-gltf-reader-for-the-game-and-the-editor.md): one glTF reader.
- [ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md): `DriveAnimation`.
- [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) and [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md): the editor preview of a clip.
