# Animation 2D

> **Status:** Implemented
> **Verified against:** `bbb01da66`
> **Verification:** code, manual check missing
> **Summary:** How to play composed 2D animations in a game: the `.anim2d` asset (parts, tracks, events, collision keyframes), the `AnimatedSpriteComponent` that plays it, `Once` and `Loop` playback, the events and notifications it raises, the collision volumes driven by the animation, the free-quad corner track and the logical clock of animation ends. The file format keys are in the linked format reference.
> **Code:** `CasaEngine/Framework/Assets/Animations/Animation2d*.cs`, `AnimationType.cs`, `AnimationClipAsset.cs` (`AnimationEventAsset`), `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `CasaEngine/Framework/Configuration/Constants.cs` (`Animation2d`)

## Objective

An animation 2D is a clip stored as a `.anim2d` asset. It moves, shows, hides, flips and swaps the sprites of one or more parts over time, raises named events, and can switch sets of collision volumes on and off. An `AnimatedSpriteComponent` plays the clip on an entity and draws its parts.

The requirements of the behaviour are in the [animation2d spec](../../openspec/specs/animation2d/spec.md); this page does not copy them. The keys of the file, the load rules and the sampler rules are in the format reference [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md); this page links it instead of repeating it. The internals are in [the architecture document](../architecture/animation2d.md).

## Concepts

- **`Animation2dData`** (`Animation2dData.cs`): the clip, an `ObjectBase` with `Id` and `Name`. It holds `AnimationType` (`Once` by default), `Parts`, `Tracks`, `Events` and `CollisionKeyframes`. The extension is `.anim2d` (`Constants.FileNameExtensions.Animation2d`).
- **Part** (`Animation2dPartData`): one sprite slot of the clip, named by a string `Id`. It has default values: sprite, position, rotation, draw order, visibility, flips.
- **Track** (`Animation2dTrackData`): the keyframes of one property of one part (`TargetPartId`). The properties are `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation` and `Corners`; there is no scale track. Each property has its own keyframe list (`SpriteKeyframes`, `PositionKeyframes`, and so on).
- **Step sampling.** Interpolation is `Step`, the only mode that exists: at time `t` the last keyframe whose time is at or before `t` applies, and before the first keyframe the part keeps its default value.
- **Event** (`AnimationEventAsset`): a time, a name, an optional sprite asset id and an optional target part id.
- **Collision keyframe** (`Animation2dCollisionKeyframeData`): a time and a set of `ColliderFixture`. The set is active from its time until the next keyframe; nothing is active before the first.
- **Clip duration**: the time of the last keyframe of any track, any event or any collision keyframe (`Animation2dData.GetDurationSeconds`). Times are in seconds.
- **`Animation2d`**: a thin wrapper that holds one `Animation2dData`. `AnimatedSpriteComponent.Animations` is a list of them.
- **Composition sampler** (`Animation2dCompositionSampler`): the object that holds the current time of one clip and the sampled state of its parts (`Animation2dCompositionRuntimeState`). The component owns one sampler per registered animation.

## Features

### Parts and composition

Each sample starts from the default values of every part, then applies every track whose target part exists (a track that targets an unknown part is skipped without a message). Parts are drawn by `DrawOrder` ascending; equal draw orders keep the order of the parts in the file.

### Playback: `Once` and `Loop`

`Once` is the default. A `Once` clip stops at its duration and is declared finished; a clip of duration 0 or less is finished at once. A `Loop` clip wraps its time modulo the duration and is never finished. `AnimationType` also declares `PingPong`, which the runtime plays like `Once` (see [Limitations](#limitations)).

An old file without `animation_type` that holds an event named `restart` loads as `Loop`, and the event is dropped (details in the format reference).

### Events and notifications

`AnimatedSpriteComponent` raises three C# events:

- `AnimationEventTriggered` (`EventHandler<AnimationEventAsset>`): an authored event crossed by a normal update. An event fires when `previous time < event time <= new time`. An event at 0 s fires once at the first update after the animation is started or restarted, and once each time a loop returns to its start. A `Seek` fires none, and neither does a start later than 0 (`PlayAnimation` with `startSeconds`).
- `AnimationFinished` (`EventHandler<Animation2d>`): a `Once` animation reached its end.
- `AnimationLooped` (`EventHandler<Animation2d>`): one raise per turn of a `Loop` animation.

The three are raised only when the world execution policy allows gameplay notifications (`GameplayExecutionPolicy.RaiseGameplayNotifications`). The update itself is skipped when the policy sets `UpdateAnimatedSprites` to false.

Events of one update fire in the order of the clip's event list, which is sorted by target part, then time, then name; two events of different parts in one long step may fire out of time order.

### Collision keyframes

When the clip has collision keyframes, the component keeps the ghost bodies of the active keyframe in the physics world, and swaps them when the time passes the next keyframe. The bodies are built once per keyframe and reused. The volumes are in the logical space, not in the rendered one: a component that is not the root has them where it is drawn, without any rotation and without the pixel snap of a `RenderProjectionComponent`; under a projection that renders in another space (`TopDownElevation`) they stay on the entity root. Their size and the offset of their centres follow the `LocalScale` of the root, not the scale of the component. The image of an animated sprite does not turn with its component, but the volumes of a turned root sprite do ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). A fixture that names no collision profile is a trigger. `CreatePhysicsForEachFrame` (default `true`) turns the feature off when set to `false`. See [physics-and-collision.md](physics-and-collision.md) for the profiles and the physics world.

### Corner track and PSX quads

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free four-vertex textured quad, `POLY_FT4`, and the semi-transparency modes of the PS1 GPU). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

A part whose `Corners` track is active is drawn as a free quad, not as a rectangle: four corner offsets in pixels (y up) from the part position, and a source offset that moves the sprite window. A disabled or absent key puts the part back to a rectangle. For a quad part the rotation and flips of the part and the `SpriteEffect` of the component are ignored. The track has no editor in the timeline; it exists in files that were imported. A sprite that carries a PSX semi-transparency mode keeps it when drawn by a part only if the entity has a `DepthSortable2DComponent`; without that component the part is drawn opaque, whether it is a rectangle or a quad (`AnimatedSpriteComponent.DrawComposedAnimation` and `DrawCornerQuad`; the code comment says the z-order path stays opaque). Whether this is intended is a question for the author. The key fields are in the format reference; the drawing rules are in [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md) and [ADR-0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md).

### Logical clock of animation ends

> **PSX imitation:** this feature reproduces a behaviour of the original game (the fixed 50 Hz integer tick of the Alundra port). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

By default the end of an animation is raised by the real-time update. A game that simulates on a fixed integer tick can turn on a second clock: `SetLogicalTickRate(ticksPerSecond)` (0 turns it off, the default) and then `AdvanceLogicalTicks(ticks)` from its own tick. While the clock is on, only `AdvanceLogicalTicks` raises `AnimationFinished` and `AnimationLooped`, at the exact tick. Images, bounds, collision keyframes and authored events stay on real time, so the two clocks can differ by about one tick.

- The duration in ticks is 0 when the clip duration is 0 or less, else `max(1, duration * rate)` rounded half away from zero.
- A `Once` finishes on the `D`-th advance after a reset; a `Loop` turns on every `D`-th advance.
- The clock resets on `SetCurrentAnimation` when it resets the sampler, on `InitializeWithWorld` and on a change of rate. `SeekCurrentAnimation` re-aligns the tick and raises nothing.
- `AdvanceLogicalTicks` returns the ticks applied, fewer than asked when a handler changed the animation. It throws `InvalidOperationException` when the rate is 0 and `ArgumentOutOfRangeException` for a negative count.
- `IsPlaybackPaused` and the execution policy do not stop the logical advance.
- Read-only state: `LogicalTickRate`, `LogicalTick`, `LogicalDurationTicks`, `IsLogicalEndReached`, `CompletedLoopCount`. The rule is in [ADR-0046](../decisions/0046-a-logical-tick-clock-for-2d-animation-ends.md).

### Bounds

`GetBoundingBox` returns the box of the visible parts of the current pose (`Animation2dBoundsCalculator`, from the sprite size and origin, or from the corners of a quad part), transformed by the component. With no visible part it returns a unit box around the component.

## Prerequisites

- The `.anim2d` file and the `.sprite` assets that its parts and sprite tracks name are in the asset catalog. The component resolves each sprite id through the asset content manager and holds it by counted handle ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)); handles are given back on `Detach` and when the component re-enters a world.
- A `SpriteRendererComponent` game component in the game (the component asks the game for it in `InitializeWithWorld`).
- Optional: a `DepthSortable2DComponent` on the same entity for keyed draw order and for the PSX semi-transparency mode of the sprites of the parts (without it the parts are drawn opaque; see [sprites.md](sprites.md)); a physics world for collision keyframes.
- Sprite assets are described in [sprites.md](sprites.md).

## Configuration

`AnimatedSpriteComponent` is serialized with eight keys of its own, next to the scene component keys (`Load`): `color`, `sprite_effect`, `animations`, a list of animation asset ids, the optional `directional_animations`, a list of sets with one animation per angle around the entity (see [directional-animations.md](directional-animations.md)), the optional `orientation_mode`, which keeps the sprite in the xy plane or makes it face the camera (absent for `World`, the default, where it follows its entity; see [oriented-sprites.md](oriented-sprites.md#orientation-modes)), and the optional `depth_offset`, which brings it nearer to the camera for the depth test in every mode but `Planar` (absent for 0; see [oriented-sprites.md](oriented-sprites.md#depth-offset)). The optional `blend_mode` and `translucent` choose [how the sprite blends](#blending). `CreatePhysicsForEachFrame`, the logical tick rate and the pause flag are not serialized.

Excerpt of the root component of `Projects/RPGDemo/Entities/animation2d_composed_sample.entity`:

```json
"color": { "r": 255, "g": 255, "b": 255, "a": 255 },
"sprite_effect": "None",
"orientation_mode": "Planar",
"animations": [ "8f85a801-6fe3-4773-b64a-b2ff1b729c8b" ]
```

The `.anim2d` format has its own reference: [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md).

## Required components

`AnimatedSpriteComponent` is a `SceneComponent`, normally the root component of its entity. It implements `ICollideableComponent`, `IComponentDrawable`, `IBoundingBoxable` and `IConditionalEntityUpdateSource`; under a conditional entity update policy it updates only when it has a current animation and the world policy allows animated sprites (`ShouldUpdateWhenConditional`).

The example entity above adds a `DepthSortable2DComponent` (`render_pass` `YSortedWorld`, `sort_mode` `TopDownYUp`). With it, parts are drawn with a sort key built from the component position, and `DrawOrder` and the part index arbitrate inside the entity. Without it, in the `World` mode and the two that face the camera, the parts share the Z of the component and follow `DrawOrder`, the highest in front; in the `Planar` mode, each part is drawn at `Position.Z - DrawOrder * 0.0001 - index * 0.000001` and the sprite renderer orders by z. Without the component, the parts are drawn opaque in every mode: the PSX semi-transparency mode of their sprites is not passed on.

`AnimatedSpriteComponent.Draw` does not draw the children of the component: see [Limitations](#limitations).

## Visible lifecycle

1. Load: `animations` ids are read; nothing is acquired yet.
2. `InitializeWithWorld`: the component clears its animations, acquires each `Animation2dData` by id, registers the animations added by code, caches the sprites of every part and sprite track, builds one sampler per animation and makes the first animation current (with a reset).
3. `Update(elapsedTime)`: the sampler advances, the current sprite and the collision keyframe are refreshed, then `AnimationFinished` and `AnimationLooped` are raised if the logical clock is off. Children are then updated (not when the world policy sets `UpdateAnimatedSprites` to false: see D22 in [Limitations](#limitations)).
4. `Draw`: each visible part of the current pose is queued in the sprite renderer, sorted by draw order.
5. `OnDisable` destroys the collision bodies; `OnEnable` samples them again. `Detach` destroys the bodies and gives back the sprite and animation handles.

`SetCurrentAnimation` (by `Animation2d`, index or name) resets the clip, unless the new animation has the same `Name` as the current one: then it does nothing, or resets only when `forceReset` is true. `SeekCurrentAnimation(time)` moves the time without any event.

## Blending

`AnimatedSpriteComponent` blends with what is behind it as a [static sprite](static-sprite-component.md#translucent-sprites) does ([ADR-0471](../decisions/0471-an-animated-sprite-blends-as-a-static-one.md)). The settings hold for all the parts of the animation, in every orientation mode, and for the directional animations.

| Property | Key | Default | Meaning |
|---|---|---|---|
| `BlendMode` | `blend_mode` | `Opaque` | Exact name of `SpriteBlendMode`: `Opaque`, `AlphaBlend`, `Additive`, `Subtractive`. |
| `Translucent` | `translucent` | `false` | The sprite is drawn after the opaque ones, the farthest first, and tests depth without writing it. |

A flame, a glow or an afterimage needs both:

```csharp
flame.BlendMode = SpriteBlendMode.Additive;
flame.Translucent = true;
```

```json
"blend_mode": "Additive",
"translucent": true
```

- The two settings are independent. `Additive` alone still writes depth, so the sprite can hide an effect drawn later behind it.
- `AlphaBlend` uses the alpha of the texture and of `Color`. `Additive` and `Subtractive` ignore it: darken `Color` to fade such a sprite out.
- A mode other than `Opaque` replaces the per-texel semi-transparency of the sprites of the animation ([sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md)).
- `Translucent` has no effect on a sprite sorted by a `DepthSortable2DComponent`.
- The parts blend one after the other: where two additive parts overlap, both are added.
- A key is written only when it differs from its default. Another value fails the load with an `InvalidDataException` that names the component, the key and the value. In the editor, the Inspector shows both, with undo.

`Projects/OrientedSpriteSample` shows an opaque, an alpha blended and an additive figure in `BlendWorld.world`.

## C# usage

Namespaces: `CasaEngine.Framework.Scene.Entities.Components` for the component, `CasaEngine.Framework.Assets.Animations` for the data.

Register animations loaded as assets (from `CasaEngine.Demos/Demos/TileMapDemo.cs`, `Initialize`; the loading loop is the `LoadAnimations` method of that file):

```csharp
var animatedSprite = new AnimatedSpriteComponent();
entity.RootComponent = animatedSprite;
foreach (var animation in animations)
{
    animatedSprite.AddAnimation(new Animation2d(animation));
}
```

Switch animation by name (from `CasaEngine.Demos/PlayerComponent.cs`):

```csharp
_animatedSpriteComponent.SetCurrentAnimation("swordman_stand_right", true);
```

`SetCurrentAnimation(string, bool)` looks among the plain animations, then among the directional animations, and returns `false` when none has that name. For an animation loaded by the asset content manager, the name compared is the catalog name of the asset, which replaces the `name` key of the file (`AssetContentManager`, `gameObject.Name = assetInfo.Name`). The members `AnimationFinished`, `AnimationLooped`, `AnimationEventTriggered`, `SetLogicalTickRate`, `AdvanceLogicalTicks`, `SeekCurrentAnimation`, `IsPlaybackPaused` and `CurrentAnimationTimeSeconds` are public; their behaviour is described above and exercised by `CasaEngine.Tests/Animation/AnimatedSpriteLogicalEndClockTests.cs` and `Animation2dCompositionSamplerLoopWrapTests.cs`. `IsPlaybackPaused`, when true, stops the sampler, the current sprite, the collision timeline and the real-time end notifications; the children of the component are still updated. No snippet for them is given here: none comes from compiled demo code.

Play an animation with options, for this playback only (ADR-0477):

```csharp
// Once, twice as fast, from 0.25 s; false when the component has no animation of this name.
animatedSprite.PlayAnimation("greet", loop: false, speed: 2f, startSeconds: 0.25f);
```

- `PlayAnimation(name, loop, speed, startSeconds)` always restarts the animation and resumes a paused one. `loop` null follows the asset; `false` on a looping asset holds its last image. The next `SetCurrentAnimation` that starts an animation goes back to the loop of the asset and speed 1.
- With `SetLogicalTickRate` on, an option other than its default raises an `InvalidOperationException`: that clock follows the asset alone.
- `StartTint(color, seconds)` moves `Color` linearly to its target, even while the animation is paused; `StopTint()` keeps the colour reached.
- A cutscene does both from data with `PlaySpriteAnimation` and `TintSprite` ([reference](cutscene_commandes_sequentielles_async_coroutine.md)).

## Verified examples

The demo run and the test run below were made at `3488c77ec`, before the merge of origin/main; they were not repeated on the merged code.

- `TileMapDemo` ("Tile map demo" in `CasaEngine.Demos`) registers every `.anim2d` of the catalog on the entity `Link`, and `PlayerComponent` switches animations by name. It was started on a copy of the built demo folder (`CASAENGINE_START_DEMO="Tile map demo"`, capture after 4 s): the demo ran and the animated character was drawn, partly behind the HUD window. No capture of it is kept, because the character is too small and half hidden to illustrate the page.
- Tests, run with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~Animation2d|FullyQualifiedName~AnimatedSprite|FullyQualifiedName~RpgDemoCollisionKeyframes"`: 117 passed, 0 failed. They cover the sampler (wrap, authoring data, corner track), the collision timeline, the logical clock, world initialisation and the composed sort key. The editor was not opened for this page.

