# ADR-0429: Shadow casters are queried with the light volume and kept out of the colour passes

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/fix-shadow-casters-and-content/design.md`, decisions 1 to 3 (finding D15 of `docs/audits/retrodoc-review-render-pipeline.md`)

## Context

`World.Draw` submitted only the entities that the camera frustum query returned, and `ShadowPass` drew that same list. A mesh just outside the frustum therefore cast no shadow into the view.

## Decision

- When the shadows of a view are active and a directional light casts them, `World.Draw` queries the spatial index a second time with the volume of the shadow map (widened like the camera volume when the depth warp is active). The pass and the query build the light through one function, `ShadowPass.TryCreateShadowLight`.
- The entities the first query missed are walked by `Entity.SubmitShadowCasters`, which visits the components `Draw` visits. Only the static sub-mesh and skinned mesh components submit something.
- What they submit goes into lists of their own in the two mesh renderers, read by the shadow map only. It takes no submission number.

## Consequences

- No colour, scene depth or transparent pass sees an off-screen caster; sprites, particles, video, interface and `GameplayProxy.Draw` are not submitted for it.
- A second index query and more draw calls per view, only with active shadows. The search and the submission allocate nothing once the lists have their size: `ShadowCasterSubmissionTests.TheCasterSearch_AllocatesNothingPerFrame_OnceTheListsHaveTheirSize` compares 100 views with and without shadows, with and without the depth warp, for 16 static casters and one skinned caster (world draw, building of the static caster items, skinned flush; no draw of the static renderer), and `ShadowCasterGpuTests.TheOffScreenCasters_AllocateNothing_InTheFlushOfTheView` compares 50 flushes of both renderers with and without one static and one skinned caster, in both renderer orders, on a graphics device.
- A component that draws a mesh from its own `Draw` override casts no shadow from outside the frustum.
- `Entity.SubmitShadowCasters` and `SceneComponent.SubmitShadowCasters` are internal: no public API is added, and a game component cannot override this walk. The walk does not run a game override of `Draw`, so a game component that skips `base.Draw` under a condition (a picked-up object, a blink) shows nothing while the camera sees its entity, yet the meshes it holds cast their shadow once the entity leaves the view. Only an engine component whose `Draw` does not draw the children can override the walk to match. Whether to open the method to games is left to the author.
- An entity is indexed by the box of its root: a child entity far from its parent can be missed, as for the camera.
- Not chosen: widening the camera frustum (the added objects would enter the colour passes), and a "shadows only" flag read by the renderers during a normal draw (every renderer would have to honour it, and scripts would draw twice).
