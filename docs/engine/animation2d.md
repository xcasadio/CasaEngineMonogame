# Animation 2D

> **Status:** Implemented
> **Verified against:** `bbb01da66`; the choice of an animation by itself against `91dfda85c` + this change (code, tests); the unknown collision profile against `7eaf7931f` with the change that adds the fallback; the report of a missing part sprite against `3103c90a1` with the change that limits it; the sort of the track keyframes at load against `d91ee5848` with the change that adds it; the end of a `Once` clip on its exact duration against `89e086104` with the change that fixes it; the saved component settings against `221e27347` + this change; the lane of a track in the asset save against `7f6b0ec3e` + this change (tests)
> **Verification:** code, manual check missing
> **Summary:** How to play composed 2D animations in a game: the `.anim2d` asset (parts, tracks, events, collision keyframes), the `AnimatedSpriteComponent` that plays it, `Once`, `Loop` and `PingPong` playback, the events and notifications it raises, the collision volumes driven by the animation, the free-quad corner track and the logical clock of animation ends. The file format keys are in the linked format reference.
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

### Playback: `Once`, `Loop` and `PingPong`

`Once` is the default. A `Once` clip stops at its duration and is declared finished on the update that reaches it; a clip of duration 0 or less is finished at once. A `Loop` clip wraps its time modulo the duration and is never finished.

A `PingPong` clip plays forward to its duration then backward to 0, without end: one period is twice the duration, and `CurrentAnimationTimeSeconds` is the time of the clip, which goes back down on the way back. An event is raised on the way forth and on the way back, and once only at each of the two turn points (0 s and the duration); the way back raises the events of a step in the reverse order of the list. `AnimationLooped` is raised once at the end of each period. `Seek` takes an elapsed time: past the duration it lands on the way back ([ADR-0580](../decisions/0580-a-pingpong-2d-animation-goes-forth-and-back.md)).

An old file without `animation_type` that holds an event named `restart` loads as `Loop`, and the event is dropped (details in the format reference).

### Events and notifications

`AnimatedSpriteComponent` raises three C# events:

- `AnimationEventTriggered` (`EventHandler<AnimationEventAsset>`): an authored event crossed by a normal update. An event fires when `previous time < event time <= new time`. An event at 0 s fires once at the first update after the animation is started or restarted, and once each time a loop returns to its start. A `Seek` fires none, and neither does a start moved later than 0 by `SeekCurrentAnimation` ([ADR-0617](../decisions/0617-an-event-at-time-zero-fires.md)).
- `AnimationFinished` (`EventHandler<Animation2d>`): a `Once` animation reached its end.
- `AnimationLooped` (`EventHandler<Animation2d>`): one raise per turn of a `Loop` animation, and one per period of a `PingPong`.

The three are raised only when the world execution policy allows gameplay notifications (`GameplayExecutionPolicy.RaiseGameplayNotifications`). The update itself is skipped when the policy sets `UpdateAnimatedSprites` to false.

Events of one update fire in the order of the clip's event list, which is sorted by target part, then time, then name; two events of different parts in one long step may fire out of time order.

### Collision keyframes

When the clip has collision keyframes, the component keeps the ghost bodies of the active keyframe in the physics world, and swaps them when the time passes the next keyframe. The bodies are built once per keyframe and reused. The volumes are in the logical space, not in the rendered one: a component that is not the root has them where it is drawn, without any rotation and without the pixel snap of a `RenderProjectionComponent`; under a projection that renders in another space (`TopDownElevation`) they stay on the entity root. Their size and the offset of their centres follow the `LocalScale` of the root without its sign, not the scale of the component. A component whose drawn scale is negative on X or Y has its volumes mirrored as its image, and under a mirroring parent the volumes of the root turn as the drawn matrix does; no volume has a body while the root scale is zero on an axis ([ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md)). A body keeps the size it was built at. The image of an animated sprite does not turn with its component, but the volumes of a turned root sprite do ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). A fixture that names no collision profile is a trigger. `CreatePhysicsForEachFrame` (default `true`) turns the feature off when set to `false`. See [physics-and-collision.md](physics-and-collision.md) for the profiles and the physics world.

### Corner track and PSX quads

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free four-vertex textured quad, `POLY_FT4`, and the semi-transparency modes of the PS1 GPU). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

