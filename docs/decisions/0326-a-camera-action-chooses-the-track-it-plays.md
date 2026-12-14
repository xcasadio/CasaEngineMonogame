# ADR-0326: A camera action chooses the track it plays

- **Status**: Proposed
- **Date**: 2026-12-14
- **Source**: this chantier: `docs/tasks/cutscene-driven-camera-tasks.md` (choices P8 and P9 approved by the author on 2026-12-14). Amends [ADR-0266](0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md) P4 and P6.

## Context

A cutscene often cuts between several shots on one camera. A camera track component (ADR-0266) holds one `.cameratrack`, named by its serialized `track` and resolved once, when the entity joins a world; a `PlayCameraTrack` can only replay it. A sequence of shots would need one camera entity per shot. Engines in wide use name the clip a camera plays in the action that plays it (a camera clip on a Timeline track).

Facts of the code at `2336c4484`:

- `CameraTrackComponent.track` is read in `InitializeWithWorld`; a blank `track`, a name absent from the catalogue or an asset of another type throws `InvalidDataException` (ADR-0266 P4). The handle on the asset is released with the component.
- `CameraTrackAsset` is immutable and shared by the asset cache, one instance per asset.
- `PlayCameraTrack` and `StartCameraTrack` take only `entity` (and, for the first, `follow` and `bone`, ADR-0320). `TryGetCameraTrackEntity` requires a loaded component.
- The loader checks no unknown key: an engine without a key ignores it.

## Decision

- **D1. An optional `track` key on `PlayCameraTrack` and `StartCameraTrack`.** It names a `.cameratrack` of the catalogue, by name or by GUID (the rule of the component), that the camera plays for this play instead of its own track. It is saved only when given; a value that is not a text is a format error named by its key. `schema_version` does not change. An engine without the key plays the track of the component.
- **P8. The given track is valid for this play.** It is acquired at the `Play` (catalogue, then type, then a synchronous load, shared by the cache), held by the component, and given back at the next `Play`, at `Stop`, at `Detach` and at `Dispose`. A `Play` without `track` plays the track of the component again. A failure makes the action fail, with a message that names the action and the value.
- **P9. The own track of the component becomes optional.** A blank `track` is accepted at the initialization, and the component then plays only by a `track` key. A `track` that is given is still checked at the initialization as before (absent from the catalogue, wrong type). A `Play` with no track at all fails, with a message.
- **D2. One entry.** The component gains an internal `Play(trackAsset, follow)`: the plays of ADR-0320 and ADR-0325 go through the same entry, and the pose through `SetPose`.

Rejected alternatives:

- **The given track replaces the track of the component until a new order (P8 b).** A later `Play` without `track` would replay a track nobody named, and the hold on the asset would have no owner.
- **The component must always name a track (P9 b).** A camera that plays only given tracks would have to name one it never plays.
- **One camera entity per shot.** It repeats the camera and loses the cut on a single camera.

## Consequences

- A camera plays several tracks one after the other, from one cutscene. The tracks are cached assets, shared, never copied.
- Existing files are unchanged: without `track`, both actions behave as before.
- The existing test that requires a blank `track` to throw at the initialization is replaced by one that requires it to be accepted; the two other rows (absent from the catalogue, wrong type) stay.
- The editor offers a `CameraTrack` reference row on both actions (the name is written; the lookup is by name, then by GUID).
- Amends ADR-0266 P4 (the `track` of the component is optional) and P6 (the two actions may name their track).
