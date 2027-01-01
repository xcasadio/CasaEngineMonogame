# Animation 2D architecture

> **Status:** Implemented
> **Verified against:** `3488c77ec`; a missing animation against `bd50ce40d` + this change (tests); the unknown collision profile against `7eaf7931f` with the change that adds the fallback; the warning for an unreadable animation against `c83ab91bc` with the change that adds it; the report of a missing part sprite against `3103c90a1` with the change that limits it; the sort of the track keyframes at load against `d91ee5848` with the change that adds it; the end of a `Once` clip on its exact duration against `89e086104` with the change that fixes it; the saved component settings against `221e27347` + this change; the lane of a track in the asset save against `7f6b0ec3e` + this change (tests)
> **Verification:** code, build, tests
> **Summary:** How a `.anim2d` asset becomes a drawn, event-raising, collision-driving animation: the data types, the immutable composition snapshot, the sampler, `AnimatedSpriteComponent` and its two clocks, the collision timeline, the serializers and the defects the review found.
> **Code:** `CasaEngine/Framework/Assets/Animations/Animation2d*.cs`, `AnimationType.cs`, `AnimationData.cs`, `AnimationClipAsset.cs`, `AnimationEventAssetJsonSerializer.cs`, `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `CasaEngine/Framework/Assets/AssetLoader.cs`, `AssetLoaderRegistry.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`SaveAnimation2dData`), `EditorEntityJsonSerializer.cs` (`SaveAnimatedSpriteComponent`), `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`

This document describes the 2D animation system (S16 of the retrodocumentation audit) as the code stands. The behaviour rules are in the spec [animation2d](../../openspec/specs/animation2d/spec.md) and are not repeated. The usage is in [the engine guide](../engine/animation2d.md); the editor tool is in [the editor guide](../editor/animation2d_editor_casaengine.md); the file keys are in [animation2d-composed-format-v1.md](../engine/animation2d-composed-format-v1.md). The defects quoted come from [the review](../audits/retrodoc-review-animation2d.md) (D, P, X, C numbers); nothing is corrected by this document.

## Solutions and projects

`CasaEngine/CasaEngine.csproj` is in both solutions (`CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln`).

| Project | What it holds |
|---|---|
| `CasaEngine` (runtime) | Data and sampler in `Framework/Assets/Animations/` (`Animation2d*.cs`, `AnimationType.cs`); `AnimatedSpriteComponent` in `Framework/Scene/Entities/Components/`; `AssetLoader<T>` and `AssetLoaderRegistry` in `Framework/Assets/`. |
| `CasaEngine.EditorServices` | The writers: `EditorAssetJsonSerializer.SaveAnimation2dData` and its helpers, `EditorEntityJsonSerializer.SaveAnimatedSpriteComponent`. |
| `CasaEngine.Editor` | The panels `Animation2dAssetInspectorPanel`, `Animation2dTimelineControl`, `Animation2dTimelinePanel`, `Animation2dInspectorView`, `Animation2dTimelineEditPolicy`, `Animation2dPreviewTransport` (in `Controls/`), and the routing `GameEditor.TryOpenAnimation2dAsset`. |
| `CasaEngine.Tests` | `Animation/Animation2d*Tests.cs`, `AnimatedSprite*Tests.cs`, `Physics/AnimatedSpriteCollisionTimelineTests.cs`, `Physics/RpgDemoCollisionKeyframesTests.cs`, `EditorServices/Animation2dCornerTrackSerializationTests.cs`. |

## Runtime and editor boundary

The runtime reads `.anim2d` (`Animation2dData.Load`) and has no save method for it. The editor tooling writes it (`EditorAssetJsonSerializer.SaveAnimation2dData`), and the undo snapshots of the editor panel use the same serializer (`Animation2dAssetInspectorPanel.SerializeAnimationData`). `lane_id` is written only when it differs from the part of its track ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)). The runtime does not depend on the editor.

## Dependencies

