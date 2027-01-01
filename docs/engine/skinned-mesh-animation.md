# Skinned mesh: vertex colours, meshes without texture, declared attach points, step animation, playback control, texture flipbooks and bone attachments

> **Status:** Implemented
> **Verified against:** `097131b4e`; the unlit materials against `d7474c7ac` with the change of ADR-0607 (tests and demo); texture flipbooks and bone attachments against `c1facfcb9`; world-space rotation and scale of bone attachments against `9b0266fb2`; the per-model skeleton and clips against `f66aefe72` with the change that adds them; the lighting of double-sided meshes against `67727dfe6` with the change of ADR-0518; drawn bone with render interpolation against `10e1c82d7`; sounds per surface against `05448a848`; position and scale under a bone attachment against `551a0447a` with the change of ADR-0547 (tests); the events of layer clips against `91dfda85c` with the change of ADR-0579; named and held images and the shared asset against `d3107dd65 with the change add-held-flipbook-image`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How `SkinnedMeshComponent` draws rigid-part characters (vertex colour, meshes without texture), which joints are declared attach points, how its animation is played (step interpolation, playback control and the sounds of its events), how a texture region plays a flipbook, how a component or an entity follows a bone, and how its bounds follow the pose.
> **Code:** `SkinnedMeshComponent`, `SkinnedMeshRendererComponent`, `SkinnedMeshBounds`, `GltfRiggedModelReader`, `skinEffect.fx`, `AnimationClipAsset`, `AnimationInterpolationMode`, `SkeletonJointDefinition`, `AnimationEventSound`, `AnimationEventSoundPlayer`, `EntityGroundSurface`, `SkinnedMeshTextureFlipbook`, `SkinnedMeshTextureFlipbookJsonSerializer`, `SkinnedTextureFlipbookShaderBinder`, `BoneAttachmentComponent`, `Entity.ParentAttachmentName`

How a `SkinnedMeshComponent` draws a character made of rigid parts (every vertex follows one bone, most meshes without a texture, the colour coming from the vertices) and how its animation is played. Decisions: ADR-0157 (colour and texture), ADR-0158 (step tracks and `.skeletonAnim`), ADR-0159 (playback control and signals), ADR-0450, ADR-0451, ADR-0425 and ADR-0462 (texture flipbooks), ADR-0426, ADR-0427, ADR-0402 and ADR-0547 (bone attachments), ADR-0444 (animation event sounds), ADR-0445 (events added by a `.model`), ADR-0545 and ADR-0546 (sounds per surface).

## Vertex colour and meshes without texture