A part whose `Corners` track is active is drawn as a free quad, not as a rectangle: four corner offsets in pixels (y up) from the part position, and a source offset that moves the sprite window. A disabled or absent key puts the part back to a rectangle. For a quad part the rotation and flips of the part and the `SpriteEffect` of the component are ignored. The track has no editor in the timeline; it exists in files that were imported. A sprite that carries a PSX semi-transparency mode keeps it when drawn by a part only if the entity has a `DepthSortable2DComponent`; without that component the part is drawn opaque, whether it is a rectangle or a quad (`AnimatedSpriteComponent.DrawComposedAnimation` and `DrawCornerQuad`; the code comment says the z-order path stays opaque). Whether this is intended is a question for the author. The key fields are in the format reference; the drawing rules are in [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md) and [ADR-0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md).

### Logical clock of animation ends

> **PSX imitation:** this feature reproduces a behaviour of the original game (the fixed 50 Hz integer tick of its port). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

By default the end of an animation is raised by the real-time update. A game that simulates on a fixed integer tick can turn on a second clock: `SetLogicalTickRate(ticksPerSecond)` (0 turns it off, the default) and then `AdvanceLogicalTicks(ticks)` from its own tick. While the clock is on, only `AdvanceLogicalTicks` raises `AnimationFinished` and `AnimationLooped`, at the exact tick. Images, bounds, collision keyframes and authored events stay on real time, so the two clocks can differ by about one tick.

- The duration in ticks is 0 when the clip duration is 0 or less, else `max(1, duration * rate)` rounded half away from zero.
- A `Once` finishes on the `D`-th advance after a reset; a `Loop` turns on every `D`-th advance. For a `PingPong`, `D` (`LogicalDurationTicks`) is twice the ticks of the duration, and a turn is a whole period.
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

`AnimatedSpriteComponent` is serialized with three keys of its own, next to the scene component keys (`Load`): `color`, `sprite_effect` and `animations`, a list of animation asset ids, plus `create_physics_for_each_frame` (a missing key keeps `true`). The logical tick rate and the pause flag are not serialized.

Excerpt of the root component of `Projects/RPGDemo/Entities/animation2d_composed_sample.entity`:

```json
"color": { "r": 255, "g": 255, "b": 255, "a": 255 },
"sprite_effect": "None",
"animations": [ "8f85a801-6fe3-4773-b64a-b2ff1b729c8b" ]
```

The `.anim2d` format has its own reference: [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md).

## Required components

`AnimatedSpriteComponent` is a `SceneComponent`, normally the root component of its entity. It implements `ICollideableComponent`, `IComponentDrawable`, `IBoundingBoxable` and `IConditionalEntityUpdateSource`; under a conditional entity update policy it updates only when it has a current animation and the world policy allows animated sprites (`ShouldUpdateWhenConditional`).

The example entity above adds a `DepthSortable2DComponent` (`render_pass` `YSortedWorld`, `sort_mode` `TopDownYUp`). With it, parts are drawn with a sort key built from the component position, and `DrawOrder` and the part index arbitrate inside the entity. Without it, each part is drawn at `Position.Z - DrawOrder * 0.0001 - index * 0.000001` and the sprite renderer orders by z. In that case the parts are drawn opaque: the PSX semi-transparency mode of their sprites is not passed on.

