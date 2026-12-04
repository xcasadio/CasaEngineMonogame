# ADR-0265: A video can be drawn as the background of the 3D view

- **Status**: Proposed
- **Date**: 2026-11-30
- **Source**: this chantier: `docs/tasks/video-background-camera-track-tasks.md` (decision D1 and D3, settled with the author on 2026-11-30; proposals P1, P2 and P10, approved by the author on 2026-11-30), branch `chantier/video-background-camera-track`. Follows ADR-0130 and ADR-0132 (the world video component and its actions), ADR-0128 (the video element) and ADR-0106 (the linear colour path).
- Renumbered from ADR-0162 on 2026-12-04 when origin/main was merged (its ADR-0162 is another decision)
- Amended by ADR-0257 on 2026-12-04 (the life cycle of components): the film registers as a view background in `OnEnable` and leaves in `OnDisable`, and it is drawn only while its entity is visible in the hierarchy (`IsVisibleInHierarchy`, ADR-0256); the registration is no longer made by `InitializeWithWorld`. The decision is unchanged.

## Context

- `VideoSpriteComponent` draws a film as a sprite of the world, through `SpriteRendererComponent`. The renderers are flushed in this order: meshes, skinned meshes, sprites, particles, 3D lines, 2D. A sprite is therefore drawn after the meshes and covers them or is covered by the depth rules of sprites; it cannot be a backdrop.
- `SkyBackgroundViewPipeline` draws a full-screen quad before the internal pipeline, but a view pipeline is installed by code only: no data path installs one, so a world file cannot ask for it.
- `World.Draw` draws the entities of the frustum only. The bounding box of a sprite film stands at the position of its entity, so a film used as a backdrop would disappear when the camera looks elsewhere.
- The mesh renderer draws the sky of the environment in its own flush, before the opaque meshes, full screen and without depth. It would cover a picture drawn earlier whenever the world has the environment background mode and a cubemap.
- The linear colour path (ADR-0106) needs the display colours of the picture decoded to linear values. The sprite shader already does it with `ColorPipelineIsLinear`.

## Decision

- **A renderer flushed first draws the background** (P1). `ViewBackgroundRendererComponent` is added at the head of the renderer list of `CasaEngineGame`. It draws one quad fitted to the viewport, without distortion (the bars left by a different aspect ratio are black), with an opaque blend and `DepthStencilState.None`, so it neither tests nor writes the depth. It uses a copy of the sprite effect, so the linear decode happens in the shader and the texture of the film is not copied. It restores the blend, depth, rasterizer and sampler states it changed. It is not a post-tonemap renderer, so it is flushed in both the linear and the other paths.
- **The film chooses its placement** (P2). `VideoSpriteComponent` gets an optional serialized field `placement`: `sprite` (the default, the behaviour of ADR-0130) or `view_background`. An unknown value fails the load with an `InvalidDataException`. The editor save path writes the field only when it is not `sprite`.
  - In `view_background` the component draws nothing in `Draw` and does not go through the frustum query. It registers itself in a list of the `World` when it joins the world, and unregisters when it is detached, disposed or when the world is cleared.
  - At the start of each `World.Draw`, once per view, the world submits to the renderer the first registered background whose entity is visible and which has a picture; the renderer draws and forgets it at its flush of that view. A paused film (a time scale of 0 included) keeps its picture on screen.
  - A view shows the background of its own world only: two views of one world both show it, a view of another world (the editor previews) shows none.
  - `PlayVideoSprite` and `StartVideoSprite` work unchanged.
- **The background wins over the sky of the environment** (P10). For a view that received a background, the mesh renderer does not draw the sky (`RenderContext.SkipSky`, read by the sky pass). The environment lighting is unchanged. The default `LegacyClearColor` mode is not concerned.
- **The film reports its picture** (the base of ADR-0266). `VideoSpriteComponent.CurrentFrameIndex` becomes public and read-only, and a `FrameChanged(int)` event is raised in `Update` when the picture changes and in `Play` once the film is back on its first picture.
- **Additive.** A world without `placement` behaves as before. The change to public types is new members only.

## Consequences

- A cut-scene can show a film behind the 3D scene, with meshes and sprites over it, from data only.
- Limits, by decision: one background per view (the first visible one registered; a second film does not replace it); no depth is written, so the picture is never in front of anything and cannot be occluded; the position, scale and z of the entity play no part in `view_background`; the sky of the environment is not drawn under a background.
- The hidden state of the entity is the on/off switch of the background, as for a sprite film: an entity hidden at load shows no background until an action shows it.
- Risk: the background list is walked once per view in `World.Draw`, with no allocation; many `view_background` films in one world cost a visibility test each per view.
- Deferred: several backgrounds per view, a background that writes depth, a background from something other than a film, and a camera that follows the picture (ADR-0266).
- ADR-0265 stays `Proposed` until the author has validated it after trying it (D3).
