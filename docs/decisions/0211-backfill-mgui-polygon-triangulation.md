# ADR-0211: Filling polygons without DrawSolidPolygon, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-17)
- **Source**: `docs/tasks/archive/mgui-polygon-triangulation-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/mgui-polygon-triangulation-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-07.md`

## Context

The plan covers filling a polygon (`FillPolygon`) and a rectangle in primitives mode (`FillRectangle`) without allocation in both backends, replacing MonoGame.Extended `PrimitiveDrawing.DrawSolidPolygon` with an own triangulation. Tasks T1.1 to T1.4 are done and the final check is CONFIRMED; the plan was fast-forward merged into `develop` (MGUI) and `main` (engine) at the author's request, not pushed. The plan produced no ADR in `docs/decisions` (MGUI ADR 0038 in the MGUI submodule). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P3**: `FillRectangle` in primitives context goes through the same triangulator, on a kept four-vertex array: same triangles as today, no new `Vector2[4]`. Other route rejected: writing the two triangles by hand.
- **P4**: A two-vertex polygon keeps the call to `DrawSolidPolygon` (outline, behavior unchanged); an empty or null polygon throws as today. Other route rejected: reproducing the outline of `DrawPolygon`.
- **E3**: T1.1: the triangulator uses only `Vector2` and integers from MonoGame, so as not to fail the architecture test `Phase4RenderingArchitectureTests` (`MGUI.Shared` names neither `PrimitiveBatch` nor `GraphicsDevice`).
- **E6**: T1.2: a two-vertex polygon is delegated to `DrawSolidPolygon` through a kept `Vector2[2]` when it does not arrive as an array; exceptions unchanged (`ArgumentException` for null or empty, `InvalidOperationException` with the message of `DrawSolidPolygon` when the batch is not ready); the per-length buffers of T5.6 of the follow-up plan are removed, the triangulator reading the list directly; another enumeration is still copied by `ToArray()`.

## Consequences

- `FillRectangle` in primitives context and two-vertex polygons follow the routes fixed by P3 and P4; the rejected routes are those named in the two bullets.
- The triangulator is limited to `Vector2` and MonoGame integers (E3), so that `MGUI.Shared` names neither `PrimitiveBatch` nor `GraphicsDevice`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/mgui-polygon-triangulation-tasks.md`.
