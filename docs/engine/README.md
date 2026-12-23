# Engine documentation (`docs/engine/`)

One line per document, grouped by theme. Each document starts with a header block (`Status`, `Verified against`, `Summary`, `Code`) and describes what the code contains; design that is not implemented lives in a sibling `<name>-design-notes.md` (ADR-0173). Decisions are in [../decisions/README.md](../decisions/README.md).

## Animation

<!-- docs-restructure: T4.1 -->

- [animation-blend-demo.md](animation-blend-demo.md) — Implemented. The `Animation blend demo` of `CasaEngine.Demos`: seven pages that show the animation runtime (blend tree, blend spaces, cross-fades, layers, additive, root motion) on the `kid_idle`, `kid_walk` and `kid_run` clips.
- [animation-ik-demo.md](animation-ik-demo.md) — Implemented. `AnimationIkDemo`, the showcase of the two-bone IK solver on the `kid_idle` skinned character, with a debug view of the chain, target and pole.
- [skinned-mesh-animation.md](skinned-mesh-animation.md) — Implemented. How `SkinnedMeshComponent` draws rigid-part characters (vertex colour, meshes without texture) and how its animation is played: step interpolation and playback control.
- [animation-clip-loop-period.md](animation-clip-loop-period.md) — Implemented. `AnimationClip.LoopPeriodSeconds`, the length of one looped cycle when it differs from the clip duration, and what honours it.
- [animation-foot-lock.md](animation-foot-lock.md) — Implemented. `FootLockController` pins a stance foot's ankle to the world through two-bone IK, and `SkinnedMeshComponent.AttachFootLock` drives it. Covers usage, settings, controller API and limits.
- [animation-motion-matching.md](animation-motion-matching.md) — Design only. Scope, prerequisites and phase-1 architecture proposed for a motion matching research layer. No motion matching code exists; the document lists the existing animation foundations it would reuse.
- [animation-deformer-support-policy.md](animation-deformer-support-policy.md) — Partial. Which deformation paths the runtime supports (bone skinning, morph targets) and the limits of morph application. Morph data import is not in the code; see the design notes.
- [animation-deformer-support-policy-design-notes.md](animation-deformer-support-policy-design-notes.md) — Design only. Import-side policy and future extension points of the deformer support policy, moved from the main document because the code does not contain them.
- [animation2d-composed-format-v1.md](animation2d-composed-format-v1.md) — Implemented. The `.anim2d` JSON format of composed (multi-part) 2D sprite animations, its load rules, the runtime sampler, the logical tick clock of `AnimatedSpriteComponent`, and the limits of the format.

## Rendering, materials, shaders, lighting

<!-- docs-restructure: T4.2 -->

