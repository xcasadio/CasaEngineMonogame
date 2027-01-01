# Skeletal animation

> **Status:** Implemented
> **Verified against:** `de39d5746`; the declared attach points against `ee5e82177`; the layer times and the paused cross-fade against `93f59cb71` with the changes that fix them; the per-model skeleton and clips against `f66aefe72` with the change that adds them; the warnings for missing asset values against `dadaad7cc` with the change that adds them; the warning for a clip that does not open (D23) against `b16bd4010` + this change; the root motion across the loop against `7dfed7f0d` + this change; the root motion at a fade or a playback change from an event against `9b622ac57` + this change; the events of a backward playback against `8c7c146a6` + this change; the events at 0 s against `505189ad7` + this change
> **Verification:** code, build, tests, demo
> **Summary:** How a game plays skeletal animation on a `SkinnedMeshComponent`: the `.skeleton`, `.skeletonAnim` and `.model` assets, playing a clip, cross-fades and inertialization, layers, blend graphs, clip events, root motion, IK, foot lock and retargeting, with the limits of each.
> **Code:** `CasaEngine/Framework/Animations/` (`AnimationController`, `AnimationClip`, `AnimationClipSampler`, `AnimationState`, `AnimationLayer`, `BoneMask`, `AnimationCrossFadeSettings`, `AnimationClipNode`, `LinearBlendAnimationNode`, `BlendSpace1DNode`, `BlendSpace2DNode`, `WeightedBlendAnimationNode`, `RootMotionDelta`, `IkSolverTwoBone`, `IkSolverLookAt`, `FootLockController`, `RetargetProcessor`, `SkinnedMeshAnimationRuntime`), `CasaEngine/Framework/Assets/Animations/` (`SkeletonAsset`, `AnimationClipAsset`, `SkinnedMeshAsset`, `RetargetProfileAsset`), `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`

## Objective

A skinned character is a mesh whose vertices follow the joints of a skeleton. This guide covers the part that moves the joints: where the animation data comes from, what a game calls to play it, and what the engine does with it each frame. It is written for someone who makes a game with CasaEngine.

Not covered here, and linked instead:

- How the mesh is drawn (vertex colour, tint, blend modes, bounds), step interpolation and playback control of the component: [skinned-mesh-animation.md](skinned-mesh-animation.md).
- Morph targets: [animation-deformer-support-policy.md](animation-deformer-support-policy.md).
- 2D sprite animation: [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md).
- The bridge that feeds a character controller from the animation: [character-motion.md](character-motion.md).
- How the runtime is built: [../architecture/skeletal-animation.md](../architecture/skeletal-animation.md).

No OpenSpec spec covers skeletal animation: `openspec/specs/` holds none for it.

## Concepts

- **Skeleton** (`SkeletonDefinition`): the joints, in an order where a parent comes before its children, with one root, unique names, a local bind transform, an inverse bind matrix and a skin palette index per joint. A joint is found by name (`TryGetJointIndex`).
- **Clip** (`AnimationClip`): a name, the skeleton it targets, one optional track per joint (translation, rotation and scale keyframes, times in seconds), a duration, a loop period and an optional track of named events. A joint without a track keeps its bind transform. A clip belongs to one skeleton instance: the controller refuses a clip of another instance.
- **Pose**: `SkeletonPoseLocal` holds one transform per joint relative to its parent. `SkeletonPoseModel` holds the matrices in model space, and the skinning matrix of a joint is its inverse bind matrix times its model matrix.
- **Controller** (`AnimationController`): holds the current state (a clip, a time, a speed, a loop flag), an optional target state during a transition, the layers and an optional graph. It is not an entity component: a game reaches it through `SkinnedMeshComponent`, whose animation runtime (`SkinnedMeshAnimationRuntime`) owns one.
- **Graph**: a tree of nodes that each write a pose: `AnimationClipNode` plays a clip, the other nodes blend their inputs. A graph replaces the current state while it plays.
- **Time** is in seconds everywhere. A state accumulates `elapsed * Speed`; a negative speed plays backward.

### Loop period

> **PSX imitation:** the loop period is there for PSX clips whose last keyframe is a distinct frame (18 PSX frames keyed 0..17/30 s, per [animation-clip-loop-period.md](animation-clip-loop-period.md)): it adapts the engine to that data and does not reproduce hardware. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S14.

