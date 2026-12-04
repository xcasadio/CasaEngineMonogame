# Skinned mesh: vertex colours, meshes without texture, step animation and playback control

> **Status:** Implemented
> **Verified against:** `c164e603`
> **Summary:** How `SkinnedMeshComponent` draws rigid-part characters (vertex colour, meshes without texture) and how its animation is played: step interpolation and playback control.
> **Code:** `SkinnedMeshComponent`, `SkinnedMeshRendererComponent`, `GltfRiggedModelReader`, `skinEffect.fx`, `AnimationClipAsset`, `AnimationInterpolationMode`

How a `SkinnedMeshComponent` draws a character made of rigid parts (every vertex follows one bone, most meshes without a texture, the colour coming from the vertices) and how its animation is played. Decisions: ADR-0157 (colour and texture), ADR-0158 (step tracks and `.skeletonAnim`), ADR-0159 (playback control and signals).

## Vertex colour and meshes without texture

- `COLOR_0` of a glTF file is linear. `GltfRiggedModelReader` encodes its RGB to a display colour with `ColorSpace.Encode` (`c ^ (1 / 2.2)`, alpha unchanged) and stores it in the vertex; a mesh without `COLOR_0` gets opaque white.
- `skinEffect.fx` multiplies the vertex colour by the bound material colour and texture in the four draw techniques (Blinn-Phong and PBR, linear blend and dual quaternion). Vertex alpha participates in imported `MASK` and `BLEND` coverage, including the scene depth and shadow masks.
- A mesh without a base colour texture is drawn with a 1x1 white texture owned by `SkinnedMeshRendererComponent` (created in `LoadContent`, disposed in `UnloadContent`).
- Lighting is the one of the engine: directional, point and spot lights of the world and its ambient. There is no unlit mode.

The loader retains glTF material properties, but the default renderer currently uses their alpha coverage and double-sided flag only; it does not yet shade with the imported PBR factors and textures. A script can set `SkinnedMeshComponent.Material` or `PbrMaterial` as before. Transparency, override rules and sorting limits are described in [pbr-rendering.md](pbr-rendering.md#transparency).

## Step interpolation

An animation track carries an `AnimationInterpolationMode` per channel (translation, rotation, scale): `Linear` (default) or `Step`. A step track holds the value of a key until the next key, and takes a key's value at its exact instant; in a loop, the last key is held until the end of the period (see [animation-clip-loop-period.md](animation-clip-loop-period.md)), then the first key comes back.

- glTF: a `STEP` channel gives a `Step` track, `LINEAR` a linear track. `CUBICSPLINE` is not supported: its key values are played linearly, with one warning per model load.
- `.skeletonAnim`: optional keys `translation_interpolation`, `rotation_interpolation` and `scale_interpolation` on a joint track, written as `"step"` only for a step channel. A missing key means linear; an unknown value logs a warning (clip, joint, channel) and is read as linear. 
  > **Unverified:** the claim that an older engine ignores the keys and plays the clip linearly concerns past engine versions; the current reader only reads them as above.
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