- [lens-flare-component.md](lens-flare-component.md) — Implemented. `LensFlareComponent` and `LensFlareRendererComponent`: a flare of sprites on the line from a source to the centre of the view, drawn additively after the tone curve, optionally occluded by GPU occlusion queries with a fade; serialization keys and the lens flare demo (ADR-0261, ADR-0262).
- [materials-workflow.md](materials-workflow.md) — Implemented. How a `.material` asset becomes a drawn material: authoring types, compilation, render-state and shader resolution, per-object overrides, hot reload, and the `MaterialDemo` check.
- [materials-sources-of-truth.md](materials-sources-of-truth.md) — Implemented. Map of which type is the authoritative source for each piece of material and shader information (schema, values, render state, features, shader id, textures, hot reload scope), with the overlaps that remain.
- [project-effect-cache.md](project-effect-cache.md) — Implemented. A project effect catalogued as its `.fx` source: the tooling compiles it into `.cache/effects/<path>.cfx`, marked with the SHA-256 of its sources; the runtime loads that derived file and refuses a missing or stale one; the editor compiles on open and on save and swaps the shared effect (ADR-0297).
- [material-hot-reload-flow.md](material-hot-reload-flow.md) — Implemented. End-to-end path of a saved `.material` from the editor save event to the refreshed runtime views, the isolated preview path, and the separate shader source (`.fx` / `.fxh`) hot reload.
- [shader-naming-convention.md](shader-naming-convention.md) — Implemented. Naming rules for engine shaders (material-facing, debug, 2D utility, includes) and the names the shipping content list `CasaEngine/Content/Content.mgcb` follows today.
- [effect-file-inventory.md](effect-file-inventory.md) — Implemented. Inventory of the `.fx` effects and `.fxh` includes of `CasaEngine/Content/Shaders`: type, consumers, role, techniques and refactor risk of each.
- [light-component.md](light-component.md) — Implemented. `LightComponent` authors directional, point and spot lights for the forward renderer, with the shadow flags of lights and rendered components and the single directional shadow map the pipeline supports.
- [environment-system-v1.md](environment-system-v1.md) — Implemented. Per-world environment (`WorldEnvironmentSettings`), its per-view resolution with an optional override, the shader bindings, the editor authoring and the `EnvironmentShowcaseDemo`; also lists the environment sources and …
- [lit-ambient-and-ambient-source.md](lit-ambient-and-ambient-source.md) — Implemented. The ambient term of the lit diffuse formula in `LitForward.fx` and `skinEffect.fx`, and the world-wide `AmbientSource` switch (`Auto` or `Flat`) that decides whether a reflection cube also drives the ambient.
- [lit-detail-texture.md](lit-detail-texture.md) — Implemented. The optional tiled detail texture of `LitDiffuseMaterial` (`detail_texture`, `detail_tiling`): formula in `LitForward.fx`, use, limits and the demo measurement.
- [shadow-settings.md](shadow-settings.md) — Implemented. `ShadowSettings` of a world: keys, defaults and effect of the directional shadow map (mode, bias, soft edges, fade, depth range, perspective projection) and how the lit shaders apply it.
- [texture-mipmaps.md](texture-mipmaps.md) — Implemented. How `Texture2DLoader.GenerateMipmaps` and the `generate_mipmaps` field of a `.texture` asset build a CPU mipmap chain through `MipmapChain`, with limits and the device check in the static shadow demo.
- [color-pipeline.md](color-pipeline.md) — Implemented. The per-world colour pipeline (`Legacy` or `LinearHdr`): settings and `color_pipeline` keys, frame order with tonemapping, bloom, FXAA and SSAO, what is decoded to linear light and where, limits and cost.
- [pbr-rendering.md](pbr-rendering.md) — Implemented. The `lit-pbr` material and its keys, image-based lighting, local reflection probes, skinned PBR, transparency, glTF import and the limits of the PBR path next to the Blinn-Phong `lit-diffuse` path.
- [render-stats-demo-workflow.md](render-stats-demo-workflow.md) — Implemented. Manual checklist that validates the per-view `RenderStats` shown by `DebugOverlay` with `SplitScreenDemo` and `ViewManagerSandbox`, including build and launch commands.

## 2D rendering, cameras, sprites, screen effects, layers

<!-- docs-restructure: T4.3 -->