## Editor integration

`.anim2d` assets are authored in the Animation2D panels of the editor ("Animation2D Timeline" and the Animation2D inspector). The editor guide for 2D animation is [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md). The tutorial is [animation2d.md](../tutorials/animation2d.md). The panels do not show the collision keyframes; an edit, its undo and redo, and a save keep them (`Animation2dAssetInspectorPanel.SerializeAnimationData` goes through `EditorAssetWriterService.TrySerializeAsset`, and `EditorAssetJsonSerializer.SaveAnimation2dData` writes `collision_keyframes`).

## Constraints

- Times are in seconds, as floats; the clip duration is the largest keyframe, event or collision time.
- Keyframes of a track must be in ascending time order in the file. The loader does not sort them (only events and collision keyframes are sorted).
- Part ids are strings, unique per clip; tracks and events refer to them by `target_part_id`. The loader does not reject an unknown target.
- Only `Step` interpolation exists.
- Positions of parts are in pixels, y up, scaled by the entity scale. The draw reads the `Position` and `Scale` of the component only.
- Sprite ids of parts and sprite tracks must exist in the catalog (`Guid.Empty` means no sprite).
- The component must be in a world before it plays: samplers and sprites are built in `InitializeWithWorld`.

## Limitations

The defects below come from the [review](../audits/retrodoc-review-animation2d.md); this page corrects none of them.