`AnimationClip.LoopPeriodSeconds` is the length of one looped cycle. It equals the duration unless the clip says otherwise (`loop_period_seconds` in the file, or `WithLoopPeriod`). The rules are in [animation-clip-loop-period.md](animation-clip-loop-period.md).

## Features

- Assets: `.skeleton`, `.skeletonAnim`, `.model` and `.retargetProfile`, loaded through the asset manager (see Configuration).
- Playback by index or by name, looping or not, with a speed, pause, resume, seek, stop and single-step (`AdvanceAnimation`), on `SkinnedMeshComponent`.
- Cross-fade between two clips over a duration, with an easing (`Linear`, `SmoothStep`, `EaseOutCubic`) and an option that keeps the source root velocity (`PreserveRootTranslationVelocity`).
- Inertialization as an alternative transition (`AnimationTransitionMode.Inertialize`): the target clip plays unmodified and the pose jump at the start of the transition decays to zero.
- Layers, each with a clip, a `BoneMask`, a weight and a mode (`Override` or `Additive`).
- Blend graphs: `AnimationClipNode`, `LinearBlendAnimationNode` (two or more inputs), `BlendSpace1DNode`, `BlendSpace2DNode` and `WeightedBlendAnimationNode`.
- Clip events (`AnimationEventTrack`), and the `AnimationFinished` and `AnimationLooped` signals of the current state.
- Root motion: the per-step displacement of the root joint, observed or removed from the pose.
- Constraints solved after the animation: two-bone IK (`TwoBoneIkConstraint`), look-at (`LookAtConstraint`) and a local rotation target (`BoneRotationConstraint`).
- Foot lock, built on the two-bone IK.
- Retargeting of a clip from one skeleton to another, as library calls (`RetargetProcessor`).
- Skeleton debug drawing (`SkeletonDebugVisualizer`).
- Import-time clip compression (`AnimationClipCompressor`), used by the editor import.
- Not present: motion matching. See [animation-motion-matching.md](animation-motion-matching.md), a design document.

### Foot lock

> **PSX imitation:** the default `LockVertical = false` of the foot lock is set for locomotion clips of PlayStation-era games, whose feet bob a few units during a stance (comments of `FootLockController` and `FootLockSettings`): it adapts the engine to that data and does not reproduce hardware. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S14.

`FootLockController` pins the ankle of a stance foot to the world position it had when its contact started, through the two-bone IK, with a blend in and a blend out. Details, settings and limits: [animation-foot-lock.md](animation-foot-lock.md).

## Prerequisites

- A skinned model. The editor import writes it as a `.model` file that names a geometry asset, a `.skeleton` asset and one `.skeletonAnim` asset per clip (`EditorAssetImportService`, which compresses each clip with `AnimationClipCompressor` at the default tolerances). `Projects/SkinnedAnimationSample/Models/` holds such a set for a soldier. A game can also load a glTF file straight into a `RiggedModel`, as the demos do (`CasaEngine.Demos/Demos/AnimationBlendDemo.cs`, `CreateRiggedModel`).
- The game component `SkinnedMeshRendererComponent` must exist: `SkinnedMeshComponent.Draw` adds nothing to the frame when `GetGameComponent<SkinnedMeshRendererComponent>()` returned null at `InitializeWithWorld`. This guide does not cover that component.
- The skeleton of the clips and the skeleton of the model must be the same instance. `RiggedModel.OverrideRuntimeAnimationAssets` checks the joint count and names against the model and the instance of every clip, and throws `InvalidOperationException` otherwise. A `.model` with its own separated clips goes through the same check and keeps them in its `SkinnedMesh`, without changing the shared `RiggedModel` ([ADR-0492](../decisions/0492-each-model-has-its-own-skeleton-and-clips.md)).

## Configuration

All four asset types are JSON with snake_case keys, read by `AnimationAssetDataConverter` and the serializers of `CasaEngine/Framework/Assets/Animations/`.

`.model` (`SkinnedMeshAsset`), the file of `Projects/SkinnedAnimationSample/Models/Soldier.model`:

