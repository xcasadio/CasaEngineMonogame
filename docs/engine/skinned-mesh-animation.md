# Skinned mesh: vertex colours, meshes without texture, step animation and playback control

> **Status:** Implemented
> **Verified against:** `097131b4e`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How `SkinnedMeshComponent` draws rigid-part characters (vertex colour, meshes without texture), how its animation is played (step interpolation and playback control), and how its bounds follow the pose.
> **Code:** `SkinnedMeshComponent`, `SkinnedMeshRendererComponent`, `SkinnedMeshBounds`, `GltfRiggedModelReader`, `skinEffect.fx`, `AnimationClipAsset`, `AnimationInterpolationMode`

How a `SkinnedMeshComponent` draws a character made of rigid parts (every vertex follows one bone, most meshes without a texture, the colour coming from the vertices) and how its animation is played. Decisions: ADR-0157 (colour and texture), ADR-0158 (step tracks and `.skeletonAnim`), ADR-0159 (playback control and signals).

## Vertex colour and meshes without texture

- `COLOR_0` of a glTF file is linear. `GltfRiggedModelReader` encodes its RGB to a display colour with `ColorSpace.Encode` (`c ^ (1 / 2.2)`, alpha unchanged) and stores it in the vertex; a mesh without `COLOR_0` gets opaque white.
- `skinEffect.fx` multiplies the vertex colour by the bound material colour and texture in the four draw techniques (Blinn-Phong and PBR, linear blend and dual quaternion). Vertex alpha participates in imported `MASK` and `BLEND` coverage, including the scene depth and shadow masks.
- A mesh without a base colour texture is drawn with a 1x1 white texture owned by `SkinnedMeshRendererComponent` (created in `LoadContent`, disposed in `UnloadContent`).
- Lighting is the one of the engine: directional, point and spot lights of the world and its ambient. There is no unlit mode.