- **D2.** A `Once` clip whose time lands exactly on its duration is not finished yet: `Animation2dCompositionSampler.Update` tests `CurrentTime > DurationSeconds`, so the end comes on the next update with a positive step. `Seek` tests `>=`.
- **D3.** `DrawComposedAnimation` writes an error to the log on every frame for each visible part whose sprite is not resolved, including a part with no sprite (`Guid.Empty`).
- **D5.** A collision keyframe with a fixture without a shape, or naming an unknown collision profile, throws from `Update` the first time the time reaches that keyframe. The keyframe then stays without volume while it remains the active one; when the time comes back to it (a loop, a seek, a reset), the bodies are built again and it throws again.
- **D6.** Track keyframes out of order give a wrong duration (the last keyframe of the list, not the largest) and a wrong sampled value, with no message.
- **D7.** An animation asset id that cannot be acquired makes `InitializeWithWorld` throw, whereas a missing sprite is logged and skipped.
- **D8.** `Update` reads `World.ExecutionPolicy` without a null check, which other members of the component have.
- **D9.** `SetCurrentAnimation(Animation2d, bool)` compares animations by `Name`: two different animations with the same name cannot replace each other, and a null argument raises a `NullReferenceException`.
- **D10.** `AnimationType.PingPong` is accepted and saved, but played as `Once`.
- **D11.** `AnimatedSpriteComponent.Load` throws a `NullReferenceException` when `animations` or `color` is missing, and a second `Load` appends the ids again.
- **D12.** `lane_id` is read but not written by the asset save, so a distinct `lane_id` does not survive an editor save (see the format reference). The undo snapshot of the editor panel keeps it; the disk writer does not.
- **D13.** A numeric value for `property` or `interpolation` loads, then throws at the registration of the animation, not at the load of the asset.
- **D15.** `Seek(Duration)` on a `Loop` clip shows the state of the last key until the next update; a test fixes that behaviour. The spec text may say the opposite; this is a question for the author.
- **D16.** `AnimatedSpriteComponent.Draw` does not call `base.Draw`: a child component of an animated sprite is not drawn.
- **D17.** Events of one step fire in list order (part, then time), not global time order.
- **D19.** `Animation2d.Initialize` and `Animation2d.Reset` have empty bodies, and the class `AnimationData` has no user.
- **D21.** `CreatePhysicsForEachFrame` is public but not saved or loaded; the value is not persisted (neither saved nor loaded).
- **D22.** `AnimatedSpriteComponent.Update` returns before `base.Update` when the world execution policy sets `UpdateAnimatedSprites` to false: the child components of the animated sprite are not updated and its world matrix cache is not refreshed. The pause (`IsPlaybackPaused`) does not have this effect. See [the review](../audits/retrodoc-review-animation2d.md), D22.
- A sprite with a PSX semi-transparency mode is drawn opaque by a part when the entity has no `DepthSortable2DComponent` (see [Corner track and PSX quads](#corner-track-and-psx-quads)); whether this is intended is a question for the author.
- The `Corners` track has no editor in the timeline: it exists only in imported files.
- The collision keyframes are not shown or editable in the Animation2D panels.
- Not verified: the Animation2D panels were not opened for this page. That an edit and a save keep the collision keyframes was read in the code; a test covers it (`Collision_Timeline_Survives_Inspector_History_And_Save_Reopen` in `CasaEngine.Tests/Editor/Inspector/Animation2dInspectorPanelTests.cs`), but it was not run for this page.

## Performance

- The update and draw paths follow the engine hot-path rules in most places: the sampler reuses its runtime state, the collision bodies are built once per keyframe and swapped, and `AdvanceLogicalTicks` allocates nothing (field-only state, a loop over ticks).
- `DrawComposedAnimation` formats a log string on each frame for each unresolved part (D3) and allocates nothing otherwise on the code read.
- The part draw order is sorted with a cached comparer on each sample.
- No measure was taken for this page.

## Common errors

- Keyframes not in ascending time order: no message, wrong result (D6).
- A part with no sprite, or a sprite missing from the catalog: an error line in the log every frame (D3); a missing sprite at load time is logged once (`can't resolve sprite`).
- A collision fixture without a shape or with an unknown profile name: exception during `Update` (D5).
- `AdvanceLogicalTicks` before `SetLogicalTickRate`: `InvalidOperationException`.
- A negative tick count or tick rate: `ArgumentOutOfRangeException`.
- An asset file that cannot be parsed: `AssetLoader<T>` logs `Can't load asset <file>` and returns null, and `AssetContentManager` then throws `InvalidOperationException` (`IAssetLoader can't load <file>`), which comes out of `InitializeWithWorld` (D7).
- `PingPong` expecting a back-and-forth: it plays as `Once` (D10).

## Links

- Spec: [animation2d](../../openspec/specs/animation2d/spec.md).
- One view per angle around the entity: [directional-animations.md](directional-animations.md).
- Format reference: [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md).
- Architecture: [animation2d.md](../architecture/animation2d.md).
- Editor guide: [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md). Tutorial: [animation2d.md](../tutorials/animation2d.md).
- Sprites: [sprites.md](sprites.md), [static-sprite-component.md](static-sprite-component.md), [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md). Physics: [physics-and-collision.md](physics-and-collision.md).
- ADR: [0046](../decisions/0046-a-logical-tick-clock-for-2d-animation-ends.md), [0051](../decisions/0051-psx-semi-transparency-of-sprites-as-two-disjoint-passes.md), [0068](../decisions/0068-free-psx-quads-draw-at-the-screen-resolution.md), [0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md).
- Review: [retrodoc-review-animation2d.md](../audits/retrodoc-review-animation2d.md).
