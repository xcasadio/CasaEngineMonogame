# Reusable generic base for CasaEngine timelines: design notes

> **Status:** Design only
> **Verified against:** `0d0ff91b6`
> **Verification:** code
> **Summary:** Parts of the generic timeline design that the code does not contain: richer track and edit types, per-domain adapters, playback controllers, extra snap modes, a public menu provider and the extraction to MGUI.
> **Code:** none yet; the built base is in `CasaEngine.Editor/Controls/Timeline/`

> **Reading note:** the body below is kept as written and several passages are contradicted by the code today. Line 53 says that a drag never changes the track of an item: `TimelineControl` declares `ItemTrackChangeCommitted` (`CasaEngine.Editor/Controls/Timeline/TimelineControl.cs:124`) and `CutsceneTimelinePanel` sets `CanChangeTrack` (`CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:1215`). Line 71 says that `CutsceneTimelineEditPolicy` refuses every resize: its `CanResizeItem` accepts the right edge of an item whose action declares a duration (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:92-95`). Line 114 says that no item enables the resize and that the Cutscene Timeline panel is read-only: `CutsceneTimelinePanel` sets `CanMove`, `CanChangeTrack` and `CanResizeEnd` on its items (`CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:1211, 1215, 1217`). Line 86 says that `CutsceneTimelineEditPolicy` always aligns on the frames: it also snaps an edge to neighbouring candidates within `SnapThresholdPixels` (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineEditPolicy.cs:24, 39-44`), as ADR-0280 describes. The sentence about `Markers` and `Items` of `TimelineSnapMode` still holds (no use in `CasaEngine.Editor` outside the enum).

The actual state of the control is described in [timeline-generic.md](timeline-generic.md). This file keeps, without changing the substance, what the code does not contain (checked by reading `CasaEngine.Editor/Controls/Timeline/`, `Animation2dTimelineControl.cs`, `CutsceneTimelinePanel.cs`).

## Track properties not built

`TimelineTrack` only has `Id`, `Label` and `IsEditable` today. The design also planned:

```csharp
public string TrackType { get; set; } = string.Empty;   // Actor, SpritePart, AnimationEvent, Audio, Camera, Marker, Property
public bool IsVisible { get; set; } = true;
public bool IsLocked { get; set; }
public object? Source { get; set; }                      // associated domain object
```

| Property | Planned role |
|---|---|
| `TrackType` | Logical type of the track |
| `IsVisible` | The track is displayed |
| `IsLocked` | The track is locked (the example policies refuse a move to a locked track) |
| `Source` | Domain object associated with the track |

The planned model also named the duration `Duration`; the code uses `TimelineModel.DurationSeconds`.

## Typed edit intents

The design planned public events that report a typed edit:

```csharp
public event Action<TimelineItem, TimelineItemEdit>? ItemEditCommitted;
public event Action<TimelineItem, TimelineTrack, float>? DuplicateRequested;

public sealed class TimelineItemEdit
{
    public Guid ItemId { get; set; }
    public Guid TrackId { get; set; }
    public float StartTime { get; set; }
    public float Duration { get; set; }
    public TimelineEditKind EditKind { get; set; }
}

public enum TimelineEditKind { Move, ResizeStart, ResizeEnd, MoveToTrack, MoveAndResize }
```

The code has `ItemTimeEditCommitted(TimelineItem, float)` and `ItemResizeCommitted(TimelineItem, float, float)`, and `DuplicateRequested(TimelineItem, float)`; there is no `TimelineItemEdit` and no `TimelineEditKind`, and a drag never changes the track of an item (`ITimelineAdapter.MoveItem` receives the original track).

## Per-domain adapters

The design planned one adapter per domain, which turns the control intents into modifications of the asset and rebuilds the model:

```text
AnimationTimelineAdapter  : ITimelineAdapter   (model built from the animation asset)
CutsceneTimelineAdapter   : ITimelineAdapter   (actor -> TimelineTrack, command -> TimelineItem)
```

- Neither of the two exists. The Animation2D integration is done by `Animation2dTimelineControl`, which inherits from `TimelineControl` and itself implements `ITimelineAdapter` and `ITimelineContextMenuProvider`.
- There is no `CutsceneTimelineAdapter`: the cutscene model is a tree of actions, and the cutscene timeline is a projection (ADR-0135, ADR-0137, ADR-0141; see [cutscene-editor.md](cutscene-editor.md)).
- The planned mapping for a flat cutscene (`Cutscene Actor -> TimelineTrack`, `Cutscene Command -> TimelineItem`, `Kind = Duration` if `command.Duration > 0`) has no equivalent in the code.
- The design planned that the control replaces its model with `_adapter.BuildModel()` after each edit. The code does not do this: `ITimelineAdapter.BuildModel()` is called by no code of the control, and `Animation2dTimelineControl` simply returns its current model.

## Cutscene edit policy with overlap validation

