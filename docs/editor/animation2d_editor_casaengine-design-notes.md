# Animation2D editor for CasaEngine: design notes

> **Status:** Design only
> **Verified against:** `9f08ec813`
> **Verification:** code
> **Summary:** Conceptual Animation2D model and editor ideas that the code does not contain: sprite library, clips, interpolation modes, parameterised events, source metadata, a versioned open JSON format, a runtime player, a validation panel and later versions.
> **Code:** none; the real format and editor are in `CasaEngine/Framework/Assets/Animations/` and `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`

The real state is described in [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md). The type names below (`Animation2DAsset`, `AnimationClip2D`, `AnimationPlayer2D`, etc.) are design landmarks: none exists in the repository (`rg` on these names in `*.cs` finds none of them). The real contract is `Animation2dData` and the existing `.anim2d` format, which remains the locked constraint (ADR-0015).

## Inspirations

- Godot AnimationPlayer: tracks that animate properties; to take over: a clear timeline, a direct preview, scrubbing.
- Spine: slots, attachments, draw order.
- Unity Animation Window: timeline, keyframes, preview; to take over: time-based playback, visual selection on the timeline, an inspector synchronised with the selection.
- Tiled: open formats, readable JSON, custom properties.
- PaperZD / Unreal Animation Blueprint: typed notifies and, later, animation graphs, state machine, gameplay transitions.

## Conceptual model of the asset

```text
Animation2DAsset
 ├── SpriteLibrary          (attachments: id, name, texture path, source rectangle, pivot, default offset, properties, source metadata)
 ├── SpriteComposition      (SpritePart: id, name, attachment, position, draw order, visibility, default flip)
 ├── AnimationClips         (AnimationClip2D: name, FrameRate, FrameCount, Loop, tracks, events, properties)
 ├── Events / Notifies
 ├── Metadata
 └── ImportSourceData
```

The model was to separate the available images, the visible parts, the animations, the keyframes, the optional source data and the generic data that CasaEngine can use. An `Animation2DAsset` grouped all the animations of an entity; an `AnimationClip2D` was one animation (`Idle_Down`, `Walk_Down`, `Attack_Left`, `Hurt`, ...), with a `FrameRate` and a `FrameCount` (the real code is in seconds, with no multiple clips in one asset: a `.anim2d` is one animation).

Track types quoted for the long term: attachment, position, visibility, draw order, flip, palette (CLUT if needed), events. The code has the tracks `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY`, `Rotation`, `Corners` (`Animation2dTrackProperty`); it has no palette track and no separate event track (events are in `Events`).

Depending on the import source, the attachments could keep: `originalSpriteId`, `originalTileIndex`, `originalClut`, `originalTPage`, `originalVramX`, `originalVramY`, `originalWidth`, `originalHeight`.

## Keyframes, interpolation and draw order

- A generic keyframe `Keyframe2D { TimeSeconds, Value (object), Interpolation, CustomProperties }`; the code has keyframes typed by property (`Animation2dGuidKeyframeData`, `Animation2dVector2KeyframeData`, `Animation2dBoolKeyframeData`, `Animation2dIntKeyframeData`, `Animation2dFloatKeyframeData`, `Animation2dCornersKeyframeData`).
- Interpolation modes considered: `Step`, `Linear` (position, scale, rotation), `Cubic` (modern animations). The code has only `Animation2dInterpolationMode.Step`. First version of the property tracks: `Step` only; positions and sprites were not to be interpolated automatically while the system stays centred on discrete changes.
- Animatable draw order as an ordered list: `DrawOrderKeyframe { TimeSeconds, List<string> OrderedPartIds }` (a weapon that passes in front of or behind the body, an effect that changes depth, an entity that turns around). The code animates one integer per part (`DrawOrderKeyframes`).
- For a first iteration, a simple `drawOrder` per part was enough.

## Parameterised events

