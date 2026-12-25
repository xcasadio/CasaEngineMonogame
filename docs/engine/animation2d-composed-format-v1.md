# Animation2D composed format V1

> **Status:** Implemented
> **Verified against:** `3488c77ec`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The `.anim2d` JSON format of composed (multi-part) 2D sprite animations, its load rules, the runtime sampler, the logical tick clock of `AnimatedSpriteComponent`, and the limits of the format.
> **Code:** `CasaEngine/Framework/Assets/Animations/Animation2d*.cs`, `AnimatedSpriteComponent`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`

## Purpose and scope

This document describes the on-disk `.anim2d` JSON format and the in-memory / runtime
model that CasaEngine uses for composed (multi-part) 2D sprite animations, as implemented by
`Animation2dData`, `Animation2dPartData`, `Animation2dTrackData`,
`Animation2dCollisionKeyframeData`, and sampled at runtime by `Animation2dCompositionSampler`
(via the immutable `Animation2dCompositionData` produced by `Animation2dCompositionAdapter`).

Only behavior present in the listed source files is documented. Where the code's intent could not be
confirmed from source, the passage is marked `Unverified`.

## Data model

### Clip (`Animation2dData`, extends `ObjectBase`)

`ObjectBase` contributes the base fields
`Id` (JSON `id`, GUID) and `Name` (JSON `name`, string), both loaded in
`ObjectBase.Load`. `Animation2dData` adds:

| C# property | JSON field | Type | Default | Role |
|---|---|---|---|---|
| `AnimationType` | `animation_type` | enum `AnimationType` (string, case-insensitive) | `AnimationType.Once` | Once vs. Loop playback mode. |
| `EventTrackName` | `event_track_name` | string | `""` | Display name for the legacy/implicit event lane; falls back to `GetDefaultLegacyEventTrackName()` when blank. |
| `Parts` | `parts` | array of part objects | empty list | The animated "actors" (sprite slots) composing the clip. |
| `Tracks` | `tracks` | array of track objects | empty list | Per-part, per-property keyframe timelines. |
| `Events` | `events` | array of event objects | empty list | Discrete timed events. |
| `CollisionKeyframes` | `collision_keyframes` | array of collision-keyframe objects | empty list | Timeline of collider fixture sets. |

### Parts (`Animation2dPartData`)

| C# property | JSON field | Type | Default | Role |
|---|---|---|---|---|
| `Id` | `id` | string | `""` | Stable identifier referenced by tracks/events (`TargetPartId`). |
| `Name` | `name` | string | `""` | Display name; used by `GetLaneDisplayName` when a lane has no track name. |
| `DefaultSpriteId` | `default_sprite_id` | GUID | `Guid.Empty` | Sprite shown before any Sprite-track keyframe applies. |
| `DefaultPosition` | `default_position` | Vector2 object (`{x,y}`) | `Vector2.Zero` | Local offset of the part. |
| `DefaultRotation` | `default_rotation` | float | `0` | Local rotation in radians. |
| `DefaultDrawOrder` | `default_draw_order` | int | `0` | Base draw order, used for z-sorting. |
| `DefaultVisible` | `default_visible` | bool | `true` | Whether the part renders. |
| `DefaultFlipX` | `default_flip_x` | bool | `false` | Horizontal flip. |
| `DefaultFlipY` | `default_flip_y` | bool | `false` | Vertical flip. |

### Tracks (`Animation2dTrackData`)

| C# property | JSON field | Type | Default | Role |
|---|---|---|---|---|
| `LaneId` | `lane_id` | string | `""` | UI grouping key; loaded from JSON, but the editor serializer does **not** write it back out (see below). |
| `Name` | `name` | string | `""` | Track display name; falls back to `"Track N"` via `GetDefaultTrackName`. |
| `TargetPartId` | `target_part_id` | string | `""` | The `Animation2dPartData.Id` this track drives. |
| `Property` | `property` | enum `Animation2dTrackProperty` (string) | `Sprite` | Which part property this track animates. |
| `Interpolation` | `interpolation` | enum `Animation2dInterpolationMode` (string) | `Step` | Interpolation mode; only `Step` is defined and supported. |
| `SpriteKeyframes` | `sprite_keyframes` | array of `{time_seconds, value}` (value = GUID) | empty list | Keyframes for `Property == Sprite`. |
| `PositionKeyframes` | `position_keyframes` | array of `{time_seconds, value}` (value = Vector2 object) | empty list | Keyframes for `Property == Position`. |
| `VisibleKeyframes` | `visible_keyframes` | array of `{time_seconds, value}` (value = bool) | empty list | Keyframes for `Property == Visible`. |
| `DrawOrderKeyframes` | `draw_order_keyframes` | array of `{time_seconds, value}` (value = int) | empty list | Keyframes for `Property == DrawOrder`. |
| `FlipKeyframes` | `flip_keyframes` | array of `{time_seconds, value}` (value = bool) | empty list | Keyframes for `Property == FlipX` or `Property == FlipY` — both flip axes share the same `flip_keyframes` list on a track. |
| `RotationKeyframes` | `rotation_keyframes` | array of `{time_seconds, value}` (value = float) | empty list | Keyframes for `Property == Rotation`. |
| `CornerKeyframes` | `corner_keyframes` | array of corner keys (see "Corner track") | empty list | Keyframes for `Property == Corners` (ADR-0069). Written only when not empty, like every keyframe array. |

`Animation2dTrackProperty` values: `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`,
`FlipY`, `Rotation`, `Corners`. `Animation2dInterpolationMode` currently declares only `Step`.

### Corner track (`Property == Corners`, ADR-0069)

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free four-vertex textured quad, `POLY_FT4`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

A part whose corner track is active is drawn as a free quad (four free vertices, the way the PS1
draws its images) instead of a rectangle. One key:

```json
{ "time_seconds": 0.1, "enabled": true,
  "top_left": { "x": -12.0, "y": 12.0 }, "top_right": { "x": 12.0, "y": 12.0 },
  "bottom_left": { "x": -12.0, "y": -12.0 }, "bottom_right": { "x": 12.0, "y": -12.0 },
  "source_offset": { "x": -1, "y": 0 } }
