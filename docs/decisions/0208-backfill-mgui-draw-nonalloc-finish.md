# ADR-0208: Finishing allocation-free MGUI drawing, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-17)
- **Source**: `docs/tasks/archive/mgui-draw-nonalloc-finish-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/mgui-draw-nonalloc-finish-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-06.md`

## Context

The plan covers drawing the remaining MGUI cases without allocation and with the same rendering: polygon outline, clip geometry of the shapes, the `MGRatingControl` triangle, `MGHighlightBorderBrush` animations and a tab drag that changes group. All tasks (T0.1 to T2.2) are done; the plan was fast-forward merged into `develop` (MGUI) and `main` (engine) at the author's request, nothing pushed. The plan says no public API and no architecture decision changes. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P2**: Outline: same geometry and same call order, without an iterator or a temporary array (loop by index over the edges, last edge toward the first vertex only if there are more than two vertices, as `SelectConsecutivePairs(true)`); winding direction computed by the same sum in the same order as `DetermineWindingOrder`; `SpriteBatch.DrawPolygon` kept (measured at 0).
- **P3**: Clip geometry: the shape keeps one entry (geometry triangulated by `PolygonTriangulator` and its `ClipDefinition`) per usage (`.Fill` and `.Self` for `MGEllipse` and `MGPolygon`; one per filled closed figure plus its own clip for `MGPathLite`), kept as long as the reference of the source vertex array, the translation and the target bounds are the same, rebuilt (new definition, never rewritten in place) otherwise.
- **P4**: `MGHighlightBorderBrush`: same algorithm, kept collections, same vertices and rectangles in the same order (`Distinct`: first occurrence kept); both `Draw` overloads handled, and for `Progress` and `Scan` both paths (square-corner box, rounded-corner ring). The plan wrote "kept by the instance"; done per thread (see E7).
- **E2**: T1.1: in sprite context, a clockwise polygon is read by a reverse-order view kept by the transaction (`ReversedPolygonView`) instead of a copied buffer (deviation from the task text, accepted).
- **E3**: T1.1: winding direction computed in two kept variants to stay bit-exact (closed array for the inner edges in primitives, open array for the `EnsureWindingOrder` test in sprites); the `StrokeAndFillPolygon` of MGUI always passes a null direction, the engine one forwards the received direction, as before.
- **E4**: T1.2: `MGTriangulatedClipEntry` (internal, `MGVectorShapeHelper.cs`) keeps the source array reference, the translation, the target bounds and the definition; `CreateTriangulatedClipGeometry` and `MGElement.CreateGeometryClipDefinition` stay unchanged, with no product caller; no change in the engine.
- **E5**: T1.2, a reviewer's P2 finding corrected: the rebuild redoes the original sequence (`EnsureWindingOrder` on a copy, then triangulation which re-tests the direction); test on 150 crossed polygons.
- **E6**: T1.3: the triangle branch of `MGRatingControl` goes through `GetScaledVertices`, draws the three edges by index in the order of `SelectConsecutivePairs(true)` and computes minimum and maximum in one loop with strict comparisons; only `MGRatingControl.cs` changes in the product code.
- **E7**: T1.4, deviation from P4 accepted and reported to the author: `MGHighlightBorderBrush` buffers kept per thread (`[ThreadStatic]`) and not per instance (convention of `MGUI.Core`: `PolygonVerticesBuffer`, `MGDockedBorderBrush`, `MGRatingControl`, `UISymbolDrawing`); corner dictionary kept, outer-corner dictionary replaced by a switch; existing behavior kept (background brush drawn twice by the contract on square corners).
- **E9**: T1.5: issue 2 of P5 (cause in the dock files): `MGDockTabItem.UpdateVisuals` recreated the accent edge brush at each hover change; the brush is kept with its color (`GetAccentBrush`), like `MGDockSplitterBar`; consequence: the `MGRectangle` of the edge no longer notifies `Fill` when the color is unchanged. Investigation and fix done in the main session.

## Consequences

- The `MGHighlightBorderBrush` buffers are per thread (`[ThreadStatic]`), which deviates from the plan text of P4 ("kept by the instance"); the deviation was accepted and reported to the author.
- The `MGRectangle` of the dock tab accent edge no longer notifies `Fill` when the color is unchanged (E9).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/mgui-draw-nonalloc-finish-tasks.md`.