```json
{
  "id": "9c8d225a-99d2-4102-9fd2-b4e73ecba8cf",
  "name": "Soldier",
  "skeleton_asset_id": "60695565-8ccf-4e25-b7fc-8fc4c1a8c4ba",
  "geometry_asset_id": "eb9e781c-76b4-434c-9ee2-b0d46900e7e1",
  "default_animation_clip_asset_id": "b9da5c5a-cfbd-41fb-a001-3aeccdaa6698",
  "animation_clip_asset_ids": [ "b9da5c5a-cfbd-41fb-a001-3aeccdaa6698", "..." ]
}
```

The reader also accepts `rigged_model_asset_id` in place of `geometry_asset_id`. The clips listed here are loaded in order, the default clip first, without duplicates; the component's `PlayAnimation(index)` indexes this list.

| Asset | Keys read |
|---|---|
| `.skeleton` | `joints[]`: `name`, `parent_index` (-1 for the root), `local_bind_transform`, `inverse_bind_matrix`, `skin_palette_index`, `attach_point` (optional boolean, written only when true: a joint of the skin declared an attach point, [ADR-0395](../decisions/0395-declared-attach-points-are-not-skeleton-bones.md)) |
| `.skeletonAnim` | `skeleton_asset_id`, `duration_seconds`, `loop_period_seconds` (optional, 0 or absent means the duration), `joint_tracks[]` (`joint_name`, `translation_keyframes`, `rotation_keyframes`, `scale_keyframes`, each key `time_seconds` and `value`; optional `translation_interpolation`, `rotation_interpolation`, `scale_interpolation`), `events[]` (`time_seconds`, `event_name`) |
| `.retargetProfile` | `source_skeleton_asset_id`, `target_skeleton_asset_id`, `reference_pose_mode`, `source_forward_axis`, `source_up_axis`, `target_forward_axis`, `target_up_axis`, `root_translation_scale`, `joint_mappings[]` (`source_joint_name`, `target_joint_name`, `translation_scale`) |