- The data types depend on `ObjectBase` (`id`, `name`), `ColliderFixture` (`CasaEngine.Engine.Physics`, for collision keyframes) and the JSON helpers of `CasaEngine.Core.Serialization`.
- `AnimatedSpriteComponent` depends on `SpriteRendererComponent` (queue and `DrawPsxQuad`), `DepthSortable2DComponent` (optional sort key), `AssetContentManager` (counted handles of `SpriteData` and `Animation2dData`), `Sprite`, `IPhysicsWorld` (ghost bodies), `GameSettings.PhysicsEngineSettings.CollisionProfiles` and `GameplayExecutionPolicy`.
- Dependents: the demos (`TileMapDemo`, `PlayerComponent`), projects (`RPGDemo` entities), the editor panels, the editor serializers. The static sprite system is documented in [sprites.md](sprites.md); the collision profiles belong to [physics-and-collision.md](physics-and-collision.md).
- Callers: a text search of `AdvanceLogicalTicks|SetLogicalTickRate` in the `*.cs` files finds only `AnimatedSpriteComponent.cs` and `CasaEngine.Tests/Animation/AnimatedSpriteLogicalEndClockTests.cs`: no caller in the repository outside the tests.

## Responsibilities

| Type | Duty |
|---|---|
| `Animation2dData` | The clip as loaded: parts, tracks, events, collision keyframes; load, duration, track names, sorts. |
| `Animation2dPartData`, `Animation2dTrackData` (and the keyframe `record struct`s), `Animation2dCollisionKeyframeData` | Plain data with a static or instance `Load`. |
| `Animation2dCompositionAdapter` | Builds a deep copy of a clip as an `Animation2dCompositionData`. |
| `Animation2dCompositionData` | The immutable snapshot the sampler reads (duration, type, parts, tracks, events, collision keyframes). |
| `Animation2dCompositionSampler` | Owns the time, the finished flag, the event dispatch, the collision keyframe index and the sampled state. |
| `Animation2dCompositionRuntimeState`, `Animation2dPartRuntimeState` | The sampled state of the parts and the draw order. |
| `Animation2dBoundsCalculator` | Local bounds of the visible parts. |
| `Animation2dSpriteReferenceCollector` | The distinct sprite ids a clip needs (part defaults and sprite keyframes; `Guid.Empty` skipped). |
| `Animation2d` | Wrapper with one property; `Initialize` and `Reset` are empty (D19). |
| `AnimatedSpriteComponent` | Owns the samplers, the sprites, the draw, the collision bodies and the logical clock. |
| `AnimationData` | Base class with no user in the code searched (D19). |

## Entry points

- Loading an asset: `AssetLoaderRegistry` registers `AssetLoader<Animation2dData>` (`RegisterAssetLoader(typeof(Animation2dData), ...)`); the loader parses the file, calls `Load` and returns null after logging when anything throws.
- Component creation: the entity file (`AnimatedSpriteComponent.Load`, keys `color`, `sprite_effect`, `animations`) or code (`new AnimatedSpriteComponent()` then `AddAnimation`).
- World entry: `AnimatedSpriteComponent.InitializeWithWorld`.
- Per frame: `Update(float)` and `Draw(float)`.
- Logical clock: `SetLogicalTickRate` and `AdvanceLogicalTicks`, meant to be called by game code; no caller exists in the repository outside the tests.

## Lifecycles

**The clip.** `Animation2dData.Load` clears the four lists, reads parts, tracks and collision keyframes in file order (track keyframes out of time order are then sorted, stably, with one warning; collision keyframes are sorted by time), reads events, diverts `restart` events, sorts events by part, time, name, infers `Loop` from `restart` when `animation_type` is absent, then `EnsureTrackNames`. The asset is shared and held through counted handles.

**The component.**

1. `InitializeWithWorld`: gets the `SpriteRendererComponent`, the `DepthSortable2DComponent`, the asset manager; destroys old collision bodies; clears `Animations`, the sampler table, the current animation and the sprite handles; acquires each `Animation2dData` by id; calls `RegisterAnimation` for them and for the animations added by code; then `SetCurrentAnimation(0, true)` if any.
2. `RegisterAnimation`: `Animation2d.Initialize`, add to the list, `RegisterCompositionSampler` (adapter, sampler, event hook), then `CacheAnimationSprites` (collector, then `ResolveSprite` per id).
3. `SetCurrentAnimation`: the current animation itself takes a shortcut; otherwise sets the current animation, looks up its sampler, resets it and the logical clock, then refreshes the current sprite and the collision timeline.
4. `Update`: see the next section.
5. `OnEnable` samples the collision timeline; `OnDisable` destroys the bodies (ADR-0257).
6. `Detach` destroys bodies and releases sprite and animation handles. `InitializeWithWorld` does the same releases when the component enters another world.

## Update and render order

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free four-vertex quad of the corner track and the semi-transparency modes of the sprites it draws) and a behaviour of the original game (the 50 Hz integer tick of its port, for the logical clock). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

