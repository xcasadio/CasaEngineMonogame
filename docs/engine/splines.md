# Splines

> **Status:** Implemented
> **Verified against:** `4852a179e`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** 3D curves through control points, with named data along them: made by code or read from a `.spline` asset, placed in a world by `SplineComponent`, followed at constant speed, and edited with a revision number and an edit session.
> **Code:** `CasaEngine/Framework/Splines/` (`Spline`, `SplineEditSession`, `SplineAsset`), `CasaEngine/Framework/Scene/Entities/Components/SplineComponent.cs`, `CasaEngine.EditorServices/Splines/EditorSplineAssetJsonWriter.cs`, `CasaEngine.Demos/Demos/SplineDemo.cs`

## Objective

A `Spline` describes a path: a patrol route, a road, a rail for a camera. The game reads positions and directions from it, and attaches its own values to it (a width, a roll, a tunnel). The engine gives no meaning to these names and builds no mesh from the curve.

![The Spline demo: a closed curve, an orange range, two cyan markers, posts at equal distances and the cube that follows the curve](../images/engine/splines-demo.png)

## Concepts

- **Point** (`SplinePoint`): a position, and two tangents (`TangentIn`, `TangentOut`) that are offsets from the position. Only the Bezier mode uses the tangents.
- **Segment**: the part between two points. An open curve of N points has N - 1 segments, a closed one has N. Below two points there is none.
- **Location** (`SplineLocation(Segment, T)`): a place on the curve, with `T` between 0 and 1 inside its segment. `T` is not a distance: equal steps of `T` are longer where the points are far apart.
- **Interpolation** (`SplineInterpolation`): `Linear`, `CatmullRom` (default, passes through every point) or `Bezier`.
- **Channel** (`SplineChannel`): a named number per point, blended along the segments (`Step`, `Linear` or `CatmullRom`).
- **Range** (`SplineRange`): a named part between two locations, both included.
- **Marker** (`SplineMarker`): a named position with a number, stored with the curve but not attached to a point.
- **Revision**: a number that moves with every effective change of the curve.
- **Edit session** (`SplineEditSession`): a gesture that can be cancelled. Changes made while it is open are previews.

## Features

- Position, derivative and unit direction at any location, in the three modes.
- Length of the curve and of a segment, and conversion between a distance and a location.
- Free data: channels, ranges and markers. Ranges and channel values follow the points that are inserted or removed.
- `SplitSegment` adds a point on the curve; `ComputeSmoothTangents` gives the Bezier mode the shape of the Catmull-Rom mode.
- `Clone`, `CopyFrom` and `ContentEquals` (bit for bit: 0 and -0 differ).
- `.spline` assets that keep every bit of every number.
- `SplineComponent`: places a curve in a world and relays its changes.

## Prerequisites

To use a `.spline` file through its identifier, it must be in the asset catalog of the project ([assets.md](assets.md)). A file can also be loaded by its path, and a curve made by code needs no file.

## Configuration

A `.spline` file is JSON. This example is the one read by `SplineAssetLoadTests.TheExample_LoadsWithAllItsValues` (`CasaEngine.Tests/Splines/SplineAssetLoadTests.cs`):

```json
{
  "id": "5f0c7f0e-6f0b-4a53-9a3e-0b8d4f5a1c22",
  "name": "patrol",
  "interpolation": "catmull_rom",
  "closed": true,
  "points": [
    { "position": { "x": 1593.86609, "y": 943.755737, "z": 102.217514 } },
    { "position": { "x": 1325.83545, "y": 832.348, "z": 53.6925468 } },
    {
      "position": { "x": 1195.86243, "y": 693.090454, "z": 32.3657455 },
      "tangent_in": { "x": -10.0, "y": 0.0, "z": 0.0 },
      "tangent_out": { "x": 10.0, "y": 0.0, "z": 0.0 }
    }
  ],
  "channels": [
    { "name": "width", "default": 1.0, "interpolation": "linear", "values": [ 1.0, 1.5, 1.0 ] }
  ],
  "ranges": [
    { "name": "covered", "start": { "segment": 0, "t": 0.25 }, "end": { "segment": 1, "t": 0.5 } }
  ],
  "markers": [
    { "name": "width", "position": { "x": 1098.04626, "y": 485.563965, "z": 44.23577 }, "value": 1.8 }
  ]
}
```