- The interpolation keys are written only for a step channel; see [skinned-mesh-animation.md](skinned-mesh-animation.md#step-interpolation).
- The retarget axes are `PositiveX` to `NegativeZ` by name (`RetargetAxis`); the reference pose mode has one value, `BindPose`.
- The extensions are the constants `Skeleton`, `SkeletonAnimation`, `RetargetProfile` and `Model` of `Constants.FileNameExtensions`.
- The loaders are registered in `AssetLoaderRegistry`: `SkeletonDefinitionLoader`, `AnimationClipLoader` and `RetargetProfileLoader` for the first three; `SkinnedMesh`, the runtime type of a `.model`, is registered with the generic `AssetLoader<SkinnedMesh>`.

On the entity, `SkinnedMeshComponent` reads `skinned_mesh_id` (the `.model` id), `skinning_mode_selection` and `root_motion_mode` (absent: `Observe`). In the world file of the sample only `skinned_mesh_id` is present. The playback speed is not read from the world file: set it from code.

## Required components

- `SkinnedMeshComponent` (a `PrimitiveComponent`, so a scene component: the root of an entity, or a child of another scene component). It owns the animation runtime and is the object a game calls. Set `SkinnedMesh` by code, or give `SkinnedMeshAssetId`: `InitializeWithWorld` acquires it, or the setter does at once when the component is already in a world ([ADR-0533](../decisions/0533-a-model-chosen-in-a-world-is-loaded-at-once.md)).
- `SkinnedMeshRendererComponent`, a game component, to draw (see Prerequisites).
- Optionally the character controller bridges for root motion and animation selection: [character-motion.md](character-motion.md).

## Visible lifecycle

1. `InitializeWithWorld` acquires the `.model` by id, initializes it (it loads the skeleton and the clips by id) and builds the animation runtime. The pose is the bind pose until a clip plays.
2. `PlayAnimation`, `CrossFadeToAnimation` or `PlayAnimationGraph` start the animation. Each of them also re-evaluates the pose at once.
3. Each frame `SkinnedMeshComponent.Update(elapsedTime)` advances the animation by `elapsedTime`, solves the constraints and refreshes the skinning palette. Events and signals are raised during this call, the signals last.
4. `Draw` hands the pose to the renderer.
5. `Detach` gives back the model handle and disposes the runtime.

The order inside a frame is in [the architecture document](../architecture/skeletal-animation.md#update-and-render-order).

## C# usage

Namespaces: `CasaEngine.Framework.Animations`, `CasaEngine.Framework.Scene.Entities.Components`, `CasaEngine.Framework.Rendering.Models`.

Create a character and play a clip (from `CasaEngine.Demos/Demos/AnimationIkDemo.cs`, `Initialize`):

```csharp
var entity = new Entity { Name = "Animation IK Character" };
var skinnedMeshComponent = new SkinnedMeshComponent();
entity.RootComponent = skinnedMeshComponent;

var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>("SkinnedMesh\\kid_idle.model");
skinnedMesh.Initialize(game.AssetContentManager);
skinnedMeshComponent.SkinnedMesh = skinnedMesh;

if (skinnedMeshComponent.AnimationClips.Count > 0)
{
    skinnedMeshComponent.PlayAnimation(0);
}
```

Playback speed, looping, the finished and looped signals, and `CurrentAnimationIndex` are shown in [skinned-mesh-animation.md](skinned-mesh-animation.md#playback-control).

Cross-fade or inertialization (adapted from `CasaEngine.Demos/Demos/SkinnedMeshDemo.cs`, which switches the mode at each transition):

```csharp
var transitionSettings = new AnimationCrossFadeSettings
{
    TransitionMode = AnimationTransitionMode.Inertialize,   // or CrossFade, the default
};
skinnedMeshComponent.CrossFadeToAnimation(nextAnimationIndex, 0.35f, transitionSettings);   // 0.35 s
```

`AnimationCrossFadeSettings` also has `EasingMode`, `PreserveRootTranslationVelocity`, `RootTranslationVelocityWeight` (0 to 1) and `InertializeMaxTranslationOffset` (default 1000, per axis). A cross-fade with a duration of 0 or less, or with no current state, is a plain `Play`.

Blend graph (from `AnimationBlendDemo.CreateBlendGraphs`, `ApplyDemoMode` and `UpdateOneDimensionalBlend`):

```csharp
var blendSpace1D = new BlendSpace1DNode(
    new[]
    {
        new BlendSpace1DSample(0f, new AnimationClipNode(clips[0])),
        new BlendSpace1DSample(1f, new AnimationClipNode(clips[1])),
        new BlendSpace1DSample(2f, new AnimationClipNode(clips[2])),
    });
skinnedMeshComponent.PlayAnimationGraph(blendSpace1D);

// each frame, from the gameplay value:
blendSpace1D.Parameter = parameter;
```

The nodes are updated by the controller; the game only sets their parameter or weights. All inputs of a node must target the same skeleton instance (`ArgumentException` otherwise). `BlendSpace1DNode` takes samples by position and clamps outside the first and last. `BlendSpace2DNode` blends the three samples of the triangle that contains the parameter, then falls back to the nearest segment outside the samples. `WeightedBlendAnimationNode` normalizes its weights by their sum.

Layer (from `AnimationBlendDemo.ApplyDemoMode`, additive page):

```csharp
skinnedMeshComponent.SetAnimationLayer(
    AdditiveLayerIndex, additiveBreathingClip, upperBodyMask, additiveLayerWeight,
    AnimationLayerBlendMode.Additive, loop: true);
```

A `BoneMask` gives a weight from 0 to 1 per joint (`SetWeight`, `SetWeightRecursive`); without a mask the layer covers the whole body. An additive layer adds the difference between the layer clip and the bind pose to the base pose. A layer is applied on top of the pose of the current state or of the graph, and its clip advances with the elapsed time in both cases, `AdvanceAnimation` included. `ClearAnimationLayer` removes it and `SetAnimationLayerWeight` changes its weight.

Clip events (from `AnimationBlendDemo`, `Initialize` and `OnAnimationEventTriggered`):

```csharp
skinnedMeshComponent.AnimationEventTriggered += eventKeyframe =>
    Console.WriteLine(eventKeyframe.EventName);   // the demo shows the name in its HUD
```

The snippet is adapted: the demo calls its own handler. An event fires when playback time crosses its `time_seconds` (the interval is open at the start and closed at the end), once per turn of a loop. A cross-fade target does not fire events before it is promoted. The clip of a layer raises its events and plays its sounds too, after the ones of the current state and by layer number; a layer that is paused or has a weight of 0 raises none ([ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)). A layer sound can double a sound of the body clip: the content decides. Playing backward (negative speed), the same events fire when the time goes back across them, in the reverse order, once per turn of a loop; the time a playback starts at, or is moved to by `Seek`, is not crossed. An event at 0 s is the exception ([ADR-0617](../decisions/0617-an-event-at-time-zero-fires.md)): it fires when the clip starts playing forward (the first update that moves it) and at each turn, and backward each time the playback reaches the start. At a turn, forward, the events at the duration fire first, then those at 0 s. A clip that starts muted in a layer, or as the target of a cross-fade, does not raise it afterwards.

Root motion (from `AnimationBlendDemo.ConsumeRootMotionForShowcase`):

```csharp
skinnedMeshComponent.RootMotionMode = RootMotionMode.Apply;
// each frame:
var rootMotionDelta = skinnedMeshComponent.ConsumeRootMotionDelta();
var orientation = skinnedMeshComponent.LocalOrientation;
skinnedMeshComponent.LocalPosition += Vector3.Transform(rootMotionDelta.Translation * CharacterScale, orientation);
skinnedMeshComponent.LocalOrientation = Quaternion.Normalize(orientation * rootMotionDelta.Rotation);
```

In `Observe` mode (the default) the root joint stays in the pose and the delta is only reported. In `Apply` mode the root joint of the output pose is reset to its bind transform after the delta is measured, so the entity moves by the delta and the mesh does not move twice. The delta is given in the frame the character had at the previous step: rotate its translation by the entity orientation, then compose its rotation with that orientation, in this order, as the snippet does. Within one turn of a clip, the character then has the posture and the path the clip shows in `Observe` mode, whatever the bind rotation of the root joint ([ADR-0495](../decisions/0495-a-root-motion-delta-is-given-in-the-frame-of-the-character.md)). A looping clip keeps going: each turn adds the same move, whatever the update rate, and during a fade each clip gives its own move, mixed by the fade weight. A clip played by a state takes the rotation its root starts with as facing forward, a clip node the rotation at the time it has at `PlayAnimationGraph` or when it joins the graph, so after a fade a clip moves the character as when it is played; the difference of posture between two clips does not turn the character ([ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)). The sway of a looping clip (a root that comes back to the rotation it starts with, within 1 degree, and stays less than 90 degrees away from it) is blended like the pose, so any number of blends leaves the character facing where it faced; a clip that really turns keeps what it turned ([ADR-0618](../decisions/0618-the-sway-of-a-looping-clip-follows-the-blend-weight.md)). Limits: a clip just over one of the two thresholds, a walk in a circle that also sways, and a clip that sways without looping still drift when blended in and out. `Play`, `Stop`, `Seek` and a change of `Loop` keep what the character is turned by at that moment. A fade interrupted by another turns it at once by the sway the blend drops, also with `Inertialize`. An entity that must not turn uses `ModelTranslation` instead of `Translation`, rotated by its orientation, and ignores the rotation. The component does not move the entity by itself.

Two-bone IK (from `AnimationIkDemo`, `UpdateIk`):

```csharp
skinnedMeshComponent.SetTwoBoneIkConstraint(
    0,
    new TwoBoneIkConstraint(
        chain.RootJointIndex, chain.MidJointIndex, chain.EndJointIndex,
        targetModelPosition, poleModelPosition, ikWeight, true));
```

The positions are in the model space of the skeleton. The constraints are solved after the animation of each frame: two-bone IK first, then look-at (`SetLookAtConstraint`, `LookAtConstraint.CreateDefault`), then bone rotation (`SetBoneRotationConstraint`). `ClearTwoBoneIkConstraint` and its siblings remove them.

Foot lock (from `SkeletalAnimationBlendingDemo.TryCreateFootLockController`, with the demo's joint names and default settings; the full usage is in [animation-foot-lock.md](animation-foot-lock.md)):

```csharp
var controller = new FootLockController(
    skeleton,
    new FootLockSettings(),
    FootLockFoot.FromAnkleName(skeleton, "mixamorig:LeftFoot"),
    FootLockFoot.FromAnkleName(skeleton, "mixamorig:RightFoot"));
skinnedMeshComponent.AttachFootLock(controller, FillFootContacts);
```

Retargeting (from `CasaEngine.Tests/Animation/RetargetProcessorTests.cs`, which builds the profile in code):

```csharp
var retargetedClip = RetargetProcessor.RetargetClip(sourceClip, profile, "MoveForward_Retargeted");
```

`RetargetClip` returns a new clip on the target skeleton: for each mapped joint it converts the source keyframes relative to the bind pose, scales the translations (`root_translation_scale` and the mapping `translation_scale`), and carries over the duration, the events and the loop period. The source clip must use the source skeleton instance of the profile. The repository has no component, demo or editor tool that calls it: it is a library entry point.

## Verified examples

- The snippets above come from the demos and the test named before each one; they were not compiled again for this page. Both solutions were built at `8ae432136` without error, and no code file has changed between that commit and the one this page was verified against.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Animation"` ran 361 tests, 361 passed, 0 failed. The namespace also holds the 2D animation tests.
- Two demos were started from a copy of the built `CasaEngine.Demos` output and captured after six seconds, with no key pressed. The controls and the visual effects of the pages were not driven.

![The Animation blend demo on the Blend space 1D page: the kid character in its idle pose, with the page HUD](../images/engine/skeletal-animation-blend-demo.png)

`Animation blend demo` on its default page, `Blend space 1D`, parameter 0 (idle). The HUD gives the mode, the blend value and the keys; the key names are those of the keyboard layout of the capture. The head is cut by the top of the window.

![The Animation IK demo: the kid character with the IK chain and weight in the HUD and small axes drawn on the skeleton](../images/engine/skeletal-animation-ik-demo.png)

`Animation IK demo` after six seconds: the HUD names the chain (`R_Clav -> R_Bicep -> R_Wrist1`), `IK: On`, `Weight: 1,00`, `Orbit: On`, `Skeleton: On`. The skeleton axes are small marks on the joints.

The pages of the demos are described in [animation-blend-demo.md](animation-blend-demo.md) and [animation-ik-demo.md](animation-ik-demo.md).

## Editor integration

A `.skeletonAnim` file opens in the editor as a clip preview (`AnimationClipPreviewPanel`), registered for `Constants.FileNameExtensions.SkeletonAnimation` in `GameEditor`. A file that cannot be read, or that has no `skeleton_asset_id` or no `joint_tracks`, does not open from the Content Browser, and the log says the file and the cause (D23). The preview plays the clip as a graph. The editor guide is [skeletal-animation-editor.md](../editor/skeletal-animation-editor.md) and the step-by-step tutorial is [skinned-character.md](../tutorials/skinned-character.md).

The import of a glTF file, or of a format the editor converts to glTF first, writes the `.model`, `.skeleton` and `.skeletonAnim` files described above. There is no editor tool to author a clip, a skeleton or a retarget profile.

## Constraints

- All the clips and nodes given to one controller must target the same `SkeletonDefinition` instance (`ArgumentException` from `Play`, `CrossFade`, `SetLayerAnimation`, `PlayGraph`, the node constructors and `Evaluate`).
- A clip, and the model that lists it, get their skeleton through the same skeleton asset id and the asset manager's counted handles ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)). A skeleton built twice in code is two instances.
- Keyframes and events must be sorted by ascending time, and times are zero or more (`ArgumentException` or `ArgumentOutOfRangeException` from the track constructors).
- A clip duration cannot be shorter than its last key, and a loop period cannot be shorter than the duration.
- A `.skeletonAnim` track names its joints; a joint name absent from the skeleton makes the whole clip fail to load.
- Foot lock distances are in entity world units, its pole offset and ground height in model units (see [animation-foot-lock.md](animation-foot-lock.md)).
- Consume the root motion delta every frame: each step replaces it, so a delta that was not consumed before the next `Update` is lost.
- The animation advances with the elapsed time given to `Update`. Nothing in this system advances per frame.

## Limitations

The findings below come from [the review of the system](../audits/retrodoc-review-skeletal-animation.md), checked against the code read for this page.

- **Layers of a driven clip.** `DriveAnimation` (cutscenes) applies the layers to the pose but does not advance their clips.
- **Pause and cross-fade.** `PauseAnimation` also stops a running transition, which resumes where it was, and `ResumeAnimation` resumes everything. A new play or cross-fade request during a pause runs the new clip and the transition clock, but the layers stay paused, and so does the source clip of a cross-fade, until `ResumeAnimation`. `IsAnimationPlaying` stays true while a transition runs, paused or not.
- **Events in a graph (D3).** The clips of the states and of the layers raise their events. The clips of a graph raise none. The editor clip preview, which plays its clip as a graph, computes the last event it shows by itself.
- **Missing values in assets.** A keyframe without `value` is ignored. A missing field of a clip or of a skeleton (`time_seconds`, `parent_index`, a part of the bind transform...) and an unknown retarget axis or reference pose name take their default. The log gets one warning per file that names the file and the fields. An absent key of a retarget profile is not reported. An unknown interpolation name logs its own warning with the clip, joint and channel.
- **`WeightedBlendAnimationNode` with all weights 0 (D7).** The class comment says the node falls back to the bind pose; the code copies the pose of the first input. The weights start at 0 unless given to the constructor.
- **`BlendSpace2DNode` (D8).** The containing triangle is searched among all triples of samples at each evaluation, and the first match wins: with overlapping triangles the result depends on the sample order. The cost grows with the cube of the sample count.
- **`BlendSpace1DNode` (D9).** The samples are sorted by position with an unstable sort: two samples at one position may swap.
- **Morphs (D10, D22).** A graph plays no morph weights. The skeleton loops on the loop period and the morphs on the morph clip duration. See [animation-deformer-support-policy.md](animation-deformer-support-policy.md).
- **`CurrentFrame` (D11).** `SkinnedMeshAnimationRuntime.CurrentFrame` is derived from the time without wrapping, so it exceeds the clip length after the first loop turn.
- **Constraints after a pause or a cross-fade start (D12).** `PauseAnimation` and `ResumeAnimation` refresh the pose without sampling again, so the constraints run on a pose they already changed. A constraint with a weight under 1 (bone rotation, `Slerp`) then accumulates.
- **Skeleton debug axes (D13).** `SkeletonDebugVisualizer` draws the local Z axis as `Vector3.Forward`, which is -Z in MonoGame, while the rest of the system takes +Z as forward.
- **Retarget profile (D14).** A profile accepts two mappings to the same target joint. The clip constructor then throws "Joint track for joint index N is duplicated" at each retargeting, without naming the profile.
- **Foot lock `Release` (D15).** After `Release`, a foot with contact re-pins at its animated position in one step; the documented blend out does not happen for that foot.
- **Null clip (D16).** `Play(null)`, `CrossFade(null, ...)` and `SetLayerAnimation(..., null, ...)` throw `NullReferenceException`, not `ArgumentNullException`.
- **Cost of sampling (D17).** Keys are found by a linear search, and a transition that preserves root velocity samples the source clip twice per frame.
- **Morph vertex buffer (D18).** While a morph weight is non-zero, all the vertices of the mesh are deformed and sent to the GPU every frame, even in pause.
- **Retargeting axes (D21).** The axis conversion applies to the translations of all mapped joints and to the rotation of the root only. The review leaves it as a question for the author.
- **Root motion of a restart from an event.** After `Play`, a graph play, `Stop` or `Seek` from an event handler, that update gives no move: restarting a clip at each of its ends loses one update each time. A looping clip or a cross-fade loses none.
- **Root motion after a `Seek`.** `Seek` moves the clip and not the character: the next moves go on from the way the character faces (ADR-0495).
- **Root motion and layers.** A layer writes the root joint when its mask weight is above 0 there (a layer without a mask covers it), except an `Additive` layer whose clip has no track for the root. The move is then measured on the output pose, so the step that wraps a loop goes back to where the clip began. An `Override` layer writes the root even without a track: it brings the root towards its bind transform. Give the layer a mask that leaves the root out ([ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)).
- **Root motion with a graph.** The clip and blend nodes of the engine give the move of their clips, mixed by the node weights, across the loop too. A node written by a game cannot: its graph, and a graph under a layer that writes the root, measure the move on the output pose, so the step that wraps a loop goes back to where the clip began. A time set on a clip node between two updates is not a move ([ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)).
- **Clip events and the execution policy.** `SkinnedMeshComponent` raises `AnimationEventTriggered` without testing the world execution policy, while `AnimationFinished` and `AnimationLooped` are silent where `RaisesGameplayNotifications` is false (the editor live preview). A handler of a clip event can therefore run in the editor preview. See [the review](../audits/retrodoc-review-skeletal-animation.md) (D25).
- **Opening a `.skeletonAnim` (D23).** `GameEditor.TryLoadAnimationClipAsset` logs a warning with the file and the cause, then returns false, on an unreadable or malformed file and on a file without `skeleton_asset_id` or `joint_tracks`; nothing shows on screen outside the log. See [the review](../audits/retrodoc-review-skeletal-animation.md) (D23).
- **No importer for morph data**, no runtime use of `RetargetProcessor`, and no motion matching: see the pages linked above.

Not verified by running: the visual results of D8, D12 and D15, and the controls of the demos. They are read from the code.

## Performance

- Poses, history buffers, layer poses and the poses inside graph nodes are created at construction, and the foot lock fills its constraints in a `stackalloc` span. The review saw no allocation in the sampling paths ([the review](../audits/retrodoc-review-skeletal-animation.md), D17).
- The cost per frame grows with the number of joints, the keys per track (linear search, D17) and, in a graph, the number of nodes evaluated: a `WeightedBlendAnimationNode` samples all its inputs, a `LinearBlendAnimationNode` and a `BlendSpace1DNode` only the two neighbouring inputs or samples, and a `BlendSpace2DNode` the three samples of its triangle. A 2D blend space adds the triangle search (D8).
- A transition samples both the source and the target clip. Inertialization samples only the target, and computes its coefficients once at the start of the transition.
- Each constraint solver refreshes the model pose from the local pose (`UpdateFromLocalPose`).
- The skinning palette is rebuilt every frame, and the world bounds are marked dirty only when a palette matrix changed (`PoseVersion`).

## Common errors

- Giving a clip to a component whose model has another skeleton instance: `ArgumentException` "The animation clip targets a different skeleton.".
- A `.skeletonAnim` that names a joint missing from its `.skeleton`: `AnimationClipLoader` logs "Cannot load animation clip asset '<file>'" with the cause and returns null.
- A `.skeletonAnim` with no `skeleton_asset_id`: the same log, "has no skeleton reference".
- Sorting: unsorted keyframes: `AnimationClipLoader` catches the exception, logs "Keyframes must be sorted by ascending time." and returns null.
- Looping a clip whose first pose is not repeated at the end: the loop jumps at the seam; give it a loop period (see [animation-clip-loop-period.md](animation-clip-loop-period.md)).
- Calling `PlayAnimation` before the model is set: nothing plays, and the pose stays at the bind pose.
- Reading root motion in `Apply` mode and also moving the mesh: the character moves twice; in `Apply` mode move only the entity.

In a running game, the `draw.skeletons` debug tool draws the bones of the visible skinned meshes ([debug-tools.md](debug-tools.md#debug-drawings-of-the-engine)).

## Links

- Architecture: [skeletal-animation.md](../architecture/skeletal-animation.md).
- Review: [retrodoc-review-skeletal-animation.md](../audits/retrodoc-review-skeletal-animation.md).
- Pages of the system: [skinned-mesh-animation.md](skinned-mesh-animation.md), [animation-clip-loop-period.md](animation-clip-loop-period.md), [animation-foot-lock.md](animation-foot-lock.md), [animation-blend-demo.md](animation-blend-demo.md), [animation-ik-demo.md](animation-ik-demo.md), [animation-deformer-support-policy.md](animation-deformer-support-policy.md), [animation-motion-matching.md](animation-motion-matching.md).
- Neighbours: [character-motion.md](character-motion.md), [assets.md](assets.md), [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md).
- ADR: [ADR-0158](../decisions/0158-an-animation-track-can-hold-its-values-between-keyframes.md) (step tracks), [ADR-0159](../decisions/0159-a-skinned-mesh-chooses-looping-keeps-its-speed-and-signals-the-end-of-an-animation.md) (playback control), [ADR-0221](../decisions/0221-backfill-modern-animation-system.md) (decisions of the animation system plan), [ADR-0026](../decisions/0026-animation-deformer-support-policy-and-motion-matching-rd.md), [ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md) (cutscene clock).