Update, in `AnimatedSpriteComponent.Update`:

1. Return if the execution policy sets `UpdateAnimatedSprites` to false (D8: the policy is dereferenced without a null check). The return is before `base.Update`: the children are not updated and the world matrix cache of the component is not refreshed (D22, see [the review](../audits/retrodoc-review-animation2d.md)).
2. If there is a current animation and playback is not paused: `Animation2dCompositionSampler.Update(elapsedTime)` (time, event dispatch, `ApplyTracks`), then the dirty flag of the bounds, `UpdateCurrentSprite`, `UpdateCollisionTimeline`, then, with the logical clock off, `AnimationFinished` and `AnimationLooped`.
3. `base.Update`, which updates the children.

`ApplyTracks` order inside the sampler: collision keyframe index, defaults of all parts, each track in list order, then the draw-order sort. Events are dispatched before the tracks of the same step are applied.

Draw: `AnimatedSpriteComponent.Draw` calls `DrawComposedAnimation` when the sampler has parts, and does not call `base.Draw` (D16). `DrawComposedAnimation` walks `DrawPartIndices` and queues each visible part in `SpriteRendererComponent`; it draws nothing itself. The renderer sorts and flushes per view, outside this component; see [sprites.md](sprites.md). With a `DepthSortable2DComponent` each part gets a `RenderSortKey2D` derived from one base key (`BuildPartSortKey`: `DrawOrder` added to `LocalSortOffset`, part index added to `StableId`). Without it, the part z is `Position.Z - DrawOrder * 0.0001 - SourceIndex * 0.000001`, and the part is drawn opaque: the PSX semi-transparency mode of its sprite is passed on only in the `DepthSortable2DComponent` branch (rectangle and quad parts alike). Whether this is intended is a question for the author.

Paths outside this order: `AdvanceLogicalTicks` (called by game code at its own moment) raises the end events; `SeekCurrentAnimation` resamples and refreshes sprite and collisions at once, with no event; the editor preview moves the time with `Seek` (X1).

## Data flows

```mermaid
flowchart LR
    F[".anim2d file"] --> L["AssetLoader of Animation2dData: LoadAsset"]
    L --> D["Animation2dData"]
    D --> A["Animation2dCompositionAdapter.Create (deep copy)"]
    A --> C["Animation2dCompositionData"]
    C --> S["Animation2dCompositionSampler"]
    S --> R["RuntimeState: parts, draw order"]
    S -->|"events"| E["AnimationEventTriggered"]
    S -->|"collision index"| K["UpdateCollisionTimeline: ghost bodies"]
    R --> W["DrawComposedAnimation"]
    W --> Q["SpriteRendererComponent queue"]
    D --> X["Animation2dSpriteReferenceCollector"]
    X --> P["ResolveSprite: Sprite handles"]
    P --> W
```

Steps: the loader builds `Animation2dData`; at registration the adapter copies it (parts, tracks, collision keyframes and fixtures cloned, events copied, duration computed once by `GetDurationSeconds`); the sampler reads only the copy. Edits made later to the `Animation2dData` do not reach an existing sampler, except that the `Shape3d` of a fixture is shared with the copy, not cloned (`ColliderFixture` copy constructor: `Shape = other.Shape`). The sprites are resolved at registration from the collector's ids and kept in `_spriteById`; a part whose sprite is not in that table is skipped by the draw (D3).

Collision flow: `CurrentCollisionKeyframeIndex` (the last keyframe at or before the time) is compared with the active one; on a change the outgoing bodies are removed from the physics world and the incoming ones are fetched or built (`GetOrCreateCollisionBodies`), then added; every update refreshes their transform from `GetLogicalWorldMatrix`: the `PhysicsWorldMatrix` of a root sprite; under the root, a translation to the `Position` of the component, without rotation, less the move of the nearest `RenderProjectionComponent` above it; the matrix of the root component when that projection renders in another space (`RenderProjectionComponent.ChangesSpace`) or the component is not in the tree of the root. The body scale is the `LocalScale` of the root ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).

## Memory and ownership

- The component owns its samplers (one per animation, in a dictionary), its `Sprite` objects, and the counted handles of every `SpriteData` and `Animation2dData` it acquired. `ReleaseSpriteHandles` and `ReleaseAnimationDataHandles` give them back ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)).
- Animations added by code (`AddAnimation`) are remembered in a list so that `InitializeWithWorld` registers them again.
- The collision bodies of a keyframe are created once per (sampler, keyframe) and pooled in `_collisionBodiesBySampler`; `DestroyCollisionBodies` removes and disposes them. The steady state allocates none.
- The runtime state reuses its part objects and its index list across resets and samples; the draw-order sort uses a cached comparer.
- The logical clock holds only value fields.
- The copy constructor copies animation references and ids, not the samplers or the logical rate.
- `Animation2d.Reset` and `Initialize` hold no state (D19).