`AnimationEvent2D { TimeSeconds, EventType, EventName, Parameters }` to trigger at a precise time: `PlaySound("step")`, `EnableHitbox("sword")`, `SpawnEffect("slash")`, `DisableHitbox("sword")`; envisaged uses: sounds, visual effects, hitboxes, gameplay flags, script calls, collision moments. The code has `AnimationEventAsset(timeSeconds, eventName, spriteAssetId, targetPartId)` with no separate type and no parameter dictionary.

## Optional source data

An import source can keep raw information for round trip or diagnosis, in an optional block separate from the runtime contract: source identifiers, path or name of the source file, raw properties that are not mapped, values useful for debugging.

```csharp
public sealed class SourceAnimationMetadata
{
    public string SourceId { get; set; }
    public string SourceFile { get; set; }
    public Dictionary<string, string> RawProperties { get; set; }
}
```

The real format has no such block.

## Envisaged open JSON format

Philosophy inspired by Tiled: readable, stable, versioned, extensible, compatible with external tools, with no hidden data reserved to the editor. The example of the design had the keys `formatVersion`, `spriteLibrary.attachments`, `composition.parts`, `clips[].tracks[].keyframes` with an integer `frame`, `targetPartId`, `propertyName`, `valueType`. The real format is different: see [animation2d-composed-format-v1.md](../engine/animation2d-composed-format-v1.md) (keys in `snake_case`, time in `time_seconds`, no `formatVersion`).

## Envisaged runtime

```csharp
public sealed class AnimationPlayer2D { /* Asset, CurrentClip, CurrentFrame, CurrentTime, IsPlaying, Play(clip), Stop(), Update(dt), ApplyFrame(frame) */ }
public sealed class SpriteCompositionRenderer { public void Draw(SpriteCompositionInstance instance); }
public sealed class SpriteCompositionInstance { /* Asset, Parts */ }
public sealed class SpritePartInstance { /* PartId, CurrentAttachmentId, Position, DrawOrder, Visible, FlipX, FlipY */ }
```

The renderer was to respect the current attachment, position, visibility, draw order, flips, a possible palette, colour and opacity. In the code, the equivalent is `Animation2dCompositionSampler` and `Animation2dPartRuntimeState` (data side) played by `AnimatedSpriteComponent`; `Animation2dPartRuntimeState` carries no palette, colour or opacity.

## Validation panel

Checks envisaged, shown in a warnings panel: empty animation, event with a negative time, unsorted event, unknown event type, `changeSprite` with no target sprite, sprite reference not found. Example of display:

```text
Warnings
 ├── Time 0.000s: changeSprite has no sprite target
 ├── Time 0.233s: sprite reference was not found
 ├── Time 0.400s: unknown event type
 └── Timeline: events are not sorted by time
```

The code has a method `BuildValidationMessages` in `Animation2dAssetInspectorPanel` (animation with no part, with no track, unsorted events, a track or an event that targets a missing part) that no code calls: no validation panel is shown. The checks on a negative time, an unknown type and a sprite reference not found are not in it. The editor logs an unresolved sprite (`Logs.WriteException`); the status message that counts unresolved sprites is not shown, because the status text is never placed in a panel (D23, see the "Limitations" of the main document). The method and three other private methods without a caller are D24 ([the review](../audits/retrodoc-review-animation2d.md)).

## Envisaged later versions

- V2: composition of several sprites, parts and slots, property tracks, visibility, animated draw order, timeline authoring, event editing in the inspector, more detailed validation. (Much of this is already in the code: parts, tracks, visibility, draw order, timeline authoring, editing in the inspector.)
- V3: `AnimationGraph2D`, state machine, blend between animations, transition conditions, parameters, gameplay preview, `CharacterController` integration, dialogue and cutscene integration, MGUI UI animation, modern 2D effects. No 2D animation graph or state machine exists in `CasaEngine/Framework/Assets/Animations/`.
