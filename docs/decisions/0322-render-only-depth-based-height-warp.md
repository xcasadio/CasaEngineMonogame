# ADR-0322: The depth-based height warp is render-only, resolved per view and applied identically in every pass

- **Status**: Proposed
- **Date**: 2026-12-08
- **Source**: this chantier: `docs/tasks/fog-depth-warp-entity-shift-tasks.md` (decisions D4, D8 and D9, arbitrated by the author on 2026-12-07), branch `chantier/fog-depth-warp-entity-shift`.
- Renumbered from ADR-0289 on 2026-12-21 when origin/main was merged (its ADR-0289 is another decision)

## Context

- The engine can draw a very large flat terrain, but a scene that wants the horizon to rise or fall away from the camera has to bend the geometry itself. Collisions, physics and gameplay must keep seeing the real geometry, so the bend can only be a rendering effect.
- ADR-0321 introduced the per-world, per-view block pattern for fog: a block with `IsDefault`, omitted at save time while default, resolved by `EnvironmentResolver` from `view.EnvironmentOverride ?? world.EnvironmentSettings`, with every `Load`, `ResetToDefaults` and `CopyFrom` advancing the version. The depth warp follows the same pattern.
- A shader draws a vertex from its own `World` matrix, and the depth pre-pass and the shadow pass do not go through `BindGlobals`, so a warp that the colour, depth and shadow passes must agree on cannot rely on shared global constants.

## Decision

- **D4, scope.** The warp covers the static models (`LitForward`, `LitPbr`, `Unlit`), the skinned models, the scene depth pre-pass and the shadow pass. It only changes where geometry is drawn: collisions and physics keep the real geometry. Particles, sprites (so tilemaps), 3D lines and the sky are excluded, and the documentation of the feature says so.
- **D8, formula.** The warped altitude is `y' = y0 + (y - y0) * clamp(1 - k * d, 0, 1)`, where `y0` is the pivot height, `k` the strength and `d = dot(PositionWS - Eye, Forward)` the view depth of the vertex before the warp, measured from the eye and the forward direction of the camera of the view (not of the light or of another view). Equivalently `y' = y + dy` with `dy = (y0 - y) * (1 - clamp(1 - k * d, 0, 1))`. Properties: `k = 0` is the identity, a depth at most 0 is the identity (the factor is clamped to 1), `y = y0` never moves, and the factor is 0 from depth `1 / k`, where the geometry is flat at the pivot height.
- **D8, shaders (applied by the shader tasks of the plan).** A shared include `DepthWarp.fxh` computes `dy` from the world position, and the clip position is corrected by `clip += dy * ViewProjRowY`, the Y row of the view-projection matrix of the pass being drawn (the camera for colour and depth, the light for shadows). `PositionWS` is warped too, so lighting and shadow lookups use the drawn geometry. Normals are not corrected, which is a documented approximation. Each draw site binds `World`, the eye and forward direction of the view being rendered, the warp parameters and `ViewProjRowY` itself from the current `RenderFrame`, instead of depending on `BindGlobals`. `RiggedModel.DrawImmediateMesh` and the instanced static path are not warped.
- **D9, data.** A world-owned `depth_warp` block in `WorldEnvironmentSettings`, on the model of the fog block: `DepthWarpSettings` with `IsDefault`, `Load`, `Save`, `CopyFrom` and `ResetToDefaults`. The block is omitted at save time while it is default and a stale key is removed. The warp is disabled by default. It is resolved per view into `ResolvedEnvironmentSettings` (`DepthWarpEnabled`, `DepthWarpPivotHeight`, `DepthWarpStrength`), so `RenderView.EnvironmentOverride` sets it per view.
  - Keys: `enabled`, `pivot_height`, `strength`. Keys are read case-insensitively; a key absent from the block keeps its default.
  - Defaults, chosen here because D9 does not fix them: `enabled` false, `pivot_height` 0, `strength` 0.01 (a unit of height is lost per hundred units of depth, so the geometry is flat from depth 100).
  - Normalization: a non-finite value becomes the default of the field; a negative `strength` becomes 0 (no warp); `pivot_height` is any finite value.
- **D9, C# helper.** `DepthWarpView` (eye, forward direction, pivot height, strength) and `DepthWarp.Apply(position, in view)` reproduce the shader formula, for the code that must place something at the warped position (the lens flare source, the culling volume of the following tasks) and for the tests. `DepthWarpView.Create` takes the strength from the resolved environment only when the warp is enabled, so a disabled warp is the identity. When the warp is active, the draw query of `World` tests the horizontal extent of the camera frustum with an unbounded height instead of the frustum: the warp only moves a point along `y`, the heights collapse onto the pivot from the depth `1 / k`, and a camera that looks up folds them, so no height can be excluded from the frustum alone. The culling is thus horizontal only while the warp is active. A lens flare places its source, and tests its occlusion, at the position `DepthWarp.Apply` returns.

## Consequences

- An existing world is saved byte for byte as before: the `depth_warp` key appears only when a field differs from its default. A world saved with the warp and loaded by an engine that does not know the key ignores it.
- This record adds data, its resolution and the C# helper only: no shader reads the values yet, so there is no visual effect until the shader tasks of the plan land.
- Because the warp bends only what is drawn, picking, physics queries and any gameplay code that reads the geometry disagree with what the screen shows by the amount of `dy`; the helper is the way to convert a real position into a drawn one.
- Normals are not corrected, so lighting on strongly warped surfaces is approximate.
- The status stays Proposed until the author has tried the feature.