## Threading

No threading found in the runtime files of the system (no `Task`, lock or thread use in `Animation2d*.cs` or `AnimatedSpriteComponent.cs`). `Update`, `Draw` and `AdvanceLogicalTicks` are expected on the game thread.

## Events

| Event | Declared on | Raised by | Subscribers found |
|---|---|---|---|
| `Animation2dCompositionSampler.AnimationEventTriggered` (`Action<AnimationEventAsset>`) | sampler | `DispatchEventRange` during `Update` | `AnimatedSpriteComponent.OnAnimationEventTriggered`, subscribed in `RegisterCompositionSampler` and never unsubscribed |
| `AnimatedSpriteComponent.AnimationEventTriggered` | component | `OnAnimationEventTriggered`, gated by `RaisesGameplayNotifications` | game code |
| `AnimationFinished`, `AnimationLooped` | component | `Update` (logical clock off) or `AdvanceLogicalTicks` (on), gated by `RaisesGameplayNotifications` | game code |

An event fires when its time is greater than the start of the step and not greater than its end (D17 for the order). The events at 0 s are a case of their own, dispatched before the others by `DispatchStartEvents`: once in the first `Update` after `Reset`, whatever its elapsed time (`_startEventsPending`), and once at each turn of a loop, in the update that makes the turn. So a step that lands exactly on the duration fires them at once and the next one does not, and a clip without duration fires them once. `Seek` dispatches none and cancels the pending ones, even when it goes to 0: a playback started later than 0 does not fire them. The logical clock plays no part: the authored events follow `Update`. An event at 0 s fires for the 3D animation too ([ADR-0617](../decisions/0617-an-event-at-time-zero-fires.md), see [skeletal-animation.md](../engine/skeletal-animation.md)). The editor preview passes through `Seek`.

## Serialization

Clip keys and rules: [animation2d-composed-format-v1.md](../engine/animation2d-composed-format-v1.md); requirements: the spec. Facts about the code:

- Reading: `Animation2dData.Load`, `Animation2dPartData.Load`, `Animation2dTrackData.Load` (one `Load*Keyframes` per keyframe type), `Animation2dCollisionKeyframeData.Load` (builds a `ColliderFixture` and calls its `Load`, which reads `shape`, `local_position`, `local_rotation`, `collision_profile`, `tag`), `AnimationEventAssetJsonSerializer.Load`.
- Writing: `EditorAssetJsonSerializer.SaveAnimation2dData`. Collision keyframes are written only when there is at least one; each keyframe array is written only when not empty; `lane_id` is written only when it is not blank and differs from `target_part_id`.
- Component: `AnimatedSpriteComponent.Load` reads `color`, `sprite_effect`, `animations`; `SaveAnimatedSpriteComponent` writes those three. `CreatePhysicsForEachFrame` is saved as `create_physics_for_each_frame` through `[SerializedProperty]`.
- Versioning: there is no version field. The first version of `Animation2dData` in the history (commit `c33c2ab17`) was `Animation2dData : AnimationData` with a `Frames` list of `FrameData`; the current `Load` does not read frames, and no `.anim2d` file of the repository holds a `"frames"` key (search by `rg`).

## Asset pipeline

The extension `.anim2d` is `Constants.FileNameExtensions.Animation2d`. Assets reach the runtime through the catalog (`AssetCatalog`) and `AssetContentManager` (`Acquire<Animation2dData>`, shared, counted; `LoadCopy` for a new instance loaded by `LoadNew`, used by `TileMapDemo`). `AssetLoader<T>.IsFileSupported` always returns false: there is no import from another format for this asset. The editor opens a `.anim2d` through `GameEditor.TryOpenAnimation2dAsset`, which loads it with `Animation2dAssetInspectorPanel.TryLoadAsset`.

## Errors