| Key | Values | When absent |
| --- | --- | --- |
| `id`, `name` | a GUID, a text that is not empty | error |
| `interpolation` | `linear`, `catmull_rom`, `bezier` | `catmull_rom` |
| `closed` | `true`, `false` | `false` |
| `points` | list; each has `position`, and may have `tangent_in` and `tangent_out` | error; an absent tangent is zero |
| `channels` | list; `name` (unique), `default`, `interpolation` (`step`, `linear`, `catmull_rom`), `values` (one per point) | none; `default` 0, `interpolation` `linear` |
| `ranges` | list; `name`, `start` and `end`, each with `segment` and `t` | none |
| `markers` | list; `name`, `position`, `value` | none; `value` 0 |

A `SplineComponent` saves one key of its own, `spline_asset_id`.

## Required components

`SplineComponent` is a `SceneComponent`: root or child of an entity. The points are in its local space, so its position, orientation and scale place the curve. It draws nothing. A game that only needs the mathematics can use a `Spline` with no component.

## Visible lifecycle

1. When the entity enters a world, the component takes its asset, reports its first curve with `SplineChanged` (`Committed`), and starts to follow its changes. An asset that cannot be loaded gives one line in the log, and `Spline` stays null.
2. In the world, each change of the curve moves `Revision` and raises `SplineChanged`. Setting `SplineAssetId` or `RuntimeSpline` replaces the curve, which is reported as `Committed`.
3. At `Detach`, the component gives the asset back. `Revision` moves if the curve is lost, with no event. A `RuntimeSpline` is kept.

## C# usage

The types are in `CasaEngine.Framework.Splines`, the component in `CasaEngine.Framework.Scene.Entities.Components`.

**Create a curve by code** (calls taken from `SplineEditingTests.CreateSpline` and `SplineDataTests`):

```csharp
var spline = new Spline { Closed = closed };
for (int i = 0; i < pointCount; i++)
{
    spline.AddPoint(new SplinePoint(new Vector3(i, i * i, -i)));
}

int channel = spline.AddChannel("width", 1f);
spline.AddRange(new SplineRange("covered", start, end));
spline.AddMarker(new SplineMarker("sign", Vector3.One, 1f));
```

**Load a file and place a copy of its curve** (`SplineDemo.Initialize`):

```csharp
// The curve of an asset is shared by everyone who holds it: a game that changes its curve works on a copy.
var asset = game.AssetContentManager.LoadFromFile<SplineAsset>(SplineFileName);
_spline = new SplineComponent { RuntimeSpline = asset.Spline.Clone() };
world.AddEntity(new Entity { Name = "spline", RootComponent = _spline });
```

A game that never changes the curve sets `SplineAssetId` instead: every component then shares the curve of the asset.

**Follow the curve at constant speed, and read a channel** (`SplineDemo.MoveCube`):

```csharp
_distance = (_distance + CubeSpeed * elapsedSeconds) % spline.Length;
var location = spline.GetLocationAtDistance(_distance);
_cube.LocalPosition = _spline.EvaluateWorldPosition(location);
_cube.LocalScale = new Vector3(spline.EvaluateChannel(_sizeChannel, location));
if (_spline.TryEvaluateWorldDirection(location, out var direction))
{
    _cube.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathF.Atan2(-direction.X, -direction.Z));
}
```

**React to changes.** Compare the revision once per update. While `IsEditing` is true, rebuild only what is light, and remember that this build was a preview. Rebuild everything when `IsEditing` is false, if the revision moved or if the last build was a preview (`SplineDemo.Update`):

```csharp
if (_spline.Revision != _builtRevision || (_builtAsPreview && !_spline.IsEditing))
{
    _builtRevision = _spline.Revision;
    _builtAsPreview = _spline.IsEditing;
    BuildLine();
    if (!_builtAsPreview)
    {
        PlacePosts();
    }
}
```

The second condition matters: a session that ends without a change does not move the revision. If a change made just before that session was first seen while it was open, only a preview was built for it (`SplineEditingTests.APollingReader_BuildsEverythingAfterASessionWithoutChange`).

This needs no subscription and handles any number of changes per frame. A handler of `Changed` or `SplineChanged` should only raise a flag.

**Edit with a gesture that can be cancelled** (from `SplineDemo.UpdateGesture` and `EndGesture`):

```csharp
_session = spline.BeginEdit();
spline.SetPointPosition(MovedPoint, _movedFrom + new Vector3(0f, height, 0f)); // as often as needed
_session.Commit(); // or _session.Cancel(), which gives back the content of before, bit for bit
```

`Dispose` cancels a session that is still open, so a short edit can use `using`.

## Verified examples