- `COLOR_0` of a glTF file is linear. `GltfRiggedModelReader` encodes its RGB to a display colour with `ColorSpace.Encode` (`c ^ (1 / 2.2)`, alpha unchanged) and stores it in the vertex; a mesh without `COLOR_0` gets opaque white.
- `skinEffect.fx` multiplies the vertex colour by the bound material colour and texture in the six draw techniques (Blinn-Phong, PBR and unlit, linear blend and dual quaternion). Vertex alpha participates in imported `MASK` and `BLEND` coverage, including the scene depth and shadow masks.
- A mesh without a base colour texture is drawn with a 1x1 white texture owned by `SkinnedMeshRendererComponent` (created in `LoadContent`, disposed in `UnloadContent`).
- Lighting is the one of the engine: directional, point and spot lights of the world and its ambient. A character can have lights of its own ([lighting layers](light-component.md#lighting-layers)) and [its own ambient](light-component.md#the-ambient-of-a-model). A material marked unlit in its glTF file receives none of it, see [Unlit materials](#unlit-materials).
- A double-sided mesh is lit on the side the camera sees: the shader flips the normal from the geometry of the triangle and its vertex normal, whatever was drawn before (ADR-0518). The order of the vertices does not matter.

The loader retains glTF material properties, but the default renderer currently uses their alpha coverage, their double-sided flag and their unlit mark only (with the base colour factor of a marked material, see below); it does not yet shade with the imported PBR factors and textures. A script can set `SkinnedMeshComponent.Material` or `PbrMaterial` as before. Transparency, override rules and sorting limits are described in [pbr-rendering.md](pbr-rendering.md#transparency).

## Unlit materials

A glTF material that carries the standard extension `KHR_materials_unlit` is drawn without lighting ([ADR-0607](../decisions/0607-a-skinned-mesh-honours-the-unlit-material-of-its-file.md)):

```json
"extensionsUsed": ["KHR_materials_unlit"],
"materials": [{ "name": "Face", "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } }, "extensions": { "KHR_materials_unlit": {} } }]
```

- The colour is the base colour factor times the base colour texture times the vertex colour. No light, no ambient, no environment, no received shadow changes it. What acts on the whole image or on the distance still applies: the fog, and the ambient occlusion, exposure, tone mapping and bloom of a view that asks for them.
- The mark belongs to a material, so one model can have lit and unlit parts. Nothing is set on the component, and there is no key in the `.model`: change the mark in the authoring tool, then reload the file.
- Everything else works as on a lit part: both skinning modes, alpha modes, blend modes, tints, opacity, blended layers, dissolve, camera occlusion, texture flipbooks. An opaque or cut-out part still casts a shadow.
- `SkinnedMeshComponent.Material` or `PbrMaterial` wins over the mark: the component then draws with that lit material.
- The **Lighting only** view of the editor shows an unlit part in white. The other debug views are those of a lit part, so the **Unlit** view shows the texture and the vertex colours without the base colour factor.
- Only skinned models read the mark. The import of a marked file as a `.staticModel` gives a lit material and logs one warning per marked material; give it an `unlit-texture` material instead, which draws its texture and its colour but not its vertex colours.
- **Change of image.** Before ADR-0607 the mark was read and ignored: a marked file that looked lit is now unlit, and its base colour factor, which the default lit drawing does not use, now multiplies its colours. Remove the mark from the file to get the old image back.

The demo **Lit and unlit characters** shows the same character with and without the mark, under a light that turns:

![The same character twice beside a pillar: the left one shaded by the light and crossed by the shadow of the pillar, the right one in its own colours](../images/engine/skinned-unlit-material.png)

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

## Animation event sounds

The events and their sounds are written in the editor, in the clip document ([skeletal-animation-editor.md](../editor/skeletal-animation-editor.md)), or by hand in the file.

An event of a `.skeletonAnim` can carry a `sound` the engine plays itself, with no game code (ADR-0444):

```json
{ "time_seconds": 0.42, "event_name": "Footstep",
  "sound": { "sound_asset_id": "<guid of a .sound>", "bone": "LeftFoot", "group": "feet" } }
```

- Keys: `sound_asset_id` (required), `volume` (multiplier of the `.sound` volume, default 1), `bone` (default empty: the root component of the entity), `follow` (default false), `group` (default empty). A key at its default value is not written back; an event without `sound` is written as before. Variations, volume and pitch ranges come from the `.sound` (one draw per play, `AudioService.VariationRandom`).
- Validation: a `volume`, `follow`, `bone` or `group` of the wrong type takes its default, with a warning that names the asset, the event and the key (ADR-0500); an absent or null one takes it without a warning. A `sound` that is not an object, or a `sound_asset_id` that is not an id, fails the read of the file; an empty id, a negative or non-finite volume, or a bone the skeleton of the clip lacks fails the clip. The message names the clip, the event and the key. Retargeting maps the bone through the profile, else by name, and fails for a bone the target lacks.
- Ownership: the clip loader acquires the `.sound` assets of the events and gives them back with the clip. A `.sound` that cannot be loaded is logged once at load; its events play nothing. When the component finds the audio service of its world's game, and again when its events are played on another service, it preloads the audio files of every event sound (`AudioService.PreloadSound`).
- Playback: `SkinnedMeshComponent` queues the sounds of the events crossed by `Update`, `DriveAnimation` and `AdvanceAnimation`, and plays them once the pose of that call is refreshed, so a sound on a bone starts where this update put the bone. A spatial `.sound` plays at the origin of the bone placed by `WorldMatrixWithScale`, or at the root of the entity; a non-spatial one plays without position. The voice owner is the world (`World.Clear` stops it).
- Audio service: the one of the effect host of the world's cutscene director when a host is set, as for the sound actions of a play (a host that gives no service plays nothing), otherwise the one of the world's game. So the cutscene preview of the editor plays them only when its sound is on, and not during a seek. When the service changes, the voices started on the previous one are neither stopped by a group nor followed any more.
- `follow` moves the voice at each update of the component, until the voice ends, the entity is disabled or leaves the world, or the bone can no longer be read; the voice then keeps playing where it is.
- `group`: a sound of a group stops at once the voice the previous sound of the same group started on the same component (names compared without case); other components are left alone, and the exclusion group of the `.sound` (ADR-0083) still applies.
- One update plays an event at most once, even over several loop turns, and within a group only the last crossed sound. `AnimationEventTriggered` is still raised at every crossing, with the `Sound` of the keyframe.
- Silent: no audio service, a world whose policy is `IsEditorPreview`, a disabled entity, a `.sound` that was not loaded. No exception and no message per update; the event is still signalled.
- Limits: the crossing rules of the signal apply (interval `(start, end]`; an event at time 0 also plays, when the clip starts and at each turn, see [skeletal-animation.md](skeletal-animation.md); during a cross-fade only the clip that fades out plays its events; the clips of a graph or a `Seek` play none; the clip of a layer plays its own, see [skeletal-animation.md](skeletal-animation.md)). The position is the one of the update, not of the exact time of the event. A group voice is stopped without fade. The `sound` of a `.anim2d` event is kept by the reader, the writer and the editor, but not played.

### Sounds per surface

An event sound can play another `.sound` on another ground, as the footsteps of a modern engine do with a surface type (ADR-0545, ADR-0546):

```json
"sound": { "sound_asset_id": "<default .sound>", "bone": "LeftFoot", "group": "feet",
  "surfaces": [ { "surface": "wood", "sound_asset_id": "<.sound on wood>" },
                { "surface": "grass", "sound_asset_id": "<.sound on grass>" } ] }
```

- `surfaces`: optional array, not written when empty, its order kept. An entry has `surface` (a surface tag) and `sound_asset_id`, both required, and no other key. The `sound_asset_id` of the `sound` stays required: it is the default. `volume`, `bone`, `follow` and `group` apply to whichever sound plays. Runtime side: `AnimationEventSound.Surfaces`, a list of `AnimationEventSurfaceSound` (empty, never null); file side: `AnimationEventSoundAsset.Surfaces`. The same key is read in `animation_events` of a `.model` and kept, not played, in a `.anim2d`.
- Validation: a `surfaces` that is not an array, an entry that is not an object, a key of the wrong type or a key other than `surface` and `sound_asset_id` in an entry fails the read of the file; a blank `surface`, an empty `sound_asset_id` of an entry, or two surfaces equal without case fails the clip, with a message that names the clip, the event and the key (`sound.surfaces[i].surface`, for example). In `animation_events` of a `.model`, the same error does not fail the clip: the events added to that clip are dropped and a message is logged.
- Ownership: the clip loader, or the `SkinnedMesh` for `animation_events`, acquires the `.sound` of each entry with the default, once per distinct id, and gives it back with itself; the player preloads their audio files too. An entry whose `.sound` cannot be loaded is logged once at load and plays nothing: the default does not play in its place.
- Choice: when a queued sound has surfaces, the component reads the surface tag of the ground under its entity once each time it plays its queued sounds, that is once per update, or per driven or advanced step (`EntityGroundSurface`, internal): the ground of the entity's `CharacterControllerComponent` (`LastContact.GroundSurfaceTag`) when it has one, no tag when that controller is not grounded; otherwise the tag of `World.CollisionField` sampled under the root of the entity (from 1e-3 above it, down to 0.5 below). The entry whose `surface` equals the tag without case plays; with no tag, or no entry for it, the default plays. No ray is cast. Nothing is read when no queued sound has surfaces, or when nothing plays (no audio service, `IsEditorPreview`, disabled entity). Choosing allocates nothing.
- The queue, the one-sound-per-update rule, the position, `follow` and `group` are those of the default sound: two steps of the group `feet` on two surfaces still stop each other.
- Where the tags come from: the `SurfaceTag` of the triangles of a `.collisionMesh` (`usemtl` of the OBJ importer, or written by a converter) or of the cells of a height grid; see [walk-mesh.md](walk-mesh.md). The `Flags` of a triangle are never read as a surface.
- Limits: the ground is the one under the root, not under the bone of the sound. A controller on physics bodies (sweep path) reports no tag, so its steps play the default. The `.skeletonAnim` document of the editor shows the entries under **Surfaces** in the Inspector of the selected event, where they are added, changed and removed (ADR-0557).

### Events added by a `.model`

The clips of a glTF have no events. A `.model` adds events to its clips, glTF or separated, with the key `animation_events` (ADR-0445), without touching the glTF:

```json
"animation_events": {
  "Walk": [ { "time_seconds": 0.4, "event_name": "Footstep",
              "sound": { "sound_asset_id": "<guid>", "bone": "LeftFoot", "group": "feet" } } ]
}
```

- Each key is a clip name, each value an array of events in the `.skeletonAnim` format. The key is not written when empty.
- `SkinnedMesh.Initialize` adds them in a copy of the clip, sorted by time, after the own events of the clip at the same time. The `SkinnedMesh` holds the `.sound` assets they cite and gives them back in `Dispose`.
- A clip name the model lacks, an invalid sound, or an event the track refuses (empty name, negative time) is logged with the model and the clip; the other clips still get their events. A malformed key fails the read of the `.model`.
- The events belong to the model: another `.model` on the same geometry does not see them ([ADR-0492](../decisions/0492-each-model-has-its-own-skeleton-and-clips.md)).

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

## Texture flipbooks

A region of the texture of a mesh can show, in turn, images stored elsewhere in the same texture: eyes that blink, a mouth, a screen. The texture is never written; the draw redirects the texture coordinates that fall in the region (ADR-0450). Each component has its own state, so two characters sharing a model play independently (ADR-0451). Format: ADR-0425.

```json
"texture_flipbooks": [
  {
    "texture": "Face",
    "source": [64, 32, 16, 8],
    "frames": [ { "rect": [64, 32], "seconds": 2.0 }, { "rect": [80, 32], "seconds": 0.08 }, { "rect": [96, 32], "seconds": 0.08 } ],
    "mode": "Loop",
    "hold_min_seconds": 1.0,
    "hold_max_seconds": 3.0,
    "auto_start": true
  }
],
"texture_flipbook_seed": 1234
```

- `texture` is the `TextureName` of the meshes: the glTF material name, or the mesh name when the material has none. Every mesh of that name gets the flipbook. A name that matches no mesh throws an `InvalidDataException` when the model is bound to the component (`InitializeWithWorld`, or the next `Update` after `SkinnedMesh` is set by code), once.
- `source` and `rect` are in texels of the mesh texture, origin top left. A frame `rect` is `[x, y]`, or `[x, y, width, height]` of the size of `source`. `seconds` is greater than 0. Invalid data throws an `InvalidDataException` naming the component, the texture and the key.
- `Loop` (default): after the duration of the last frame, the last frame stays for a hold drawn uniformly between `hold_min_seconds` and `hold_max_seconds` (0 and 0 by default), then the first frame comes back. `Once`: the last frame stays and the flipbook stops.
- Time: the elapsed seconds given to `SkinnedMeshComponent.Update`, time scale included, after the animation. The frame at a given time does not depend on the update rate; a paused world stops the flipbooks.
- The holds come from one `System.Random` per component, seeded by `texture_flipbook_seed` (or `TextureFlipbookSeed` in code), otherwise by a seed drawn at the creation of the component. The same seed gives the same holds.
- A flipbook may have named images (below); `frames` may then be absent: it has no sequence and shows the region of its texture until an image is held.
- The editor writes the keys only when they are set. The Inspector of a Skinned Mesh shows the asset it cites and the seed (below); a list written in the world is not edited there.

```csharp
int blink = mesh.FindTextureFlipbook("Face");     // -1 when none
mesh.StopTextureFlipbook(blink);                   // stays on its current frame
mesh.PlayTextureFlipbook(blink);                   // resumes; a finished Once flipbook starts again
mesh.RestartTextureFlipbook(blink);                // first frame, time 0, new hold
int frame = mesh.GetTextureFlipbookFrame(blink);
mesh.AddTextureFlipbook(new SkinnedMeshTextureFlipbook("Face", new Rectangle(64, 32, 16, 8),
    new[] { new TextureFlipbookFrame(new Point(64, 32), 2f), new TextureFlipbookFrame(new Point(80, 32), 0.08f) },
    TextureFlipbookMode.Loop, holdMinSeconds: 1f, holdMaxSeconds: 3f));
```

- Draw: `SkinnedMeshRendererComponent` writes `SkinnedFlipbookSource` and `SkinnedFlipbookFrame` for every mesh it draws (colour, `NearestLayer` depth, scene depth pre-pass, shadow, that of a mesh out of view included), converted to texture coordinates with the size of `RiggedModelMesh.Texture`, and turns them off at the end of its flush. In `skinEffect.fx`, `ApplySkinnedFlipbook` moves a coordinate inside the source rectangle (minimum included, maximum excluded) to the frame rectangle, clamped half a texel inside it, in the six pixel shaders that sample `Texture`; the alpha cut of the depth and shadow passes therefore follows the frame. The mask of a `MASK` or `BLEND` material (`OpacityTexture`) follows the frame too when it is read from the texture of the colour, which is the case unless a material override binds another colour texture; a mask from another texture keeps the original coordinates ([ADR-0462](../decisions/0462-the-mask-of-a-flipbook-region-follows-the-frame-when-it-is-in-the-same-texture.md)).
- Limits: one rectangular region per mesh; frames in the same texture as the region; the test is on the raw coordinates (a mesh that wraps outside [0, 1] must place the region in the coordinates it uses); a frame outside the texture is not detected (the clamp keeps the sample inside the frame rectangle, the sampler clamps or wraps outside the texture); a mesh without a texture, or the immediate `RiggedModel.Draw`, draws the region off; static models use the material UV transform instead ([material-uv-transform.md](material-uv-transform.md)); the conversion uses the size of `RiggedModelMesh.Texture`, so a material override that binds a texture of another size moves the region; with a mipmapped texture and a mip filter, a thin seam may appear along the border of the region and smaller levels mix the texels around the frame (ADR-0450, not measured). Cost: two constants per mesh draw and one test per pixel.

### Named and held images

A flipbook names the images a game shows on purpose ([ADR-0648](../decisions/0648-a-texture-flipbook-can-hold-a-named-image.md)): an expression, a screen.

```json
{ "texture": "Face", "source": [64, 32, 16, 8], "images": [ { "name": "closed", "rect": [96, 32] } ] }
```

```csharp
mesh.ShowTextureFlipbookImage(face, "closed");    // held over the sequence, which neither advances nor draws a hold
string held = mesh.GetTextureFlipbookImage(face);  // null when none
mesh.PlayTextureFlipbook(face);                   // removes the image, resumes the sequence from its frame
mesh.RestartTextureFlipbook(face);                // removes the image, first frame, new hold
mesh.SetTextureFlipbooks(list);                   // replaces the whole list and binds it at once
```

- `ShowTextureFlipbookImage` throws `ArgumentException` for an unknown name, and the shown image does not change. Names are unique in a flipbook and compared ordinally.
![The flipbook demo: the left character holds the image "closed" while the right one keeps blinking](../images/engine/texture-flipbooks-held-image.png)

- The image is a state of the component: two characters sharing a model hold different images. It is not saved, and a reload of the model keeps the list.
- The image changes even when the component is not updated (a paused world). With a render clock it is drawn with its step, see [render-interpolation.md](render-interpolation.md).
- A cutscene holds or releases an image with [`SetTextureFlipbook`](cutscene_commandes_sequentielles_async_coroutine.md#settextureflipbook-adr-0648).

### Shared flipbooks: the `.textureFlipbooks` asset

A face is set once and cited by every world ([ADR-0649](../decisions/0649-texture-flipbooks-can-be-shared-by-an-asset.md)). The file has `id`, `name`, `type` and `texture_flipbooks`, the same list as a component. A component cites it with `texture_flipbooks_asset_id`, or `TextureFlipbooksAssetId` in code, in place of its own list: a file with both is refused.

- The asset is loaded when the component enters a world, and the list is shared between the components that cite it; their playing states stay their own. An asset that cannot be loaded throws `InvalidOperationException` naming the component, the entity and the id.
- A texture of the asset that the model lacks shows nothing on it. A model with none of its textures opens with one warning.
- A list set by code on a component that cites an asset lasts for the session: only the reference is saved. If the component had already taken the list of the asset, it lasts only until the entity leaves the world: the list and the held image are dropped there, and the component takes the list of the asset again when it comes back. A list set before the component first enters a world stays.
- Its document is described in [../editor/texture-flipbooks-editor.md](../editor/texture-flipbooks-editor.md).

## Bone attachments

A `BoneAttachmentComponent` ("Bone Attachment" in the editor) placed under a `SkinnedMeshComponent` follows a bone of that mesh in the current pose, like Godot's `BoneAttachment3D` (ADR-0426). Whatever is under it follows it: a sword in a hand, a sprite above a head. An entity can follow an attachment of its parent entity (ADR-0427).

```json
{
  "type": "BoneAttachmentComponent",
  "name": "RightHand",
  "bone_name": "ArmR",
  "follow_rotation": false,
  "follow_scale": false,
  "children_component": [ ]
}
```

- `bone_name` is the joint name in the skeleton of the parent mesh (ordinal). `follow_rotation` and `follow_scale` are `true` by default; with both `false` the attachment takes the position of the bone and keeps the rotation and scale of the mesh. The position of the bone is always followed.
- World matrix: the local matrix of the attachment, times the bone transform of the current pose (the drawn pose inside the render scope of a clock, see [Drawn bone with render interpolation](#drawn-bone-with-render-interpolation)) reduced to the followed channels, times the world matrix of the mesh. `Position` is its world translation, so a sprite under it is drawn at the bone. The matrices are computed when read and allocate nothing.
- The parent must be a `SkinnedMeshComponent`: otherwise `InitializeWithWorld` throws an `InvalidOperationException` naming the component and the entity.
- A bone that is not in the skeleton writes one error per skeleton and the attachment follows the mesh alone. A mesh without an animated pose (no clip) writes one warning and the attachment follows the mesh alone. `Status` tells what the last matrix read followed (`FollowingBone`, `NoPose`, `UnknownBone`, `NotUnderSkinnedMesh`).
- The bone is found again when the skeleton of the pose changes (another model set on the mesh).
- `SkinnedMeshComponent.Draw` draws its child components, so a model under an attachment is drawn.
- `Position` and the three world matrices include the bone. `Orientation` is the rotation of `WorldMatrixNoScale` ([ADR-0428](../decisions/0428-the-world-orientation-of-a-scene-component-is-the-rotation-of-its-world-matrix.md)), so it includes the bone rotation when `follow_rotation` is true. `Scale`, of the attachment and of what is under it, is the length each axis is drawn with, so it includes the bone scale when `follow_scale` is true ([ADR-0547](../decisions/0547-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md)). `Position`, `Orientation` and `Scale` can be written and read back: a write goes through the bone. A write of `Position` changes nothing when the bone or the mesh has a zero scale, and a write of `Scale` leaves an axis they crush.
- The sign of `Scale` is, on each axis, the product of the signs of the local scale and of the parent scales. The bone counts for its size only: a clip that gives a bone a negative scale mirrors the matrix, not `Scale`, so an animated sprite under it is not flipped.
- `Position` and `Scale` depend on the pose at the time of the read: read before the mesh updates, they give the bone of the previous frame. The physics bodies keep the size set on their own component, whatever the scale of the bone.
- Reading `Scale` under an attachment computes a world matrix, so it costs more than elsewhere (about 70 ns against 13 to 28 ns on one PC, up to 210 ns under a world rule): keep the value in a variable when a loop needs it several times.

### Rotation and scale in world space

`absolute_rotation` and `absolute_scale` (`AbsoluteRotation`, `AbsoluteScale`), `false` by default, like Unreal's `bAbsoluteRotation` and `bAbsoluteScale` (ADR-0402), let the attachment follow the position of the bone while its rotation or its scale is taken in world space: a sprite held in a hand that keeps facing the same way while the character turns, an offset written in world axes.

```json
{
  "type": "BoneAttachmentComponent",
  "name": "HeldItem",
  "bone_name": "HandR",
  "absolute_rotation": true,
  "absolute_scale": true
}
```

- With `absolute_rotation`, the world rotation of the attachment is its `LocalOrientation`: neither the bone, the mesh nor any parent of the mesh or of its entity turns it. With `absolute_scale`, its world scale is its `LocalScale`, and `Scale` reads and writes it exactly: a mesh scaled to 0.01 does not shrink what is under the attachment, an animated sprite included, and a mirrored mesh does not flip it.
- The position does not change: it is the one the attachment has without the rule, the bone in the current pose placed by the mesh, in all three world matrices (also `WorldMatrixNoScale`, which without the rule takes the translation of the chain without scale).
- Priority over `follow_*`: a channel in world space ignores its `follow_rotation` or `follow_scale` for the rotation or the scale of the attachment; that setting still chooses the frame of the local offset (`LocalPosition`), which is applied in the frame of the bone or of the mesh before the rule.
- A channel that is not in world space keeps the value of the chain: the rotation comes from the chain without scale, the scale from the decomposition of the chain with scale.
- What is under the attachment follows it as usual: a child component, or the root of a child entity that names it with `parent_attachment`, is placed in its frame, so its offset is in world axes and its rotation is a world rotation.
- With `absolute_rotation` alone, the size of the chain is kept but no mirror is passed on: a negative scale of the mesh or of the attachment does not flip an animated sprite under it. The `Scale` of the attachment itself keeps the sign of its `LocalScale`. A static sprite that faces the camera keeps its own rule and is still flipped by a mirror of the mesh ([ADR-0452](../decisions/0452-a-static-sprite-can-face-the-camera-of-each-view.md)).
- Without either key the matrices are computed as before. The editor writes both keys with the other serialized properties; a file without them loads without the rule. Reading the matrices allocates nothing.
- Limits: the decomposed scale of a chain that mixes rotation and non-uniform scale is not exact (shear); it is used only for a scale that is not in world space.

An entity follows an attachment of its parent entity with the optional key `parent_attachment` (`Entity.ParentAttachmentName` in code):

```json
{ "name": "Lantern", "parent_attachment": "RightHand", "root_component": { } }
```

- The name is resolved when the entity enters the world, before its components: the first `BoneAttachmentComponent` of that name in the root component tree of the parent, then in its other components. No parent, or no attachment of that name, fails the entry with an `InvalidOperationException` naming the entity and the attachment (the world logs it and rolls the entry back, ADR-0251). A value that is not a string throws an `InvalidDataException` at load.
- The components of the entity are then placed by the attachment instead of the root of the parent; every other rule of the parent space is unchanged. Without the key, nothing changes. Changing the parent drops the resolved attachment.
- The editor writes the key only when it is set; the Inspector does not show it.
- The attachment is resolved at entry only. Setting `ParentAttachmentName` after the entity entered, or removing the attachment from the parent, is not checked: the entity falls back to the root of its parent, or keeps the removed component, until its next entry.
- What the child entity holds under its root component follows too: the attachment enters its chain once, through the root ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- What goes up the hierarchy goes through the attachment ([ADR-0547](../decisions/0547-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md)): the texel grid of `screen_texel_snap`, the render clock of an effect anchor or of an entity followed by a camera track, the gizmo of the editor. `BindDrawnJointXZ` refuses a mesh at the root of an entity placed by an attachment of the source.

### Drawn bone with render interpolation

With a render interpolation clock on the root of the mesh's entity ([render-interpolation.md](render-interpolation.md), ADR-0350), the attachment reads two different bones ([ADR-0413](../decisions/0413-a-bone-attachment-follows-the-drawn-pose-of-its-mesh.md)):

- Inside the render scope of that clock, the bone of the drawn pose, read with `SkinnedMeshComponent.TryGetDrawnJoint`: the joint the palette of the mesh is skinned from. With the interpolated world matrix of the mesh, what is under the attachment (child components, a child entity that names it, the world-space rule) is drawn in the drawn hand at every `Alpha`, with deferred or synchronous capture.
- Outside the scope (updates, physics steps, audio, cutscenes, effects in logic), the bone of the logic pose, `CurrentModelPose`, as without a clock. Code that needs the exact logic bone reads it outside `Draw`; there is no separate logic getter.
- Fallback: inside the scope, when no drawn joint can be read (synchronous capture before the first render pose, an animation runtime that is not the one of the current model), the attachment takes the logic bone, with no error and no warning; `Status` stays `FollowingBone`.
- Without a clock, or inside the scope of another clock only, nothing changes. There is no setting and no serialized key. Reading inside the scope allocates nothing once the render pose exists.

Entry in the world: `SkinnedMeshComponent.InitializeWithWorld` acquires its model by `SkinnedMeshAssetId` and creates its animation runtime, and so its pose, before its child components enter. An attachment loaded with the world finds the pose at its entry and writes no "no animated pose" warning. Another asset chosen on a mesh already in a world ([ADR-0533](../decisions/0533-a-model-chosen-in-a-world-is-loaded-at-once.md)) changes the pose; its child components do not enter again.

Update order: outside the render scope, the matrices are read from the logic pose of the mesh at the time of the read; a draw sees the pose of the frame, or the drawn pose inside the scope of the mesh's clock. A component that reads an attachment matrix in its own `Update` before the `Update` of the mesh reads the pose of the previous frame; the update order is not changed for attachments.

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