```

A disabled key is `{ "time_seconds": 0.3, "enabled": false }` (corners and offset omitted).

- The corners are offsets in pixels (y up) from the value of the `Position` track of the part, in the
  order top-left, top-right, bottom-left, bottom-right of the texture rectangle, and are multiplied by the
  entity scale like the position. `source_offset` (integers, any value accepted) moves the source window of
  the sprite.
- Step semantics: the last key at the time or before applies. Before the first key and on a disabled key the
  part is a rectangle, as without the track. A missing field reads as zero (`enabled`: false).
- `corner_keyframes` is written only when not empty, so no `corner_keyframes` key is added to a file without a corner track (the rest of the file is still rewritten by the editor serializer, which for example always writes track names and `event_track_name`).
- Drawing (`AnimatedSpriteComponent.DrawComposedAnimation`): a part with active corners goes through
  `SpriteRendererComponent.DrawPsxQuad` (ADR-0068) with the same sort key, z and PSX mode as a rectangle part.
  **The rotation and the flips of the part and the `SpriteEffect` of the component are ignored for it**: the
  corners carry the whole geometry.
- That is the `Planar` orientation mode. In the other modes (ADR-0467), `World` by default (ADR-0484), the four corners are placed in the plane
  of the sprite and drawn by `SpriteRendererComponent.DrawQuad`, with the same rule for the rotation and the flips. The mode
  belongs to the component, not to this format: see [oriented-sprites.md](oriented-sprites.md#orientation-modes).
- `Animation2dBoundsCalculator` takes the box of the corners (plus the part position) for such a part.
- The corner track is not shown in the timeline of the animation editor; the undo snapshot keeps it.

Each keyframe record is a `readonly record struct` with `TimeSeconds` (float, JSON
`time_seconds`) and a typed `Value` (JSON `value`), one struct type per property kind.

**Editor-write asymmetry (observed):** `EditorAssetJsonSerializer.SaveAnimation2dTrackData`
writes `target_part_id`, `property`, `interpolation`, `name` (via `Animation2dData.GetTrackName`)
and the seven keyframe arrays (each one only when not empty), but does **not** write `lane_id`. `lane_id` is only read back
on `Load` and defaulted from `TargetPartId` by
`Animation2dData.EnsureTrackNames` when blank. So round-tripping
through the editor serializer currently drops any distinct `lane_id` that was present in a
hand-authored or externally produced file.

> **Unverified:** whether dropping `lane_id` on write is intentional; the code does not say, and the question is left to the author. The asset save and the undo snapshot of the editor panel disagree: the snapshot writes `lane_id`, the save does not (review defect D12 and duplicate X2, see [the review](../audits/retrodoc-review-animation2d.md)).

### Events (`AnimationEventAsset`, a `readonly record struct`)

Defined in `AnimationClipAsset.cs`:
`AnimationEventAsset(float TimeSeconds, string EventName, Guid SpriteAssetId = default, string TargetPartId = "")`.
Serialized by `AnimationEventAssetJsonSerializer`:

| C# property | JSON field | Type | Default | Role |
|---|---|---|---|---|
| `TimeSeconds` | `time_seconds` | float | `0` | When the event fires. |
| `EventName` | `event_name` | string | `""` | Event identifier, e.g. `changeSprite`, `restart`. |
| `SpriteAssetId` | `sprite_asset_id` | GUID | `Guid.Empty` | Only written when non-empty; only read if present. |
| `TargetPartId` | `target_part_id` | string | `""` | Only written when non-blank; only read if present. Used as the lane key for sorting/grouping. |

`Animation2dData.Load` special-cases an event named `restart`
(`Animation2dEventNames.Restart`): such an event is **not** added to `Events`; instead, if the
JSON has no `animation_type` field at all, its presence sets `AnimationType = Loop`. This is the only backward-compatibility rule found for older
files that expressed looping via a `restart` event rather than an explicit `animation_type`.
The editor serializer symmetrically never writes a `restart` event back out.

No other legacy/mono-sprite `.anim2d` schema (e.g. a single top-level sprite-sequence without
`parts`/`tracks`) is handled anywhere in `Animation2dData.Load` or the asset loader — not found in the code.

The history answers the question: the first version of `Animation2dData` (commit `c33c2ab17`) was `Animation2dData : AnimationData` with a `Frames` list of `FrameData`, and the current `Load` does not read frames. No `.anim2d` file of the repository holds a `"frames"` key (checked with `rg`), so no existing asset depends on that older shape.

### Collision keyframes (`Animation2dCollisionKeyframeData`)

| C# property | JSON field | Type | Default | Role |
|---|---|---|---|---|
| `TimeSeconds` | `time_seconds` | float | `0` | Activation time of this fixture set. |
| `Fixtures` | `fixtures` | array of collider-fixture objects | empty list | Set of `ColliderFixture` (`CasaEngine.Engine.Physics`) active from this keyframe until the next one; loaded via `ColliderFixture.Load` and saved via `EditorEntityJsonSerializer.SaveColliderFixture`. `ColliderFixture.Load` reads `shape`, `local_position`, `local_rotation`, `collision_profile` and `tag`; the shape and profile rules are in [physics-and-collision.md](physics-and-collision.md). |

Step semantics documented directly on the type: "the set is active from `TimeSeconds` until
the next keyframe, and no set is active before the first keyframe".

## Loading rules

`Animation2dData.Load`:

1. Calls `base.Load` to populate `Id`/`Name`.
2. Reads `animation_type` (case-insensitive enum parse, default `Once` if missing/invalid) and
   `event_track_name` (default `""`).
3. Clears `Parts`, `Tracks`, `Events`, `CollisionKeyframes`, then repopulates each from its
   JSON array if present (arrays are optional; a missing array leaves the list empty).
4. `parts` and `tracks` are appended in file order — **no sorting is applied to parts or
   tracks**.
5. `collision_keyframes` are appended in file order, then explicitly sorted by `TimeSeconds`
   via `SortCollisionKeyframesByTime` (`List.Sort` with a time comparer; the sort is not stable).
6. `events`: each event object is parsed; an event named `restart` is diverted into the
   `AnimationType = Loop` inference described above instead of being stored. Remaining events
   are added to `Events`, then sorted by `SortEventsByLaneAndTime`: primary key
   `TargetPartId` (ordinal string compare), secondary key `TimeSeconds`, tertiary key
   `EventName`.
7. `EnsureTrackNames()` runs last in both the "no events array" early-return path and the
   normal path: for every track, if `LaneId` is blank it is set to `TargetPartId`; if `Name`
   is blank it is set to `"Track {index+1}"` (1-based display, 0-based index). If
   `EventTrackName` is blank, it is set to `GetDefaultLegacyEventTrackName()`, which is
   `"Track {N+1}"` where `N = max(Parts.Count, GetLaneIds().Count)`.
8. No explicit validation/rejection of unknown `target_part_id` values happens during `Load`
   itself; `GetInvalidTrackTargetPartIds()` / `GetInvalidEventTargetPartIds()` exist as
   separate query methods callers may use to detect tracks/events whose `TargetPartId` does
   not match any `Parts[i].Id` — calling these is the caller's
   responsibility; `Load` does not call them itself.

`AssetLoader<T>.LoadAsset` reads the whole file with `JObject.Parse`, constructs a new
instance, and calls `Load`; any exception is caught and logged via `Logs.WriteException`, and
`null` is returned on failure. It reports `IsFileSupported` as always
`false`.

## Duration computation

`GetDurationSeconds()` returns the maximum `TimeSeconds` found across: every track's
`SpriteKeyframes`, `PositionKeyframes`, `VisibleKeyframes`, `DrawOrderKeyframes`,
`FlipKeyframes`, `RotationKeyframes`, `CornerKeyframes` (last element only, since keyframes are expected in time
order — no explicit re-sort happens here), every `Events[i].TimeSeconds`, and every
`CollisionKeyframes[i].TimeSeconds`.

## Runtime sampling (`Animation2dCompositionSampler`)

The sampler operates on an immutable `Animation2dCompositionData` snapshot built once by
`Animation2dCompositionAdapter.Create`, which deep-copies parts, tracks, and collision
keyframes (re-sorting collision keyframes by time again) and copies events, alongside the
precomputed `DurationSeconds` and `AnimationType`.

- **Time advance / `Update(elapsedTime)`:** if `AnimationType == Loop`, delegates to
  `UpdateLooping`, which wraps time modulo `DurationSeconds`, dispatching any events crossed
  in each wrap segment, and never reports finished (`IsFinished` stays `false`). **Wrap rule:** a time that lands exactly on
  the duration (float32 sums can) wraps to 0 at once: the loop never stays at or above its
  duration, and a time already at the duration (`Seek(Duration)`) wraps on the next update.
  The sampler counts the turns of its last update (`LastUpdateLoopTurns`). For a non-Loop clip, if `DurationSeconds <= 0`, the
  clip is immediately finished and sampled at time 0. Otherwise time advances
  clamped to `DurationSeconds`, `IsFinished` becomes `true` once the clamp triggers (the test is `CurrentTime > DurationSeconds`, so a step that lands exactly on the duration is not yet finished: review defect D2), events in
  the crossed range are dispatched, then tracks are applied at the new time.
- **`Seek(timeSeconds)`:** clamps to `>= 0`, normalizes via `NormalizeTime` (wraps for `Loop`,
  clamps to `[0, DurationSeconds]` otherwise, or `0` if `DurationSeconds <= 0`), recomputes
  `IsFinished` for non-looping clips when the raw requested time is at/after the duration, and
  re-applies tracks — but does **not** dispatch events.
- **Events at 0 s:** dispatched once by the first `Update` after `Reset` (a start or a restart), and once at each
  turn of a `Loop`, in the update that makes the turn. A clip without duration dispatches them once. A `Seek`,
  even to 0, cancels those that were waiting.
- **Event dispatch (`DispatchEventRange`):** fires an event when
  `startExclusive < event.TimeSeconds <= endInclusive`, i.e. start-exclusive /
  end-inclusive, in `Events` list order (which is lane-then-time sorted at load time, not
  necessarily global time order).
- **Collision keyframe selection (`EvaluateCollisionKeyframeIndex`):** scans
  `CollisionKeyframes` in order and returns the index of the last keyframe whose
  `TimeSeconds <= sampleTime`, or `-1` if none qualify (step/hold semantics, matching the type's
  documented contract). Exposed as
  `CurrentCollisionKeyframeIndex` and the underlying list as `CollisionKeyframes`.
- **Applying tracks (`ApplyTracks`):** for each sample, first evaluates the active collision
  keyframe index, then resets all parts to their defaults (`RuntimeState.ApplyDefaults`), then
  for every track whose `TargetPartId` resolves to a known part (`RuntimeState.TryGetPart`),
  applies that track's current value; tracks targeting an unknown part id are silently skipped
  (no error). Finally
  `RuntimeState.UpdateDrawOrder()` re-sorts.
- **Interpolation enforcement:** `ApplyTrack` throws `NotSupportedException` if
  `track.Interpolation != Step`, and also throws `NotSupportedException` for any
  `Animation2dTrackProperty` value not in its `switch` (defensive default branch).
- **Per-property step evaluation:** each `TryEvaluateX` helper scans keyframes in list order
  and keeps the last one whose `TimeSeconds <= sampleTime`, stopping at the first keyframe
  whose time exceeds `sampleTime`; returns `false` (no change applied) if no keyframe qualifies
  — i.e., **keyframes must already be in ascending time order in memory**; nothing in the
  sampler sorts per-track keyframe lists. No sort of
  track keyframe lists was found in `Animation2dTrackData.Load` either — ascending order is an
  authoring/loading assumption, not an enforced invariant.
- **Draw order:** `Animation2dCompositionRuntimeState.UpdateDrawOrder()` sorts
  `DrawPartIndices` by `DrawOrder` ascending, then by `SourceIndex` (original part order)
  ascending as a tiebreaker. Consumers
  (e.g. rendering) are expected to iterate `DrawPartIndices` in that order; the sampler itself
  does not draw anything.


## Two clocks: rendering and logical ends (`AnimatedSpriteComponent`, ADR-0046)

> **PSX imitation:** this feature reproduces a behaviour of the original game (the fixed 50 Hz integer tick of the Alundra port). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

An animation played by `AnimatedSpriteComponent` has two clocks.

- **Rendering, in real time.** `Update(elapsedTime)` drives the composition sampler: images, bounds, collision
  timeline and authored events. This is the only clock by default, and then `AnimationFinished` (Once) and
  `AnimationLooped` (one per loop turn) are raised by this update.
- **Logical ends, in ticks (optional).** A game that simulates on a fixed integer tick turns the logical clock on with
  `SetLogicalTickRate(ticksPerSecond)` (0 = off, the default) and calls `AdvanceLogicalTicks(ticks)` itself. While it is
  on, only the advance raises `AnimationFinished` and `AnimationLooped`, at the exact tick; the real-time update never
  raises them. Rendering is not re-aligned at the logical end: the two can differ by about one tick.

Rules of the logical clock:

- The duration in ticks `D` is 0 if `DurationSeconds` <= 0, else max(1, `DurationSeconds` * rate rounded half away from
  zero). Key times off the tick grid are therefore rounded to the nearest tick.
- A Once finishes on its `D`-th advance after a reset (one `AnimationFinished`, then nothing). A Loop turns on every
  `D`-th advance (`AnimationLooped`, `CompletedLoopCount` + 1, `LogicalTick` back to 0). With `D` = 0 a Once finishes on
  the first advance and a Loop never turns (engine rules).
- Reset to tick 0 on a `SetCurrentAnimation` that resets the sampler, on `InitializeWithWorld` and on a change of rate
  (the same rate does nothing). `SeekCurrentAnimation` re-aligns the tick without any event.
- `AdvanceLogicalTicks` returns the ticks applied: fewer than requested when a handler changed the animation. It throws
  `InvalidOperationException` when the rate is 0 and `ArgumentOutOfRangeException` for a negative count; with no current
  animation it does nothing and returns 0. It allocates nothing.
- `IsPlaybackPaused` and the execution policy do not block the logical advance; the copy constructor does not copy the
  rate.
- Read-only state: `LogicalTickRate`, `LogicalTick`, `LogicalDurationTicks`, `IsLogicalEndReached`, `CompletedLoopCount`.

## Limits observed in the code

- Only `Animation2dInterpolationMode.Step` exists and is supported; any other value throws at
  sample time.
- `FlipX` and `FlipY` share one keyframe list (`FlipKeyframes`) per track; a track cannot
  independently step-key both axes without being duplicated as two tracks
  (`Property = FlipX` and `Property = FlipY`) each with their own `FlipKeyframes`.
- `lane_id` is read but never written by the editor serializer, so it does not survive an
  editor round-trip as a distinct value from `target_part_id`.
- No validation rejects a track or event whose `target_part_id` does not match any part id at
  load time; detection is opt-in via `GetInvalidTrackTargetPartIds` /
  `GetInvalidEventTargetPartIds`.
- No sorting is applied to `Parts`, `Tracks`, or any track's keyframe list at load time; only
  `Events` (by lane then time then name) and `CollisionKeyframes` (by time) are sorted.
- `Seek` does not dispatch events; only `Update` does.
- Track keyframes out of order give a wrong duration and a wrong sampled value, without any message (review defect D6); a numeric `property` or `interpolation` value loads, then throws when the sampler is built (D13); `AnimationType.PingPong` is accepted and played as `Once` (D10). See [the review](../audits/retrodoc-review-animation2d.md).
- Usage and notifications: [animation2d.md](animation2d.md). Internals: [the architecture document](../architecture/animation2d.md).

## Example

Real file from the repository (`CasaEngine.Demos/Content/TileSets/baton_attack2_down.anim2d`),
a single-part, sprite-only clip. Note this file predates fields such as `name` on the track,
`event_track_name`, and `lane_id` — it still loads because every field the loader reads is
optional with a default:

```json
{
  "animation_type": "Once",
  "id": "243de4b8-79dd-4986-9239-437daf4107f6",
  "name": "baton_attack2_down",
  "parts": [
    {
      "id": "sprite",
      "name": "Sprite",
      "default_sprite_id": "2aeef842-a044-46d9-a2e1-de408d6f51e2",
      "default_position": { "x": 0.0, "y": 0.0 },
      "default_draw_order": 0,
      "default_visible": true,
      "default_flip_x": false,
      "default_flip_y": false
    }
  ],
  "tracks": [
    {
      "target_part_id": "sprite",
      "property": "Sprite",
      "interpolation": "Step",
      "sprite_keyframes": [
        { "time_seconds": 0.0,  "value": "2aeef842-a044-46d9-a2e1-de408d6f51e2" },
        { "time_seconds": 0.03, "value": "2d47d3ba-3476-4c87-935f-1de36a8446e5" },
        { "time_seconds": 0.06, "value": "ef6422df-830b-4ee9-b1b3-80692d7004c6" },
        { "time_seconds": 0.09, "value": "786e91da-336c-4c1e-993a-e6afd90daa2e" },
        { "time_seconds": 0.12, "value": "786e91da-336c-4c1e-993a-e6afd90daa2e" }
      ]
    }
  ]
}
```

A minimal example reconstructed to show every field name the current editor serializer would
emit for a clip with an event and a collision keyframe (field names taken directly from
`EditorAssetJsonSerializer` / `AnimationEventAssetJsonSerializer`, not observed together in one
real file):

```json
{
  "id": "00000000-0000-0000-0000-000000000001",
  "name": "example_clip",
  "animation_type": "Loop",
  "event_track_name": "Track 2",
  "parts": [
    {
      "id": "body",
      "name": "Body",
      "default_sprite_id": "00000000-0000-0000-0000-0000000000aa",
      "default_position": { "x": 0.0, "y": 0.0 },
      "default_rotation": 0.0,
      "default_draw_order": 0,
      "default_visible": true,
      "default_flip_x": false,
      "default_flip_y": false
    }
  ],
  "tracks": [
    {
      "name": "Track 1",
      "target_part_id": "body",
      "property": "Position",
      "interpolation": "Step",
      "position_keyframes": [
        { "time_seconds": 0.0, "value": { "x": 0.0, "y": 0.0 } },
        { "time_seconds": 0.5, "value": { "x": 4.0, "y": 0.0 } }
      ]
    }
  ],
  "events": [
    { "time_seconds": 0.25, "event_name": "changeSprite", "target_part_id": "body" }
  ],
  "collision_keyframes": [
    { "time_seconds": 0.0, "fixtures": [] }
  ]
}
```

## Source files

All paths are under `CasaEngine/Framework/Assets/Animations/` unless stated.

| Topic | File and symbol |
|---|---|
| Clip, load rules, sorting, durations, lanes | `Animation2dData.cs` (`Animation2dData.Load`, `EnsureTrackNames`, `GetDurationSeconds`, `GetInvalid*TargetPartIds`) |
| Base fields `id`, `name` | `CasaEngine/Framework/Common/ObjectBase.cs` |
| Parts | `Animation2dPartData.cs` |
| Tracks, keyframe record structs, corner keys | `Animation2dTrackData.cs` |
| Events | `AnimationClipAsset.cs` (`AnimationEventAsset`), `AnimationEventAssetJsonSerializer.cs`, `Animation2dEventNames.cs` |
| Collision keyframes | `Animation2dCollisionKeyframeData.cs` |
| Generic `.anim2d` loader | `CasaEngine/Framework/Assets/AssetLoader.cs`, registered in `AssetLoaderRegistry.cs`; extension in `Constants.cs` (`Animation2d`) |
| Editor write path | `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`SaveAnimation2dData`, `...PartData`, `...TrackData`, `...CollisionKeyframeData`) |
| Runtime snapshot and sampling | `Animation2dCompositionData.cs`, `Animation2dCompositionAdapter.cs`, `Animation2dCompositionSampler.cs`, `Animation2dCompositionRuntimeState.cs`, `Animation2dPartRuntimeState.cs` |
| Bounds, sprite references | `Animation2dBoundsCalculator.cs`, `Animation2dSpriteReferenceCollector.cs` (collects each part's `DefaultSpriteId` and the keyframe values of `Sprite` tracks, skipping `Guid.Empty` and duplicates) |
| Drawing, logical clock | `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `SpriteRendererComponent.DrawPsxQuad` |
| Real example | `CasaEngine.Demos/Content/TileSets/baton_attack2_down.anim2d` |