- [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) — Implemented. How 2D data (tilemaps, sprites) reaches the screen: screen-space UI, orthographic `Camera2dComponent`, rotated 3D tilemaps, render-to-texture surfaces, pixel-perfect checks and virtual resolutions.
- [screen-effects.md](screen-effects.md) — Implemented. `ScreenEffectService` and `ScreenEffectComponent` draw a full-screen tint with an optional fade (seconds or frames, alpha, additive/subtractive blend, below or above the UI); the document covers their use, cutscene and …
- [scrolling-layers.md](scrolling-layers.md) — Implemented. `ScrollingLayerService` and `ScrollingLayerComponent` implement scrolling background layers (camera parallax, auto-scroll, frame animation per integer logic tick, optional full-screen tint); the document covers the push …
- [cellular-layers.md](cellular-layers.md) — Implemented. `CellularLayerService` and `CellularLayerComponent` implement cellular background layers (up to 200 independent sprite cells per layer with drift, period, parallax and wave motion); the document covers cell types, …
- [perspective-camera-component.md](perspective-camera-component.md) — Implemented. `PerspectiveCameraComponent` is the engine's 3D camera, posed by its component transform, with a vertical field of view and an optional picture offset; the document covers view, projection, data keys, limits and …
- [oriented-sprites.md](oriented-sprites.md) — Implemented. A `StaticSpriteComponent` is drawn with its full world transform (position, orientation, scale, parents included), so a sprite can be turned or attached to a camera; the document covers usage, visibility and limits.
- [camera-behaviour-components.md](camera-behaviour-components.md) — Implemented. `OrbitCameraComponent` and `Follow2dCameraComponent` move a camera by writing its transform; the document covers their values, data keys, navigation helpers and limits.
- [sprites.md](sprites.md) — Implemented. Entry point of the sprite system: the `.sprite` asset, `StaticSpriteComponent`, the shared `SpriteRendererComponent` queue, draw ordering, blend modes, colour scale, screen texel snap, collision volumes and PSX modes; it links the detailed pages.
- [static-sprite-component.md](static-sprite-component.md) — Implemented. `StaticSpriteComponent` draws one `.sprite` asset in the world; the document covers its JSON keys (colour, blend mode, draw order), loading rules, draw ordering, motion and tint driven by cutscenes.
- [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md) — Implemented. Sprites, background layers and free quads can carry a PSX semi-transparency mode drawn as two entries on disjoint alpha windows; the document covers the data field, the drawing rule, `DrawPsxQuad` and limits.
- [effect-quads.md](effect-quads.md) — Implemented. `EffectQuadService` and `EffectQuadComponent` draw, every frame, a list of free PS1 quads pushed by the game through `SpriteRendererComponent.DrawPsxQuad`; the document covers the quad value, the service, the component …
- [frozen-frame.md](frozen-frame.md) — Implemented. `FrozenFrameService` and `FrozenFrameComponent` keep the last composed frame of the active view and show it frozen below the screen effect veil; the document covers the interface, the capture contract, release duty, …
- [screen-feedback-pass.md](screen-feedback-pass.md) — Implemented. `ScreenFeedbackService` and `ScreenFeedbackComponent` run a full-screen effect supplied by the game, after the interface and the veil, reading the image of the view and its own previous output (ping-pong history); the game decides when the effect advances (ADR-0288); a `Window` scope covers the whole window, bands included (ADR-0294).
- [cameras-and-views.md](cameras-and-views.md) — Implemented. Entry point of the camera and view system: camera components and behaviours, `RenderView` and `ViewManager`, update modes, split screen, render to a texture, virtual resolution and presenters, debug overlay and post-UI overlays; limits from the review.

## Tilemaps, particles, video

<!-- docs-restructure: T4.4 -->

- [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) — Partial. How 2D depth is ordered between TileMap layers and entities: `RenderSortKey2D`, `RenderPass2D`, `DepthSortable2DComponent`, `depth.*` layer properties, dynamically sorted layers, the sorted tile overlay and the …
- [tilemaps-gestion-profondeur-design-notes.md](tilemaps-gestion-profondeur-design-notes.md) — Design only. Proposals for TileMap depth handling that the code does not contain: elevation resolver, sortable objects from object layers, sorting groups, a per-view 2D render queue, and the matching samples.
- [particle-system-features.md](particle-system-features.md) — Partial. The CPU billboard particle system: `.particle` effect assets, fixed authoring modules, runtime pools, render packets, `ParticleSystemComponent`, and the editor tools around them. Stackable modules, GPU simulation and …
- [particle-system-features-design-notes.md](particle-system-features-design-notes.md) — Design only. Specification passages for the particle system that the code does not contain: stackable modules, GPU simulation, overrides, advanced editor features, modern-engine feature catalogue, performance budgets and the roadmap …
- [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md) — Partial. What the V1 CPU particle system supports and where it stops, and how far the V2 direction has gone: only an internal module seam exists. The proposed V2 pipeline, mapping, migration rules and plan are in the design …
- [particle-system-v1-v2-migration-design-notes.md](particle-system-v1-v2-migration-design-notes.md) — Design only. The proposed V2 modular particle pipeline, its V1-to-V2 module mapping, the migration rules and the transition plan; none of the public V2 module types or the `modules` JSON field exist yet.
- [video.md](video.md) — Implemented. MDEC video playback from the `.mdecvideo` container: the decoder specification, container format, `MdecVideoPlayer`, the MGUI `Video` element, skipping, the `PlayVideo` cut-scene action and the world …