- Load of the asset: any exception is logged as `Can't load asset <file>` and null is returned (`AssetLoader<T>.LoadAsset`).
- Editor open: `TryLoadAsset` catches every exception, logs a warning with the file and the cause, and returns false.
- `InitializeWithWorld`: an animation that cannot be acquired (unknown id, missing or unreadable file) is logged and skipped; a sprite id that cannot be resolved is logged (`can't resolve sprite`) and skipped.
- Sampler: a track with an interpolation other than `Step`, or with an unknown property, throws `NotSupportedException` (a file cannot hold such a value: the reader refuses it, [ADR-0625](../decisions/0625-an-unknown-value-of-a-list-and-a-non-public-serialized-property-are-refused.md)).
- Collision timeline: a fixture without a shape throws `InvalidOperationException` from `Update`, after the active-keyframe index was already stored, so it is not retried (D5; C1 for the duplicate with `PhysicsBaseComponent`). An unknown profile name gives `Trigger` and one warning for each animation and profile (`WarnUnknownCollisionProfile`).
- Draw: a visible part without a sprite is skipped silently; a named sprite that is not in `_spriteById` is reported once, until the animation changes (`_reportedMissingSprites`).
- `AdvanceLogicalTicks`: `InvalidOperationException` (rate 0), `ArgumentOutOfRangeException` (negative ticks). `SetLogicalTickRate` throws for a negative rate.
- Track keyframes out of time order are sorted at load with a warning (`Animation2dData.SortTrackKeyframes`). `GetInvalidTrackTargetPartIds` and `GetInvalidEventTargetPartIds` exist for callers who want to check; nothing in the runtime calls them.

## Extension points

- A new track property: add a value to `Animation2dTrackProperty`, a keyframe list and `Load*` in `Animation2dTrackData`, a `TryEvaluate*` and a `switch` case in `Animation2dCompositionSampler.ApplyTrack`, a field in `Animation2dPartRuntimeState`, the adapter's `CloneTrack`, the duration in `Animation2dData`, the sprite collector if it names sprites, the draw, and both editor serializers. The review counts six copies of the same evaluation (X5).
- A new interpolation: `Animation2dInterpolationMode` has one value and `ApplyTrack` throws for any other; the six `TryEvaluate*` would change.
- A new playback mode: the sampler branches on `AnimationType` in `Update` and `Seek`; the component's logical clock (`ResetLogicalClock`) and the editor preview transport (`Animation2dPreviewTransport`) need the same branch.
- No registry or interface exists for these: the sites above are the real ones.

## Performance constraints

Rules of AGENTS.md section 9.3 (hot paths) against the code:

- Followed: the sampler iterates with `for` loops over `List<T>`, reuses its runtime state, dispatches events through its event field; the collision bodies are pooled; the logical advance allocates nothing.
- Broken: the editor panel formats two strings in each `Update` (D18, editor side). `DrawComposedAnimation` formats its error string only the first time a named sprite is missing.
- `ApplyTracks` runs the six `TryEvaluate*` scans from the start of each keyframe list at every sample (linear in the keyframe count), and `ApplyDefaults` resets every part each time.
- `GetOrCreateCollisionBodies` builds bodies at the first passage of a keyframe, inside `Update` (D5 for its failure).

## Patterns in use

- Immutable snapshot and sampler: `Animation2dCompositionAdapter` copies the clip, `Animation2dCompositionSampler` reads the copy.
- Pooled collision bodies keyed by sampler and keyframe.
- Counted handles for shared assets.
- Step (hold) sampling for tracks and for collision keyframes.
- Duplicates stated by the review: the editor preview repeats the `Once`/`Loop` advance with another end rule (X1); two serializers of the same data diverged (X2, one serializer since ADR-0529); two editor hosts have the same body (X3); collision keyframes are sorted twice (X4); six copies of step evaluation and of last-time reading (X5); the fixture grouping by profile is shared in form with `PhysicsBaseComponent` (C1). Details in [the review](../audits/retrodoc-review-animation2d.md).
- A `Once` clip finishes when the time is greater or equal to the duration, in `Update` and in `Seek`; the editor preview keeps its own advance rule (X1).

## Related ADRs

- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles for sprite and animation data.
- [ADR-0046](../decisions/0046-a-logical-tick-clock-for-2d-animation-ends.md): the logical tick clock of animation ends.
- [ADR-0051](../decisions/0051-psx-semi-transparency-of-sprites-as-two-disjoint-passes.md): the PSX semi-transparency passes used by part drawing.
- [ADR-0068](../decisions/0068-free-psx-quads-draw-at-the-screen-resolution.md): free PSX quads.
- [ADR-0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md): the corner track.
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): bodies registered in `OnEnable` and `OnDisable`.