The loader retains glTF material properties, but the default renderer currently uses their alpha coverage and double-sided flag only; it does not yet shade with the imported PBR factors and textures. A script can set `SkinnedMeshComponent.Material` or `PbrMaterial` as before. Transparency, override rules and sorting limits are described in [pbr-rendering.md](pbr-rendering.md#transparency).

## Node names

Every node of a glTF file becomes a joint of the skeleton, and joints are found by name (animation tracks, retarget profiles, foot locks). glTF does not require a name, so `GltfRiggedModelReader` names a node that has none (absent, empty or white space) `node-<index>`, its index in the `nodes` array of the file, with `_<n>` appended (smallest `n` from 1) when a name of the file or an earlier generated name holds it. Named nodes keep their name; two nodes with the same name are still refused. One information line per file gives the count of named nodes. A generated name follows the order of the nodes in the file: name in the authoring tool every node an animation asset or a profile refers to. Decision: ADR-0291.

## Declared attach points

A joint of the skin is a skeleton bone unless its node declares it an attach point, for a prop skinned rigidly to its own joint ([ADR-0395](../decisions/0395-declared-attach-points-are-not-skeleton-bones.md)):

```json
{ "name": "prop", "extras": { "attach_point": true } }
```

- `extras.attach_point` of a glTF node is a boolean. `false`, or no key, declares nothing; a node out of the skin is an attach point with or without it. Any other value refuses the model with an error naming the file and the node.
- `.skeleton`: the same `attach_point` on a joint, written only when true. The import copies it from the model. A value that is not a boolean refuses the asset, naming it and the joint.
- A model refuses a `.skeleton` whose declarations differ from its own (`RiggedModel.OverrideRuntimeAnimationAssets`), naming the joint and both values. Set the mark in the glTF, then import the skeleton again: a mark written in the `.skeleton` alone is refused too.
- The declaration changes neither the palette, the pose nor the skin: the vertices of the prop follow its joint as before. In code, `SkeletonJointDefinition.IsSkeletonBone` and `IsAttachPoint` classify a joint. The bone walks of an effect over the skin and the editor read them (see [visual-effects.md](visual-effects.md#bone-walks) and [the Joints overlay](../editor/world-viewport-joints-and-attach-points.md)).

## Step interpolation

An animation track carries an `AnimationInterpolationMode` per channel (translation, rotation, scale): `Linear` (default) or `Step`. A step track holds the value of a key until the next key, and takes a key's value at its exact instant; in a loop, the last key is held until the end of the period (see [animation-clip-loop-period.md](animation-clip-loop-period.md)), then the first key comes back.

- glTF: a `STEP` channel gives a `Step` track, `LINEAR` a linear track. `CUBICSPLINE` is not supported: its key values are played linearly, with one warning per model load.
- glTF clip duration (ADR-0350): an animation whose `extras` hold `duration_seconds` takes that duration instead of the time of its last key. The value must be a finite number not shorter than the last key, otherwise the model is refused with an error naming the file and the animation. N keys sampled at a rate with `duration_seconds` = N / rate then loop N - 1 to 0 over the last interval, and a clip played once holds its last key until the end; without the key nothing changes.
- `.skeletonAnim`: optional keys `translation_interpolation`, `rotation_interpolation` and `scale_interpolation` on a joint track, written as `"step"` only for a step channel. A missing key means linear; an unknown value logs a warning (clip, joint, channel) and is read as linear (`AnimationClipAsset.LoadInterpolation`). Behaviour of engine versions that predate these keys is not described here: this document describes the current reader only.

- The import compressor keeps the mode. On a step track it removes a key only when its value equals the previously kept one, within the tolerance.

```csharp
var track = new Vector3AnimationTrack(keyframes, AnimationInterpolationMode.Step);
```

## Playback control

```csharp
mesh.AnimationPlaybackSpeed = 1.5f;       // kept by the component: survives a new play, StopAnimation, a runtime recreation, a copy
mesh.PlayAnimation(1, loop: false);       // holds the last pose; IsAnimationPlaying becomes false
mesh.AnimationFinished += clip => mesh.PlayAnimation(0, loop: true);

int current = mesh.CurrentAnimationIndex; // -1 when no clip is current
```

- Overloads: `PlayAnimation(int, bool loop)`, `PlayAnimation(string, bool loop)`, `CrossFadeToAnimation(int, float, bool loop)` and `CrossFadeToAnimation(int, float, AnimationCrossFadeSettings, bool loop)`. `PlayAnimation(int)`, `PlayAnimation(string)` and the `CrossFadeToAnimation` overloads without `loop` loop.
- `AnimationFinished` is raised once when a non-looping current animation reaches its end (the duration playing forward, time 0 playing backward; a clip of zero duration on its first update). `AnimationLooped` is raised once per turn of a looping animation. Neither is raised at a zero speed, and a finished animation does not signal again until a new play. They concern the current state, not layers or graphs, and are raised last in the update, so a handler can start another animation.
- On the component, both events follow the world execution policy (`RaiseGameplayNotifications`), so they stay silent in the editor live preview. The controller and the runtime raise them without that filter.
- `CurrentAnimationIndex` is the index in `AnimationClips` of the clip of the current state; during a cross-fade it is the clip being faded out until the target is promoted. The time within the cycle is `AnimationTimeSeconds`.

## Tint and blend mode per component

```csharp
mesh.TintColor = new Vector3(1f, 0f, 0f);                 // the colour the model tends to
mesh.TintAmount = 0.5f;                                   // 0 = no effect, 1 = the tint colour; clamped to [0, 1]
mesh.BlendModeOverride = RiggedMaterialBlendMode.Additive; // null (default): the asset decides
mesh.Opacity = 0.5f;                                      // multiplies the coverage of the blended primitives; clamped to [0, 1]
mesh.BaseTintColor = new Vector3(1.5f, 0.5f, 0.5f);       // the colour the modulation colour tends to; 0 or more, no upper bound
mesh.BaseTintAmount = 0.5f;                               // 0 = no effect, 1 = the target; clamped to [0, 1]
mesh.BlendLayering = SkinnedBlendLayering.NearestLayer;   // AllLayers (default): every blended layer; NearestLayer: the nearest only
```

- The four properties are runtime-only (ADR-0295): not serialized, hidden from the editor grid, copied by `Clone`. They change the look of one component without touching the shared asset, so a game can flash, freeze or fade a character frame by frame.
- `TintAmount` moves the final colour of every pixel towards `TintColor` (`lerp`), after lighting and before the alpha is applied; `BlendModeOverride` draws the opaque and masked primitives of the component in the transparent sequence, in the requested mode. A primitive that the asset already blends keeps its own mode. A blended component has no depth pre-pass and casts no shadow. Details and limits: [pbr-rendering.md](pbr-rendering.md), section Transparency. Demo: Skinned tint and blend.
- `BaseTintColor` and `BaseTintAmount` (ADR-0296) are two more runtime-only properties, with the same status. They steer the colour the texture is multiplied by, before the product: `texel * lerp(m, BaseTintColor, BaseTintAmount)`, where `m` is the vertex colour (diffuse shader) or `BaseColor * vertex colour` (PBR shader). The texture stays visible at an amount of 1, and a target above 1 brightens it. A NaN or infinite component of the target, and a NaN amount, become 0.
- The target is a display colour, mixed before the decoding: pass the same value in the `Legacy` and the `LinearHdr` colour pipelines (in `LinearHdr` the tone mapping and the exposure of the view then apply). It can be used with `TintColor` and `TintAmount`: the base tint is applied first, the tint of the final colour last. At a `BaseTintAmount` of 0 the image is the one of a component without the property. Not covered: static models, serialization, a tint per primitive or per bone.
- `BlendLayering` (ADR-0316), runtime-only with the same status, decides what happens where the blended primitives of the component cover each other: `AllLayers` blends them all (they add up), `NearestLayer` blends only the nearest one, so the component has one opacity or one intensity everywhere. Limits: a transparent primitive of another component behind it, sorted after it, and the particles and 3D lines behind it are hidden where it covers it; texels of alpha 0 of a blended primitive write depth too. Details: [pbr-rendering.md](pbr-rendering.md), section Transparency.

## Dissolve per component

```csharp
mesh.DissolveAmount = 0.5f;                          // 0 = no effect, 1 = nothing drawn; clamped to [0, 1]
mesh.DissolveEdgeColor = new Vector3(1f, 0.45f, 0.15f); // the colour of the band; 0 or more, no upper bound
mesh.DissolveEdgeWidth = 0.08f;                      // the band, in noise values; clamped to [0, 1]
mesh.DissolveNoiseCells = 8f;                        // noise cells across the largest dimension of the bind box; above 0
mesh.DissolveSeed = 3;                               // another pattern
```

- Runtime-only like the tints ([ADR-0386](../decisions/0386-skinned-meshes-dissolve-with-a-glowing-edge.md)): not serialized, hidden from the editor grid, copied by `Clone`, captured with the render pose (ADR-0378). A NaN amount or width becomes 0; a NaN or infinite component of the edge colour becomes 0; a noise size that is not finite or not above 0 throws.
- Each pixel reads a 3D value noise `n` in [0, 1) on the bind position of its vertex, so the pattern stays on the body whatever the pose. At an amount `a` above 0, a pixel with `n < a` is discarded (every pixel at `a` = 1), a pixel with `a <= n < a + width` takes `DissolveEdgeColor`, the others are unchanged. At 0 the image is the one of a component without the properties.
- The edge replaces the final colour after both tints: it is neither lit nor tinted, and the opacity of a blended component still applies to it. It is a display colour, like the base tint target.
- The shadow and the depth pre-pass discard the same pixels, so an opaque component casts an eroded shadow. A blended component casts no shadow, dissolved or not.
- The `.vfx` tracks `dissolve_amount`, `dissolve_edge_color` and `dissolve_edge_width` animate these properties on a `bound_meshes` element: see [visual-effects.md](visual-effects.md#dissolve). Limits: one octave of noise; a model whose meshes use different vertex spaces has a discontinuous noise between them; the noise is read after morph targets and slides on the parts a morph moves; the immediate `RiggedModel.Draw` is never dissolved.

## Bounds

- `SkinnedMeshComponent.GetBoundingBox` gives the world box of the mesh in its current pose. On first use, `RiggedModel.GetSkinnedJointBoxes` builds one box for each skinning palette slot of each mesh (`SkinnedMeshBounds`): the box encloses the bind-space vertices that the slot weighs. Each box is then moved by its palette matrix, then by the mesh world, in the order the shader skins: bone first, then world. A vertex that no slot weighs follows the mesh world only.
- Linear blend skinning places each vertex inside the union of the moved boxes of its bones, so the box encloses the drawn mesh. Dual quaternion skinning stays close to it but is not strictly enclosed. The box follows the animation; for the Soldier of `CasaEngine.Demos` it is 1.83 m high, while its bind-space vertices are 183 units high (centimetres, Z up).
- Each call costs eight corner transforms for each used palette slot of each mesh, and allocates nothing. A mesh without CPU vertices falls back to its imported extent (`Min`, `Max`) moved by the mesh world. Morph targets widen the boxes: see [animation-deformer-support-policy.md](animation-deformer-support-policy.md).
- The world re-indexes an entity only when its bounds are marked. `SkinnedMeshAnimationRuntime.PoseVersion` goes up when a pose refresh changes a palette matrix, and `SkinnedMeshComponent.Update` marks its bounds (`IsBoundingBoxDirty`) when that version or the runtime changed since its last update. An animated character therefore follows its pose in the spatial index; a held pose (paused, stopped, finished) marks nothing, unless an active constraint (IK, look-at, foot lock) still moves it. A pose changed between two updates (`PlayAnimation`, `SeekAnimation`) is marked at the next update.

**Not re-read at `de39d5746`.** Only the reading of `AnimationClipAsset.LoadInterpolation` (section "Step interpolation", the `.skeletonAnim` bullet) was re-read against the code. The other sections were not re-read and are not confirmed by this pass: "Vertex colour and meshes without texture", "Node names", the rest of "Step interpolation", "Playback control", "Tint and blend mode per component" and "Bounds".