## Physics and collision

<!-- docs-restructure: T4.5 -->

- [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md) — Partial. One 3D physics simulation (bepuphysics2 behind `IPhysicsWorld`) serves 2D, 2.5D and 3D games; dimensionality is a world policy (`SimulationSpacePolicy`). Covers fixtures, collision profiles, animated fixtures, collision …
- [collision-2d-3d-architecture-design-notes.md](collision-2d-3d-architecture-design-notes.md) — Design only. Proposals of the collision architecture that the code does not contain: world presets, an `ISimulationSpacePolicy` interface with a matrix render transform, disc and hull lowering of 2D shapes, a Convex2D optimisation …
- [ground-regions.md](ground-regions.md) — Implemented. `World.GroundRegions`: polygons of the ground added at run time (border inside, first-containing query), enter, inside and exit events for characters whatever the collision field, debug draw, and the `TryFindInteractionTarget` overload that takes its facing and up axis from the caller (ADR-0285 to ADR-0287).
- [physics-and-collision.md](physics-and-collision.md) — Implemented. How a game gives an entity a physics body, shapes it with collider fixtures, filters it with channels and profiles, reads contacts and sweeps, picks the simulation space of a world and shows the physics debug view.

## Gameplay and scripting

<!-- docs-restructure: T4.6 -->