The design planned a `CutsceneTimelineEditPolicy` policy that refuses the overlap of two `Duration` items on the same actor track (`ValidateMove` returned `TimelineValidationResult.Error("Two commands cannot overlap on the same actor track.")`), with a `CanResizeItem` that accepts any `Duration` item of valid duration. The code has a `CutsceneTimelineEditPolicy` that does nothing other than the alignment on the preview frames, the `LowestInstantSeconds` floor, and refuses every resize and every insertion; its `ValidateMove` always returns `Valid`.

## Playback controllers per domain

The design planned one playback controller per domain:

```csharp
public sealed class AnimationTimelinePlaybackController : ITimelinePlaybackController { /* Play/Pause/Stop/Seek/Update advances CurrentTime */ }
public sealed class CutsceneTimelinePlaybackController : ITimelinePlaybackController { /* drives a CutsceneRunner */ }
```

`ITimelinePlaybackController` was removed: each document implements `ITimelineTransport` (ADR-0550, see [timeline-playback.md](timeline-playback.md)). There is no `CutsceneTimelinePlaybackController` and no `CutsceneRunner`. For the cutscene, the transport is `CutscenePreviewTransport` (see [cutscene-editor.md](cutscene-editor.md)).

## Snap modes not built

`TimelineSnapMode` declares `Markers` and `Items`, planned to snap the time to markers and to other items. No policy handles them: `Animation2dTimelineEditPolicy` handles `Frame` and `Step`, `CutsceneTimelineEditPolicy` always aligns on the frames.

## Animation policy and frame snap examples

For an animation policy, the design gave a `CanResizeItem` limited to the items with `Kind == Duration` and `CanResizeEnd`, and a `CanMoveItem` that refuses a locked track (`IsLocked`, absent from the model). The code has `Animation2dTimelineEditPolicy`: `CanMoveItem` = `item.CanMove && targetTrack.IsEditable`, `CanResizeItem` = `item.IsEditable && newDuration >= 0`.

## Public menu provider

The design planned `ITimelineContextMenuProvider` with a single method `CreateContextMenu(TimelineControl, TimelineTrack?, TimelineItem?, float)` and providers `AnimationTimelineContextMenuProvider`, `CutsceneTimelineContextMenuProvider`, `AudioTimelineContextMenuProvider`. The code has an `internal` interface with a second method (`CreateTrackHeaderContextMenu`), implemented by `Animation2dTimelineControl` and `CutsceneTimelinePanel`; there are no separate provider classes.

## Specialized renderers

Planned: `AnimationTimelineItemRenderer` (diamonds with icons) and `AudioTimelineItemRenderer` (waveform). Only `CutsceneTimelineItemRenderer` exists in addition to `DefaultTimelineItemRenderer`. There is no audio timeline and no adapted audio asset type.

## Gameplay and audio timelines

The design cited as future uses: audio timeline (clips, fades, markers), gameplay timeline (triggers, actions, conditions, scripts), particle or camera editor. None exists in the repository.

## Extraction to MGUI

In the medium term, the control could be extracted to `MGUI.Controls.Timeline`, only if it no longer depends on CasaEngine types: it should then depend only on generic UI concepts (control, panel, scrollbar, drawing context, mouse and keyboard events, generic theme) and never on `CutsceneAsset`, the animation asset, `World`, `Entity`, the editor theme palette or the inspector. The current control uses `EditorThemePalette` (`CasaEngine.Editor.Styling`).

## Hit test: areas not produced

`TimelineHitTestArea` declares `TrackHeader`, `Ruler` and `Playhead` in addition to `None`, `TrackBody`, `ItemBody`, `ResizeStart`, `ResizeEnd`. `TimelineHitTest.HitTestTrack` and `HitTestTrackPrecise` only return the last five; the other three areas are declared but not produced.

## Planned migration order and cutscene V1

The design split the migration into nine steps: rename without changing the behavior, add `Duration` and `Kind`, render the items, generic hit test, resize, `ITimelineEditPolicy`, `ITimelineAdapter`, animation adapter, cutscene adapter. Steps 1 to 7 are in the code (the resize is wired but no item enables it, see `timeline-generic.md`); steps 8 and 9 are not in the planned form (see "Per-domain adapters"). The planned minimum for a cutscene V1 (duration, `Kind`, `DrawDurationItem`, block hit test, `MoveItem`, `ResizeItem`, cutscene adapter and policy) was replaced by the read-only Cutscene Timeline panel.

## Planned final usage

```csharp
AnimationTimelineAdapter adapter = new(animationAsset);
TimelineControl timeline = new();
timeline.SetModel(adapter.BuildModel());
timeline.EditPolicy = new AnimationTimelineEditPolicy();
timeline.ContextMenuProvider = new AnimationTimelineContextMenuProvider(adapter);
timeline.PlaybackController = new AnimationTimelinePlaybackController(animationAsset);
```

and the equivalent for the cutscene with `CutsceneTimelineAdapter`, `CutsceneTimelineEditPolicy`, `CutsceneTimelineContextMenuProvider` and `CutsceneTimelinePlaybackController(cutsceneRunner)`. None of these named adapter, provider or controller types exists; `ContextMenuProvider` is `internal`.
