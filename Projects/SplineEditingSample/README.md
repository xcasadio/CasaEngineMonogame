# SplineEditingSample

A project with no gameplay code, made to edit a spline in the editor. A spline draws nothing in the game, so running the project shows an empty view.

## Content

- `circuit.spline`: a closed Catmull-Rom curve of eight points, with a channel `width`, a range `tunnel` and two markers.
- `SplineWorld.world`: two entities that place this same curve, `circuit` and `circuit-turned` (moved, turned and scaled), and a camera for Play.
- `remote-drag-check.json`: the edits below, as a script for the remote control.

## Try it

1. Open `SplineEditingSample.json` in the editor and select `circuit` in the Hierarchy.
2. The default view is close to the origin: press F with the pointer in the view to frame the curve.
3. Click a point and drag an axis. Both curves change, because they share the asset. Ctrl+Z puts it back in one step.

The full list of gestures is in [the guide](../../docs/editor/viewport-component-handles.md#workflow).

## Check without a mouse

Work on a copy: the script saves the project. Start the editor with `--remote --project <copy>/SplineEditingSample.json`, then:

```bash
casa-editor run <copy>/remote-drag-check.json
```

It drags point 2 in three steps with a capture in the middle, undoes, cancels a drag, inserts and deletes a point, saves, undoes and saves again. With the default view the capture shows only a corner of the curve: frame `circuit` first (key F) to see all of it. The script stops at the first error. At the end, `circuit.spline` holds the same values as at the start.