- **Spline demo**, theme Scene and views (`CasaEngine.Demos/Demos/SplineDemo.cs`, `CasaEngine.Demos/Content/Splines/demo.spline`). Run on 2026-12-23 with `CASAENGINE_START_DEMO="Spline demo"` and a capture, once alone and once with each value of `CASAENGINE_SPLINE_DEMO_SAMPLE` (`hold`, `commit`, `cancel`): exit code 0, no error or warning in the log. In the captures the line follows the moved point, the posts wait for the commit, and a cancel restores the curve. The keys and the gamepad buttons were not tried by hand.
- **Tests** of `CasaEngine.Tests/Splines/`: points and sessions, data, evaluation, arc length, splitting, loading, round trip, component, file of the demo. They pass on this code.

## Editor integration

- `SplineComponent` is offered by Add Component under the name `Spline` (`SplineComponentTests.AddComponent_OffersTheSpline`).
- `EditorAssetWriterService.SaveAsset` writes a `SplineAsset`.
- The points, tangents and markers are edited in the World Viewport, the channels, ranges and markers in the Inspector: see [the guide of the component handles](../editor/viewport-component-handles.md).
- There is no document type for a `.spline` file and no command that creates one: write it by hand or copy one.

## Constraints

- Read and change a curve on the game thread only: the distance table is built by the first read. A background computation works on a `Clone`.
- `Changed` must not modify the curve: the attempt throws `InvalidOperationException`.
- Only one edit session can be open on a curve.
- Every number must be finite. Channel names are unique and case-sensitive; names of ranges and markers may repeat.
- `SplineAsset.Spline` is one shared instance: a change made by a game is seen by every holder of the asset. Work on a copy.

## Limitations

- In Linear and in Catmull-Rom, the position at `T` = 1 may differ from the end point by a rounding error. For the exact point, read the next segment at 0.
- Lengths are in the local space of the curve. Under a component with a scale, a constant step of distance is not a constant speed in the world unless the scale is taken into account.
- The length is measured along 128 chords per segment, a little short of the true one: less than 1e-4 of it on the curves of the tests. Equal steps of distance give arcs equal within 1 percent on the same curves, with no drift along the curve.
- `SplitSegment` keeps the shape in Linear and Bezier. In Catmull-Rom the curve passes through the new point but changes a little around it.
- A direction does not exist where the derivative is zero: between points at the same place, or at a Bezier point whose tangent on that side is zero. `TryEvaluateDirection` returns false there.
- On an open curve, a range whose end comes before its start holds nothing. On a closed curve it passes through the junction.
- A marker does not move with the points.
- A handler of `Spline.Changed` that is never removed keeps its owner in memory, the code of a plugin included. Reading `Revision` avoids it ([ADR-0405](../decisions/0405-spline-changes-have-a-revision-and-an-edit-session.md)).
- Unknown keys of a `.spline` file are ignored when it is read, so they are lost when the editor services write it again.

## Performance

- Evaluations and range tests allocate nothing (`AllocationWindow` tests in `CasaEngine.Tests/Splines/`).
- The first distance query after a change measures the whole curve again; the table is reused, and grows only when the curve has more segments. Avoid mixing changes and distance queries in one loop.
- `SplineComponent.GetBoundingBox` samples 32 steps per segment, again only after a change of revision.
- `BeginEdit` copies the curve once, to be able to cancel.

## Common errors

- `InvalidDataException`: the `.spline` file is invalid. The message names the file, the element and the field, for example a channel whose number of values is not the number of points. A key written twice in an object is refused too.
- `InvalidOperationException` "An edit session is already open on this spline.": a session was neither committed, cancelled nor disposed.
- `InvalidOperationException` from `Commit` or `Cancel`: the session is already closed.
- `InvalidOperationException` from `SplineComponent.EvaluateWorldPosition`: the component has no curve, because it is outside a world, has no asset, or the asset could not be loaded.
- `ArgumentOutOfRangeException` from a distance or an evaluation: the curve has no segment, or the location is not on it.
- A `SplineChannel` kept after its channel was removed, or after a cancel or a `CopyFrom` that leaves no channel of that name, no longer follows the curve: ask `GetChannel` again. When the name is still there, the view goes on following.
- `InvalidOperationException` when a `.spline` asset is saved: the asset has no name, and the engine would refuse the file.

## Links

- [Architecture of the splines](../architecture/splines.md)
- [assets.md](assets.md): catalog, loading by type, handles
- [demos-and-samples.md](demos-and-samples.md): how to start the demo
- [ADR-0404](../decisions/0404-a-spline-is-control-points-with-free-data-in-an-exact-file.md): data model and file
- [ADR-0405](../decisions/0405-spline-changes-have-a-revision-and-an-edit-session.md): changes and edit session