- [gameplay-mode.md](gameplay-mode.md) — Partial. `GameplayMode` holds the gameplay rules of a `World` (result, pause, restart, objectives, events) and `GameplayModeRunner` runs the active mode; the player startup settings (`.gameMode`) are a separate asset. The editor …
- [gameplay-mode-design-notes.md](gameplay-mode-design-notes.md) — Design only. Proposals around `GameplayMode` that the code does not contain: an editor view of the active mode and its state, and migration options for the player startup configuration.
- [entity-component-lifecycle.md](entity-component-lifecycle.md) — Implemented. The life cycle of an entity's components: entry into a world, activation (`OnEnable`/`OnDisable`, inherited enabled and visible state), begin and end of play, exit and destruction, what the editor does around play, and how a game keeps a world asleep while another plays, then resumes it (ADR-0248 to ADR-0260, ADR-0293).
- [world-execution-policy.md](world-execution-policy.md) — Implemented. `GameplayExecutionPolicy` is a set of booleans that decides what a game runs; a world can carry its own policy instead of the game's, which the cutscene editor preview uses (ADR-0146).
- [triangle-collision-field.md](triangle-collision-field.md) — Implemented. `TriangleMeshCollisionField`, a `World.CollisionField` of edge-linked triangles: `.collisionMesh` asset (version 2: flags, segments, points), stacked floors, ground sampling, stateful move query `ITriangleFieldMover`, activation and actor masks, `TriangleMover` mode of the character controller (the three modes, `HeadingDeflect` included, are chosen by `field_move_mode`, ADR-0283), debug drawing, demo.
- [character-controller-features.md](character-controller-features.md) — Partial. `CharacterControllerComponent` is the kinematic character mover (intent commands, sweep and slide, ground, slope, step, dash, coyote time, jump buffer, optional collision field and obstacle probe) with its companion …
- [character-controller-features-design-notes.md](character-controller-features-design-notes.md) — Design only. Character controller features that the code does not contain: crouch and prone, full moving platforms, controller-integrated foot IK, traversal moves other than the jump and ladder moves of the heading mode, network prediction, deterministic replay, a …
- [navigation-engine-features.md](navigation-engine-features.md) — Partial. Describes the built V1 navigation core (TileMap navigation grid, grid A* pathfinder, navigation agent, controller driver, debug draw); NavMesh 3D, off-mesh links, V2 and V3 features are design only.
- [navigation-engine-features-design-notes.md](navigation-engine-features-design-notes.md) — Design only. Panorama of how engines navigate characters in 3D, 2D TileMap, top-down and platformer worlds, with the V1, V2 and V3 proposals for CasaEngine; only the V1 grid core is built (see navigation-engine-features.md).
- [walk-mesh.md](walk-mesh.md) — Implemented. What is built on the `.collisionMesh` triangle field for walking: the segments and points of the asset (version 2), the triangle locator, `CollisionMeshComponent`, world segments and their events, solids and the interaction target, the heading mode (`HeadingDeflect`) of the character controller with its fixed step, `MoveTo`, jump and ladder moves, the debug drawing.
- [coroutines_specifications.md](coroutines_specifications.md) — Partial. World-scoped coroutine system (IEnumerator based, Unity-like) with wait instructions, nesting, handles, ownership, debug API and per-coroutine exception isolation. Planned extensions are in the design notes.
- [coroutines_specifications-design-notes.md](coroutines_specifications-design-notes.md) — Design only. Coroutine features proposed in the original specification and not built: extra update phases, owner policies, more wait instructions, an editor debug window, a sequence-command layer, performance options.
- [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) — Partial. Data-driven cutscenes: a typed action tree in a `.cutscene` asset, validated, then played by `CutsceneDirector` on the world coroutine manager. Lists the 32 actions, their JSON, roles that bind one asset to different entities, play parameters, the `Event` action, the entity gestures (clip, turn, approach, step, return to the start pose, sound at an entity), extra directors, failures, events and limits.
- [cutscene_commandes_sequentielles_async_coroutine-design-notes.md](cutscene_commandes_sequentielles_async_coroutine-design-notes.md) — Design only. Cutscene ideas from the original specification that are not built: a command-object model, gameplay commands (dialogue, camera, input, animation, quests), async/await runner, skip and state restoration, entity bindings, …
- [yarn_spinner_integration.md](yarn_spinner_integration.md) — Partial. Yarn Spinner dialogue in CasaEngine: a compiler library, a `.dialogue` asset holding the compiled program, a runner with injectable variables, commands, functions and markup, and a presenter-based UI. Options, saving, …
- [yarn_spinner_integration-design-notes.md](yarn_spinner_integration-design-notes.md) — Design only. Yarn Spinner roadmap items that are not built: modal input and Continue/Close flow, Yarn options, variable save, a command dispatcher interface, a StartDialogue cutscene action, localisation, editor tools.
- [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md) — Implemented. Generic choice state of the dialogue pipeline (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`), registration of fixed-size bitmap fonts in the MGUI text engine, and replacement of the dialogue box markup by a …
- [world-message-bus-migration-notes.md](world-message-bus-migration-notes.md) — Implemented. Describes the world-scoped message bus (`World.MessageBus`, `IWorldMessageBus`) used for AI messaging between entities, its simulation-time dispatch, and the endpoint resolution rules.
- [player-input.md](player-input.md) — Implemented. `PlayerInput` is the per-player input facade that gates gameplay reads of keyboard, mouse, gamepad and input mappings behind input enabling, per-view routing and UI capture.
- [gameplay-possession.md](gameplay-possession.md) — Implemented. Explicit `Controller` to `Entity` possession that drives movement authority (`CharacterControlMode`), and the local multi-player spawn loop of `World` built on it.
- [input.md](input.md) — Implemented. How a game reads keyboard, mouse and gamepads: the per-frame window snapshot, `InputComponent` and the device managers, named actions (`InputMapping`, the `.buttonsMapping` asset), key positions, `InputRouter` per-view routing, and the `PlayerInput` facade; limits from the review.
- [world-and-entities.md](world-and-entities.md) — Implemented. Worlds, entities, components, transforms, entity policies, gameplay mode and player start: how to build and use them.
- [character-motion.md](character-motion.md) — Implemented. How a character moves: the controller, the footprint, triangle mover and heading modes, the fixed step, jump and ladder moves, MoveTo, solids and push, trigger segments and ground regions, settings and common errors.

## Audio

<!-- docs-restructure: T4.7 -->

- [audio-system.md](audio-system.md) — Partial. The engine audio runtime: sound assets, voices, streamed music, mixing buses with effects, spatial sound, the software mixer backend and the audio demo. What is not built (Ogg streaming, persisted player volumes, a PSX …
- [audio-system-design-notes.md](audio-system-design-notes.md) — Design only. Audio features described as planned and not built: Ogg Vorbis streaming, persistence of the player's bus volumes, and a PSX sequencer (SEQ/VAB) with XA audio. The built system is in audio-system.md.
- [psx-spu.md](psx-spu.md) — Implemented. A software PlayStation sound processing unit (24 voices, ADPCM, ADSR, reverb) driven by register writes from the game thread and mixed by the software audio backend. The document covers what it emulates, its tables, …

## Resources, save games, persistence, demos, runtime UI

<!-- docs-restructure: T4.8 -->

- [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md) — Partial. Reference-counted `AssetHandle<T>` holds on shared assets with deferred release at world change, `LoadCopy` for templates, and BMFont bitmap fonts handed to every UI text engine through `UIFontRegistry`.
- [asset-handles-and-bitmap-fonts-design-notes.md](asset-handles-and-bitmap-fonts-design-notes.md) — Design only. Planned follow-ups of the counted asset handles: per-map freeing of audio and environment assets, a UI root that survives world changes, and asynchronous loading.
- [save-games.md](save-games.md) — Implemented. The runtime `SaveGameService` that writes a game's `ISaveGameData` to named slots in a per-user folder, as JSON or binary, with defensive loading and typed results.
- [component-persistence.md](component-persistence.md) — Implemented. How a component's data is loaded from a `.world` or `.entity` file, how `[SerializedProperty]` marks the properties of a game component, and how unresolved component types are kept.
- [demos-main-menu.md](demos-main-menu.md) — Implemented. The main screen of `CasaEngine.Demos` (themed demo tree, one fresh world per demo), how to add a demo, the demo input mapping and the environment variables that automate a run.
- [demos-check-notes.md](demos-check-notes.md) — Implemented. What to look at, which keys to press and which harness environment variables to set when judging a `CasaEngine.Demos` demo by eye (cutscenes, environment, skinned mesh, rigid character, PBR, shadows, colour settings).
- [casaengine-mgui-backend.md](casaengine-mgui-backend.md) — Implemented. How the engine and the editor boot MGUI through the CasaEngine-owned MonoGame backend (`CasaDesktopRuntime`, `CasaDrawTransaction`, clip and surface adapters) and what the text and desktop frame allocate.
- [data-driven-screens.md](data-driven-screens.md) — Implemented. How a project with no gameplay DLL opens XAML screens, wires buttons to data-declared command actions, navigates with a UI input mapping, fades, plays videos and chains timed screens from a startup cutscene.
- [casaengine-mgui-backend-extensibility.md](casaengine-mgui-backend-extensibility.md) — Partial. The layering of the CasaEngine-owned MonoGame UI backend: runtime, draw transaction, swappable shape renderer (optional Apos.Shapes), clip executors, explicit surface targets, asset adapters and the editor vector …
- [casaengine-mgui-backend-extensibility-design-notes.md](casaengine-mgui-backend-extensibility-design-notes.md) — Design only. Validation and acceptance items of the extensible UI backend that no code supports: an editor vector overlay sample on the viewport focus overlay, and vector overlays without `IUIDrawContext`.
- [application-and-game-loop.md](application-and-game-loop.md) — Implemented. How a game starts, the project file and its keys, one frame of `CasaEngineGame`, loading, replacing, sleeping and resuming a world with `GameManager`, the execution policies, the gameplay DLL and its plugin, and the journal.
