# Transform tracks

> **Status:** Implemented
> **Verified against:** `73017720c`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How to make an entity follow keys of position, rotation and scale from a file: the `.transformtrack` asset, the `PlayTransformTrack` action of a cutscene, a track relative to another entity, the order of an update, and the cost of a long track.
> **Code:** `CasaEngine/Framework/Scene/Transform/TransformTrackAsset.cs`, `CasaEngine/Framework/Assets/Loaders/TransformTrackAssetLoader.cs`, `CasaEngine/Framework/Cutscenes/PlayTransformTrackCutsceneActionData.cs`, `TransformTrackPlayback.cs`, `CutsceneDirector.cs`, `Projects/OrientedSpriteSample`

## Objective

Move an entity along a path that a tool exported or that someone wrote by hand, from a few keys to several thousand. For a simple move to a point, `MoveTo`, `MoveBy` and the other gestures of a cutscene need no asset, and `AnimateTransform` ([reference](cutscene_commandes_sequentielles_async_coroutine.md)) holds the few keys of a gesture inside the cutscene. Decision: [ADR-0478](../decisions/0478-transform-tracks-are-an-asset-posed-by-the-director.md).

## The asset

Extension `.transformtrack`, catalogue type `transformtrack`. Times are in seconds, from the start of the track.

```json
{
  "version": 1,
  "position": { "keys": [[0, 0, 0, 0], [0.5, 2, 0, 0, "step"], [1.25, 2, 3, 0]] },
  "rotation": { "keys": [[0, 0, 0, 0, 1], [1, 0, 0.7071068, 0, 0.7071068]] },
  "scale": { "keys": [[0, 1, 1, 1], [1.25, 2, 2, 2]] }
}
```

- **Channels.** `position`, `rotation` and `scale` are optional, at least one is needed, and each has its own times. A channel that is absent is never written: the entity keeps its value.
- **Keys.** `[time, x, y, z]`, or `[time, x, y, z, w]` (a quaternion) for a rotation. Times start at 0 or later and increase strictly.
- **Between two keys**, the left one decides: `"linear"`, the default, or `"step"`, which holds its value until the next key and then jumps. A rotation takes the shortest arc and is normalised at load.
- **Outside the keys**, a channel holds its first or its last value. The duration of the track is the time of its last key, all channels together.
- An invalid file is refused at load with the name of the file, the channel and the index of the key. Unknown fields are ignored.

## In a cutscene

```json
{ "type": "PlayTransformTrack", "entity": "$hero", "track": "hero-path", "relative_to": "stage", "wait": "end" }
```

| Field | Required | Meaning |
|---|---|---|
| `entity` | yes | The entity that follows the track, or `$role`. Its root receives the values. |
| `track` | yes | Name or id of a catalogued `.transformtrack`. |
| `relative_to` | no | Another entity, or `$role`. The position and the rotation of the track are then in its frame, read at each update. |
| `wait` | no, `end` | `end` ends the action with the track; `none` goes on at once. |

- **Reference.** Its scale is ignored: distances stay in units of the world, and the scale of the track is the scale of the entity.
- **Order.** The director poses its tracks right after its clock, before the entities are updated, in the order they started. A track relative to an entity that an older track moves reads the pose of the same update. A reference moved by its own update, or by a gesture such as `MoveBy`, is read as that update left it.
- **Frame rate.** The pose is computed from the time since the start, never added up: the state at a given time is the same at 30, 60 or 144 images per second. On a clock the game advances, step k shows the pose of step k.
- **Jumps** are drawn as cuts, not as fast movements, when the rendering interpolates between updates.
- **End.** The last pose is written exactly and stays. `Stop`, a failure or a replacing `Play` ends every track of the play, `wait: "none"` included, and leaves the entities where they are. Another track started on the same entity replaces the first one, whose action ends.
- **An entity or a reference that leaves the world** fails the play when the action waits, and ends the track with a warning otherwise.

## From code

```csharp
var cursor = new TransformTrackCursor();
TransformTrackSample sample = track.Sample(seconds, ref cursor);
```

`TransformTrackAsset` is immutable and shared; each reader has its own cursor. `HasPosition`, `HasRotation` and `HasScale` say which values the track gives.

## Cost

- Sampling allocates nothing. The cursor makes a track that is followed cost the same whatever its number of keys; a jump in time costs a binary search.
- The file is read when the action starts, unless the asset is already loaded.
- Measured on 2026-12-24 with a Debug build on a loaded machine, for 5000 keys in each of the three channels (446 KiB): 31 ms and 51 ms for two loads, 0.67 µs for one sample, and no allocation while sampling.

## Limitations

- No editor for the keys, no curve other than linear and step, no loop, no blend between tracks.
- A gesture and a track on the same entity are not arbitrated: the last to write wins, which is the track.
- A wait ends at most one update after the track. Place instants that must be exact with `At` in a `Parallel`.
- The timeline of the editor shows the length of the track when a preview world is chosen.

## Verified examples

- `Projects/OrientedSpriteSample/CutsceneWorldSample.json`: a walker follows a track relative to an entity of the set, with a jump and an animated scale.
- `CasaEngine.Tests/Scene/TransformTrackAssetTests.cs` and `CasaEngine.Tests/Cutscenes/PlayTransformTrackCutsceneActionTests.cs`.
