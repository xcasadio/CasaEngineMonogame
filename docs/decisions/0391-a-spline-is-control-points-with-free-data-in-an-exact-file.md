# ADR-0391: A spline is raw control points with free data, saved in a file that keeps every bit

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-spline-asset/design.md` (decisions 1 to 6, 9 and 11); author's decisions of 2026-12-23 for the RacingGame editor project, recalled in `openspec/changes/add-spline-asset/proposal.md`

## Context

- The engine had no reusable 3D curve. `CameraTrackAsset` is immutable and indexed by video frame; `FloatCurve` is a scalar curve of particles.
- The first consumer, the RacingGame repository, has closed curves of raw points, sampled by `Vector3.CatmullRom`, and lists of named positions that lie off the curve and are read in order. Its conversion must keep every value bit for bit.
- The usual float writing of the engine is not exact: the float of bits `0x15AE43FD` is written `7.038531E-26`, read as a double, and rounds to `0x15AE43FE`.
- At parameter 1, `Vector3.CatmullRom` does not always return the end point: 7 561 cases in 20 000 draws.

## Decision

- `Spline` holds the data and the computations; `SplineAsset` only adds the identity of an asset. A curve can exist without a file.
- A curve has one interpolation mode for all its segments: linear, uniform Catmull-Rom or cubic Bezier. Catmull-Rom calls `Vector3.CatmullRom` as it is, so that its results have the same bits.
- A place on the curve is a segment and a parameter, never their sum, which would lose bits. The result at parameter 1 is the raw one; the exact point is the next segment at 0.
- The curve carries three kinds of free data, whose names the engine never interprets: channels (one value per point), ranges (two places on the curve) and markers (a free position and a value, attached to no point).
- When points are inserted or removed, channel values stay with their point and the ends of the ranges move to the segment that takes the place of theirs. An insertion by index counts as a cut in the middle of the segment. A range that covers a whole closed curve keeps covering it.
- The arc length is measured along chords, in local space, into a table built on demand and never saved. The accepted error is 1e-4 of the length.
- The file is `.spline`, in JSON. The runtime reads it and refuses an invalid file with the file, the element and the field; only the editor services write it.
- The writer keeps the shortest text of a float when reading it as a double gives the same bits back, and writes the widened double otherwise.
- `.spline` is an engine format for the file preview of the editor, which does not open it as text.

## Consequences

- A consumer may replace its own calls to `Vector3.CatmullRom` by the spline, or keep them, with the same result. A test holds frozen bits, so a MonoGame update that changes the formula is seen.
- Any JSON reader that reads doubles gets the exact values.
- The other assets keep the usual, inexact float writing. Changing it would touch every format and needs its own decision.
- A mode per point would be a compatible addition. Tangent kinds (aligned, broken) are a rule of the editing tool, not of the format.
- Unknown keys of a file are ignored, and lost when the file is written again.
- With a non-uniform scale on the component, the length of the curve is not its length in the world.
