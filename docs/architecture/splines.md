# Splines architecture

> **Status:** Implemented
> **Verified against:** `4852a179e`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a curve is stored, evaluated, measured, edited, shared between components and written without losing a bit.
> **Code:** `CasaEngine/Framework/Splines/`, `CasaEngine/Framework/Assets/Loaders/SplineAssetLoader.cs`, `CasaEngine/Framework/Scene/Entities/Components/SplineComponent.cs`, `CasaEngine.EditorServices/Splines/EditorSplineAssetJsonWriter.cs`

## Solutions and projects

| Project | Content |
| --- | --- |
| `CasaEngine` | the curve, the asset and its reader, the component |
| `CasaEngine.EditorServices` | the writer of `.spline` files |
| `CasaEngine.Demos` | `SplineDemo` and `Content/Splines/demo.spline` |
| `CasaEngine.Tests` | `Splines/`, one test file per part |

## Runtime and editor boundary

The runtime reads `.spline` files and never writes them. Writing is in `EditorSplineAssetJsonWriter`, called by `EditorAssetJsonSerializer`. The edit session is in the runtime: a game can offer the same gestures as an editor (`SplineDemo` does).

## Dependencies

- `Spline` depends on the MonoGame vectors only. It knows neither the asset, nor the component, nor the world.
- `SplineAsset` depends on `Spline`, `ObjectBase` and Newtonsoft.Json.
- `SplineComponent` depends on `Spline`, `SplineAsset`, `AssetContentManager` and `SceneComponent`.

```mermaid
flowchart LR
  File[".spline file"] --> Loader["SplineAssetLoader"] --> Asset["SplineAsset"]
  Asset -->|shared Spline| Component["SplineComponent"]
  Code["game code"] -->|RuntimeSpline| Component
  Component -->|Revision, IsEditing, SplineChanged| Reader["game or tool"]
  Asset --> Writer["EditorSplineAssetJsonWriter"] --> File
```

## Responsibilities

- `Spline` (`sealed partial`): `Spline.cs` holds points, revision, notification, session and copies; `Spline.Data.cs` channels, ranges and markers; `Spline.Evaluation.cs` positions and directions; `Spline.ArcLength.cs` distances; `Spline.Splitting.cs` the edits that start from the shape.
- `SplineEditSession`: the state of one gesture and the content from before it.
- `SplineAsset`: identity, reading and checking of a file.
- `SplineComponent`: placement, hold on the asset, relay of the changes, bounds.

`GetSegmentPoints` (`Spline.cs`) is the one place that decides the neighbours of a segment, for the evaluation, the length and the channels. At the ends of an open curve the missing neighbour is the end point itself.

## Entry points

- `new Spline()`, `SplineAsset.Parse` and `SplineAsset.LoadFromFile`.
- `AssetLoaderRegistry` registers `SplineAssetLoader` for `SplineAsset`; the extension is `Constants.FileNameExtensions.Spline`.
- `SplineComponent.InitializeWithWorld`.

## Lifecycles

**Edit session.** `BeginEdit` clones the curve into `SplineEditSession.Origin`. Each effective change sets `HasChanges` and reports `Preview`. `Commit` keeps the content, `Cancel` copies `Origin` back; both report only if something changed during the session. A commit reports even when the curve came back to its first content, because previews were built meanwhile. `Dispose` cancels an open session.

**Component.** `InitializeWithWorld` acquires the asset and subscribes to the curve; entering again with the same asset manager does nothing. `Detach` unsubscribes, releases the handle and moves `Revision` without an event if the curve is lost.

## Update and render order

Not applicable: the system has no update and draws nothing. A curve is computed when it is read. `SplineDemo` draws its lines itself with `Line3dRendererComponent`.

## Data flows

- **Position**: `EvaluatePosition` calls `Vector3.Lerp`, `Vector3.CatmullRom` or a Bezier form in double. The Catmull-Rom call is never rewritten: a consumer relies on the same bits as MonoGame ([ADR-0391](../decisions/0391-a-spline-is-control-points-with-free-data-in-an-exact-file.md)), and `SplineEvaluationTests` compares them.
- **Derivative and length**: `GetCubic` turns a segment into a cubic in double, which has no exact reference to respect.
- **Distance**: a table keeps the distance at 64 steps per segment, each measured along two chords. `GetLocationAtDistance` does a binary search, then a linear blend inside the step.
- **Free data when the points change**: `RemapRanges` moves the ends of the ranges through one mapping per edit. A range that covers a whole closed curve keeps covering it (`CoversLoop`).

