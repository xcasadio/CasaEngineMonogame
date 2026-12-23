# 2D / 2.5D / 3D collision architecture - design notes

> **Status:** Design only
> **Verified against:** `cd06e20b1`
> **Verification:** code
> **Summary:** Proposals of the collision architecture that the code does not contain: world presets, an `ISimulationSpacePolicy` interface with a matrix render transform, disc and hull lowering of 2D shapes, a Convex2D optimisation and a tile-backed collision field.
> **Code:** none; the built part is described in [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md)

These items were described in the architecture document but do not exist in the code (`CasaEngine/Engine/Physics/`, checked again on 2026-12-23 with a text search for each name). They are proposals, not APIs.

## World presets

A world would pick a preset - data, not code:

| Preset | Space policy | Flags | World gravity | Notes |
|---|---|---|---|---|
| `Full3d` | `Identity3d` | full dynamics, CCD | `(0, -9.81, 0)` | default behaviour |
| `Planar2d` | `Planar2d(XY, extrusion 1)` | full dynamics | `(0, -g, 0)` | physics platformer; bodies locked to the plane by default |
| `TopDownElevation` | `TopDownElevation` | `CollisionsOnly` | `Vector3.Zero` | 2.5D ARPG; gravity and friction handled by gameplay on the elevation axis; everything as ghost objects + fields |

`PhysicsEngineSettings` would be extended (additively): channel and profile table loaded from the project data. Today no preset and no preset type exists; the policy is chosen per world (`World.SpacePolicyName`) but gravity and flags are global, and the channel table is filled in code. `PhysicsEngineFlags.CollisionsOnly` is read by no engine code. The `Full3d` gravity of this proposal is -9.81, while the code default (`PhysicsEngineSettings.Gravity`) is -9.87 ([D8](../audits/retrodoc-review-physics-and-collision.md) of the review).

## `ISimulationSpacePolicy` interface

Proposed conceptual shape; the code has a class `SimulationSpacePolicy` with virtual methods:

```csharp
// possible name: ISimulationSpacePolicy - conceptual shape
public interface ISimulationSpacePolicy
{
    void ApplyDefaultConstraints(PhysicsDefinition definition);
    Shape3d Lower(Shape2d shape);

    // render pose derived from the logical pose (identity by default)
    Matrix DeriveRenderTransform(in Vector3 logicalPosition, in Quaternion logicalRotation);
}
```

In the code, the render derivation is `DeriveRenderPosition(Vector3)` (translation only), not a matrix, and `Planar2d(plane, extrusion)` has no plane parameter: the XY plane is hard-coded in `Planar2dSimulationSpacePolicy`, and the extrusion is `ExtrusionDepth` on the base class. A long-term integration was mentioned: projecting the render pose in the pipeline itself (today `RenderProjectionComponent` does it).

## Lowering of 2D shapes

Proposed: `Rectangle` to `Box(w, h, extrusion depth)`, `Circle` to `Cylinder` on the axis normal to the plane, `Polygone` to an extruded hull (v2). In the code, only the rectangle (`Box`) and the circle (`Sphere`) are lowered; a line, a polygon and a compound throw `NotSupportedException`. Lowering the circle to a disc (cylinder) and the polygon to an extruded hull is not built.

## Convex2D pipeline

The convex 2D pipeline of a backend could come back one day as an internal optimisation of the planar policy, never as an API. No code corresponds to it.

## Field backed by the TileMap

Hint: `TileCollisionManager` would become an implementation detail of an `ICollisionField` backed by the TileMap. Today `TileCollisionManager` is an `ICollideableComponent` per static tile body, and the tile data carries no per-cell ground height.

## Unshipped extensions of `HeightGridCollisionField`

- per-cell slope normals (every sample reports `Up`);
- an upward tolerance in the ground acceptance interval (ground strictly above the sampling point is never reported).

## No sliding along a wall

The mover advances to contact on a blocked axis (ADR-0045) but does not slide along a wall when a single corner touches: a diagonal walk against a corner still differs from the behaviour of the original game that was ported.

## Generality validation scenes

Three demo scenes, none specific to a game, had been proposed:

```text
- a Planar2d platformer (dynamic bodies locked to the plane);
- a top-down elevation scene: a bridge, one entity on it, one entity under it;
- an existing 3D scene, strictly unchanged (Identity3d policy).
```

Today there are: `TopDownElevationDemo` and `Collision2dBasicDemo` (`CasaEngine.Demos/Demos/`). `TopDownElevationDemo` has no bridge scene (no `bridge` term in the file).
