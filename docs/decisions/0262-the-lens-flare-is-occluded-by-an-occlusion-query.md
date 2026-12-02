# ADR-0262: The lens flare is occluded by an occlusion query

- **Status**: Proposed
- **Date**: 2026-12-02
- **Source**: this chantier: `ai-agent/tasks/lens-flare-tasks.md` (phase M: decisions D7 to D11, proposals P3 to P7, tasks M1 and
  M2); the author's answers of 2026-12-02 quoted there ("Requête d'occlusion GPU", "Fondu réglable", "Non, à activer",
  "Le retirer", "ne gère pas le profil Reach ; le moteur de jeu est toujours en HiDef"); the commented occlusion call of the
  original RacingGame, `RacingGameOriginal/Core/Graphics/LensFlare.cs:292-296`, in the game repository. This record amends
  ADR-0261, whose text is unchanged.

## Context

- ADR-0261 draws the flare of the original RacingGame without occlusion, as the original does: the occlusion query of the XNA 1
  version is commented out (`LensFlare.cs:292-295`, a test of the sun texture at the sun position over `ScreenFlareSize / 5`),
  and the original only smooths the intensity toward 0.75 by a tenth of the gap per frame (`LensFlare.cs:296`). A flare then
  shows through the scenery, and a caller that wants it hidden has to set `Intensity` or hide the entity.
- The game that consumes the component wants the sun hidden by the geometry (it drops its tunnel cut-off for it). The author
  chose, on 2026-12-02, an occlusion query on the GPU, a fade whose speed can be set, and an occlusion that is off unless a
  flare asks for it.
- The depth buffer of the scene is bound only during the scene phase of a view. In the `LinearHdr` colour pipeline an
  `IPostTonemapRenderer` is flushed after the tone curve, when it is no longer bound; `DefaultViewPipeline.FlushRenderers` skips
  such a renderer at its slot in the renderer list (after the 3D renderers and the transparent pass), while the scene depth is
  still the bound one. In the `Legacy` pipeline the renderer is flushed at that slot with the depth bound.
- MonoGame 3.8.5.1 refuses `OcclusionQuery` in the `Reach` profile. The engine runs in `HiDef` (`CasaEngineGame`), and the author
  asked not to handle `Reach`.

## Decision

- **Settings of `LensFlareComponent`.** All additive.
  - `Occlusion` (bool, default `false`): the flare is occluded only when it is set; otherwise nothing changes (decision D9).
  - `OcclusionSize` (float, default 0.2): side of the test square as a fraction of the reference size `(int)(Size * view width)`,
    at least one pixel. 0.2 is the `ScreenFlareSize / 5` of the commented call of the original.
  - `OcclusionFadeSpeed` (float, default 6.3, per second): rate of the fade of the visibility. 0 follows the measure at once.
    6.3 per second is about a tenth of the gap per frame at 60 frames per second (`1 - e^(-6.3 / 60)` is 0.0997), the smoothing
    of the original (`LensFlare.cs:296`).
  - Saved keys, written only when they differ from their default: `occlusion` (when true), `occlusion_size`,
    `occlusion_fade_speed`. `Load` refuses a size that is not greater than zero and a rate below zero with
    `InvalidDataException`, as it refuses a value that is not a finite number. `Clone` copies the settings, not the state of
    the measure.
- **Hook.** A new interface, `ISceneDepthQueryRenderer` (`CasaEngine/Framework/Rendering/`), with one method,
  `QuerySceneDepth(RenderView view, in RenderFrame frame)`: it issues the queries of the view with the depth of the scene bound
  and the viewport of the view set, draws nothing visible, and gives back the blend, depth-stencil and rasterizer states it changes.
  `DefaultViewPipeline.FlushRenderers` calls it, once per view, in the branch that skips an `IPostTonemapRenderer` (the
  `LinearHdr` pipeline), at the slot of that renderer, in place of the flush it skips; the line that skips the renderer is
  unchanged. In the `Legacy` pipeline the `Flush` of `LensFlareRendererComponent` calls it, with the view it was told by
  `BeginView`, before it draws. `LensFlareRendererComponent` implements the interface. There is no other change to
  `DefaultViewPipeline.cs`, none to `RenderPipeline.cs`, and no shader or content is added.