## Memory and ownership

- `AssetContentManager` owns the `SplineAsset`; each component holds it through an `AssetHandle<SplineAsset>` between its entry in a world and `Detach`.
- The curve of an asset is one instance for all its holders, and is never replaced: `SplineAsset.Load` copies the read content into it. A game that changes its curve sets a clone as `RuntimeSpline`, which takes precedence and is never saved. A clone of the component refers to the same `RuntimeSpline`.
- Caches: the distance table belongs to the curve, the local box to the component. Both are checked against a revision when read.

## Threading

No threading found. A curve is used on the game thread; its table is built by a read, so two concurrent reads are not safe.

## Events

- `Spline.Changed` is raised after the change, with the curve up to date. While its handlers run, every change is refused, so a handler always sees one stable content. Every handler is called even if one throws; the exception then reaches the caller, or an `AggregateException` for several (`SplineHandlerErrors`), and the curve stays usable. `SplineComponent.SplineChanged` follows the same rule.
- `SplineComponent.SplineChanged` relays it in a world, and reports the replacement of the curve.
- `Revision` moves before the event, and with the end of a session that changed the curve. A session that changed nothing does not move it, so a reader that built a preview must also build everything once `IsEditing` is false. Comparing it is the recommended way to follow a curve ([ADR-0392](../decisions/0392-spline-changes-have-a-revision-and-an-edit-session.md)).

## Serialization

- The format is described in [the guide](../engine/splines.md#configuration). The file has no version number; unknown keys are ignored.
- The reader parses a number as a double and rounds it to a float, integers of any size included. Newtonsoft drops the sign of an integer `-0`: `SplineAsset.Parse` reads it from the text, but `SplineAsset.Load` receives a `JObject` where it is already lost. The writer always writes `-0.0`.
- A duplicate key is refused. The writer refuses an asset without a name, before the file is opened.
- `EditorSplineAssetJsonWriter.Number` keeps the shortest text of the float when that way of reading gives the same bits back, and writes the exact double otherwise. `SplineAssetRoundTripTests` checks 100 000 random finite patterns and the known difficult values.
- The generic helper `EditorJsonSaveHelper.Save` for a `Vector3` does not have this guarantee: the same tests show it loses the value `0x15AE43FD`. The other asset types that use it can lose the last bit of a number.
- A tangent is omitted only when all its bits are zero, and the three data lists when they are empty.

## Asset pipeline

There is no import step. A `.spline` file is listed in the asset catalog and read by `SplineAssetLoader`; see [assets.md](assets.md). `AssetPreviewClassifier` lists the extension among the assets, so that the file is not opened as text.

## Errors

- `Spline` checks its arguments before it changes anything: a refused call leaves the curve as it was.
- `SplineAsset` throws `InvalidDataException` with the file, the element and the field. A refused `Load` leaves the curve unchanged.
- `SplineComponent` writes one error in the log when its asset cannot be loaded, and goes on without a curve.

## Extension points

- A consumer adds meaning with the names of channels, ranges and markers; the engine needs no change.
- Tools read `Spline`, `Revision` and `IsEditing` of the component. There is no interface and no registry of interpolation modes: a new mode is a change of `SplineInterpolation`, of the evaluation, of the reader and of the writer.

## Performance constraints

- Evaluation, channel reading, range tests and distance queries at a constant revision allocate nothing; tests check it with `AllocationWindow`.
- The distance table is measured again entirely after any change, even of a channel, because it follows the single revision of the curve.

## Patterns in use

- Revision polling, with an event as a complement (`Spline`, `SplineComponent`).
- Snapshot to cancel (`SplineEditSession.Origin`).
- Partial class split by subject (`Spline.*.cs`).

## Related ADRs

- [ADR-0391](../decisions/0391-a-spline-is-control-points-with-free-data-in-an-exact-file.md): the data model and the exact file.
- [ADR-0392](../decisions/0392-spline-changes-have-a-revision-and-an-edit-session.md): the revision, the session and the shared instance.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles on assets.