`AnimatedSpriteComponent.Draw` does not draw the children of the component: see [Limitations](#limitations).

## Visible lifecycle

1. Load: `animations` ids are read; nothing is acquired yet.
2. `InitializeWithWorld`: the component clears its animations, acquires each `Animation2dData` by id, registers the animations added by code, caches the sprites of every part and sprite track, builds one sampler per animation and makes the first animation current (with a reset).
3. `Update(elapsedTime)`: the sampler advances, the current sprite and the collision keyframe are refreshed, then `AnimationFinished` and `AnimationLooped` are raised if the logical clock is off. Children are then updated (not when the world policy sets `UpdateAnimatedSprites` to false: see D22 in [Limitations](#limitations)).
4. `Draw`: each visible part of the current pose is queued in the sprite renderer, sorted by draw order.
5. `OnDisable` destroys the collision bodies; `OnEnable` samples them again. `Detach` destroys the bodies and gives back the sprite and animation handles.

`SetCurrentAnimation` (by `Animation2d`, index or name) resets the clip, unless the new animation is the current one: then it does nothing, or resets only when `forceReset` is true. Two animations with the same `Name` are two animations; `SetCurrentAnimation(string, bool)` takes the first of them. `SeekCurrentAnimation(time)` moves the time without any event.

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

`SetCurrentAnimation(string, bool)` returns `false` when no registered animation has that name. For an animation loaded by the asset content manager, the name compared is the catalog name of the asset, which replaces the `name` key of the file (`AssetContentManager`, `gameObject.Name = assetInfo.Name`). The members `AnimationFinished`, `AnimationLooped`, `AnimationEventTriggered`, `SetLogicalTickRate`, `AdvanceLogicalTicks`, `SeekCurrentAnimation`, `IsPlaybackPaused` and `CurrentAnimationTimeSeconds` are public; their behaviour is described above and exercised by `CasaEngine.Tests/Animation/AnimatedSpriteLogicalEndClockTests.cs` and `Animation2dCompositionSamplerLoopWrapTests.cs`. `IsPlaybackPaused`, when true, stops the sampler, the current sprite, the collision timeline and the real-time end notifications; the children of the component are still updated. No snippet for them is given here: none comes from compiled demo code.

## Verified examples

The demo run and the test run below were made at `3488c77ec`, before the merge of origin/main; they were not repeated on the merged code.

- `TileMapDemo` ("Tile map demo" in `CasaEngine.Demos`) registers every `.anim2d` of the catalog on the entity `Link`, and `PlayerComponent` switches animations by name. It was started on a copy of the built demo folder (`CASAENGINE_START_DEMO="Tile map demo"`, capture after 4 s): the demo ran and the animated character was drawn, partly behind the HUD window. No capture of it is kept, because the character is too small and half hidden to illustrate the page.
- Tests, run with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~Animation2d|FullyQualifiedName~AnimatedSprite|FullyQualifiedName~RpgDemoCollisionKeyframes"`: 117 passed, 0 failed. They cover the sampler (wrap, authoring data, corner track), the collision timeline, the logical clock, world initialisation and the composed sort key. The editor was not opened for this page.

## Editor integration

`.anim2d` assets are authored in the Animation2D panels of the editor ("Animation2D Timeline" and the Animation2D inspector). The editor guide for 2D animation is [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md). The tutorial is [animation2d.md](../tutorials/animation2d.md). The panels do not show the collision keyframes; an edit, its undo and redo, and a save keep them (`Animation2dAssetInspectorPanel.SerializeAnimationData` goes through `EditorAssetWriterService.TrySerializeAsset`, and `EditorAssetJsonSerializer.SaveAnimation2dData` writes `collision_keyframes`).

## Constraints

- Times are in seconds, as floats; the clip duration is the largest keyframe, event or collision time.
- Keyframes of a track are expected in ascending time order. A track that is out of order is sorted at load (equal times keep their order), with one warning for the file.
- Part ids are strings, unique per clip; tracks and events refer to them by `target_part_id`. The loader does not reject an unknown target.
- Only `Step` interpolation exists.
- Positions of parts are in pixels, y up, scaled by the entity scale. The draw reads the `Position` and `Scale` of the component only. Under a single mirror the angle of a turned part is reversed, so the image is the mirror of the ordinary one.
- Sprite ids of parts and sprite tracks must exist in the catalog (`Guid.Empty` means no sprite).
- The component must be in a world before it plays: samplers and sprites are built in `InitializeWithWorld`.

## Limitations

The defects below come from the [review](../audits/retrodoc-review-animation2d.md); this page corrects none of them.

- **D5.** A collision keyframe with a fixture without a shape throws from `Update` the first time the time reaches that keyframe. The keyframe then stays without volume while it remains the active one; when the time comes back to it (a loop, a seek, a reset), the bodies are built again and it throws again. An unknown collision profile name no longer throws: the volume is a trigger and one warning names the animation and the profile.
- **D7.** An animation asset id that cannot be acquired makes `InitializeWithWorld` throw, whereas a missing sprite is logged and skipped.
- **D8.** `Update` reads `World.ExecutionPolicy` without a null check, which other members of the component have.
- **D9.** `SetCurrentAnimation(Animation2d, bool)` does not check its argument: a null one raises a `NullReferenceException` when an animation is current.
- **D11.** `AnimatedSpriteComponent.Load` throws a `NullReferenceException` when `animations` or `color` is missing, and a second `Load` appends the ids again.
- **D12.** Fixed: `lane_id` is written when it differs from the part of its track ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)).
- **D13.** A numeric value for `property` or `interpolation` loads, then throws at the registration of the animation, not at the load of the asset.
- **D15.** `Seek(Duration)` on a `Loop` clip shows the state of the last key until the next update; a test fixes that behaviour. The spec text may say the opposite; this is a question for the author.
- **D16.** `AnimatedSpriteComponent.Draw` does not call `base.Draw`: a child component of an animated sprite is not drawn.
- **D17.** Events of one step fire in list order (part, then time), not global time order.
- **D19.** `Animation2d.Initialize` and `Animation2d.Reset` have empty bodies, and the class `AnimationData` has no user.
- **D22.** `AnimatedSpriteComponent.Update` returns before `base.Update` when the world execution policy sets `UpdateAnimatedSprites` to false: the child components of the animated sprite are not updated and its world matrix cache is not refreshed. The pause (`IsPlaybackPaused`) does not have this effect. See [the review](../audits/retrodoc-review-animation2d.md), D22.
- A sprite with a PSX semi-transparency mode is drawn opaque by a part when the entity has no `DepthSortable2DComponent` (see [Corner track and PSX quads](#corner-track-and-psx-quads)); whether this is intended is a question for the author.
- The `Corners` track has no editor in the timeline: it exists only in imported files.
- The collision keyframes are not shown or editable in the Animation2D panels.
- Not verified: the Animation2D panels were not opened for this page. That an edit and a save keep the collision keyframes was read in the code; a test covers it (`Collision_Timeline_Survives_Inspector_History_And_Save_Reopen` in `CasaEngine.Tests/Editor/Inspector/Animation2dInspectorPanelTests.cs`), but it was not run for this page.

## Performance

- The update and draw paths follow the engine hot-path rules in most places: the sampler reuses its runtime state, the collision bodies are built once per keyframe and swapped, and `AdvanceLogicalTicks` allocates nothing (field-only state, a loop over ticks).
- `DrawComposedAnimation` allocates nothing on the code read, except the error string the first time a named sprite is missing.
- The part draw order is sorted with a cached comparer on each sample.
- No measure was taken for this page.

## Common errors

- Keyframes not in ascending time order: sorted at load, with one warning for the file.
- A part with no sprite: not drawn, without a message. A named sprite that cannot be found: one error in the log for each animation; a missing sprite at load time is also logged once (`can't resolve sprite`).
- A collision fixture without a shape: exception during `Update` (D5). An unknown profile name: trigger volume and one warning.
- `AdvanceLogicalTicks` before `SetLogicalTickRate`: `InvalidOperationException`.
- A negative tick count or tick rate: `ArgumentOutOfRangeException`.
- An asset file that cannot be parsed: `AssetLoader<T>` logs `Can't load asset <file>` and returns null, and `AssetContentManager` then throws `InvalidOperationException` (`IAssetLoader can't load <file>`), which comes out of `InitializeWithWorld` (D7).

## Links

- Spec: [animation2d](../../openspec/specs/animation2d/spec.md).
- Format reference: [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md).
- Architecture: [animation2d.md](../architecture/animation2d.md).
- Editor guide: [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md). Tutorial: [animation2d.md](../tutorials/animation2d.md).
- Sprites: [sprites.md](sprites.md), [static-sprite-component.md](static-sprite-component.md), [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md). Physics: [physics-and-collision.md](physics-and-collision.md).
- ADR: [0046](../decisions/0046-a-logical-tick-clock-for-2d-animation-ends.md), [0051](../decisions/0051-psx-semi-transparency-of-sprites-as-two-disjoint-passes.md), [0068](../decisions/0068-free-psx-quads-draw-at-the-screen-resolution.md), [0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md).
- Review: [retrodoc-review-animation2d.md](../audits/retrodoc-review-animation2d.md).