- **Query protocol**, in `LensFlareRendererComponent` and `LensFlareOcclusionState`.
  - One measure per (component, view) pair, created at the first measure of the pair and kept: two `OcclusionQuery` used in
    turn, the area of the square of each, the last visibility measured and the visibility the flare is drawn with.
  - At each call, the results of the pairs of the view that are complete are read first, oldest first. A result is never waited
    for. A result older than one already taken is dropped.
  - Per registered component with `Occlusion` set, whose world is the world of the view, whose entity is visible in the
    hierarchy, whose `Intensity` is positive and which has elements, with a source in front of the camera: the square, of the
    side above, centred on the source point of `LensFlareLayout.TryComputeSourcePoint` and clipped to the viewport, is drawn
    inside a query. A component that does not meet these conditions, or whose square lies entirely outside the view, gets no
    query and keeps its last measure.
  - **Reuse rule.** A query is begun only when it is free (never begun, or its result already read). When both queries of a pair
    are still pending, no query is begun for the pair at that frame and the last measure is kept. A pending query is never
    restarted.
  - The square is two triangles in the clip space of the bound viewport, drawn with a clone of the `DebugPrimitiveColor` effect
    of the engine (identity transformation), no colour written (`ColorWriteChannels.None`), `DepthStencilState.DepthRead`
    (test less or equal, no depth written) and no culling, at the normalized depth of the source `clip.z / clip.w` **clamped to
    [0, 1]**. A source beyond the far plane (the sun) therefore gives exactly 1.0: the square lies on the far edge, is not
    clipped, and passes only where the depth is still that of the cleared buffer. Blend, depth and rasterizer states are given
    back in a `finally`, and the query is ended in a `finally`.
  - **Visibility** measured = `PixelCount / area` of the clipped square, within [0, 1].
  - The **first result** is taken as the visibility without any fade, and **nothing is drawn for the flare before it**. After it,
    each `Update` of the renderer moves the visibility toward the last measure by `v += (measure - v) * (1 - e^(-rate * dt))`, with
    `dt` the elapsed game time of the frame and `rate` the `OcclusionFadeSpeed` of the component (a rate of zero or less takes the
    measure at once).
  - The visibility is a **factor on the intensity** passed to `LensFlareLayout.Compute`, so it multiplies the opacity of all the
    elements linearly, those that do not fade at the screen edge included. A source behind the camera draws nothing, as before.
  - **Freeing.** The measures of a component are disposed when the component leaves the renderer (`OnDisable`), when its
    `Occlusion` is found switched off at a query call (the next time it is switched on, it waits for a new first result), and in
    `Dispose` of the renderer.
- **Not handled.** The `Reach` profile (decision D11): the renderer does not test the profile, and the first query of a flare
  whose occlusion is set throws there.
- **Deviations from the proposals of the plan**, decided during task M1: (1) the square is drawn with the `DebugPrimitiveColor`
  effect of the engine, not with MonoGame's `BasicEffect`, which `MonoGameBasicEffectUsageTests` forbids in the runtime
  (`docs/engine/materials-workflow.md`); it is still no new shader and no new content. (2) The accessors of `OcclusionSize` and
  `OcclusionFadeSpeed` clamp the value (size at least `MinimumOcclusionSize`, 0.001; rate at least 0; a value that is not finite
  gives the default), so that the generic component panel of the editor cannot write a value that `Load` refuses; `Load` still
  throws on such a value in a file. (3) Switching the occlusion off frees the measure instead of keeping it.

## Consequences

- Off by default: a flare whose `Occlusion` is not set is laid out, drawn and saved exactly as under ADR-0261, no query is made
  for it, and no existing world, test or demo behaves differently unless a flare sets `Occlusion`. The changes to the pipeline are one call in a branch that only
  renderers implementing the new interface take.
- Latency: the visibility lags the scene by the frames the GPU takes to complete the query (the result is read at a later frame,
  never waited for, so the stall is traded for a delay of one or more frames), then by the fade. When both queries of a pair are
  pending, the last measure stays for that frame (the visibility keeps moving toward it, a fade in progress continues).
- The flare is not drawn before the first result of its pair, so a flare that has just been enabled, or whose view starts being
  rendered, appears a frame or more late, at the measured visibility, without a fade.
- A square that lies entirely outside the view makes no query, and the flare keeps the last measure: it is not
  hidden or revealed by what happens off the screen.
- The measure tests the depth of the scene at the source, in the depth buffer bound at the slot of the renderer. Geometry written
  after that slot (the interface, the 2D renderer) does not occlude. A sun beyond the far plane is occluded by any geometry
  drawn there.
- `Reach` is not handled: an `OcclusionQuery` is refused there ("The Reach profile does not support occlusion queries." in
  MonoGame 3.8.5.1) and the first query of a flare that sets `Occlusion` throws, from the render of the view. No code tests the
  profile.
- The states of a view that is no longer rendered (a viewport closed, a camera removed) are kept until the component is
  unregistered or the renderer is disposed: two queries and a few fields per (component, view) pair.
- The test square uses the `DebugPrimitiveColor` effect of the engine, a clone taken by `LoadContent` of the renderer (or at the
  first square drawn), released in `Dispose`.
- The tests that need a query create it on a `HiDef` device: the shared test device, `HeadlessGame`, is now created in
  `HiDef`, the profile of the engine (`CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`). The results of the existing tests did not
  change.
- Per-frame cost, for each flare with `Occlusion` set, in each view where it is measured: one draw call of two triangles
  without colour output, one query begin and end, and a read of the pending results; for a flare without it, one check of its
  setting. The pairs and queries are created once, at the first measure of a pair, and kept, with the vertex array of the
  square; the code of the renderer allocates nothing per frame for the measure.
- The hook lets any later renderer that needs the depth of the scene in the `LinearHdr` pipeline implement
  `ISceneDepthQueryRenderer`; none other does.
