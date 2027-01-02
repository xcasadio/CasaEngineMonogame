# Architecture Decision Records

This folder records the architecture decisions of CasaEngine: engine and editor architecture, asset formats, public APIs, backends, and the rules that govern the AI agents working on the repository.

## Rules

- One file per decision, named `NNNN-short-title.md` with an increasing four-digit number. Decisions taken together on the same theme may share one file.
- Written in English, from the template [template.md](template.md): Status, Date, Source, Context, Decision, Consequences.
- Every decision taken during a plan or a discussion is recorded here, at the time it is taken (skill `adr`; rule in `AGENTS.md` §10).
- Backfilled decisions keep a `Source` pointing at the original document. Audits under `docs/audits/` are read-only: the decision is copied here, the audit is not edited.
- A decision is never rewritten: a change is a new record that supersedes the old one, whose status becomes `Superseded by ADR-XXXX`.

## Index

| ADR | Title | Status | Date |
|---|---|---|---|
| [ADR-0001](0001-audio-runtime-architecture-v1.md) | Audio runtime architecture V1 (buses, streaming, backend) | Accepted (MonoGame-only backend superseded in part by ADR-0055; folded bus gain superseded in part by ADR-0059; 2D only superseded in part by ADR-0064) | 2026-08-26 |
| [ADR-0002](0002-audio-asset-format-and-editor-scope-v1.md) | Audio asset format and editor scope V1 | Accepted (variations and priority added by ADR-0063) | 2026-08-26 |
| [ADR-0003](0003-single-3d-simulation.md) | Single 3D simulation, simulation space as a world policy | Accepted | 2026-08 |
| [ADR-0004](0004-collision-layers.md) | Collision layers Shape / Fixture / Body / World, Shape3d as the only public volume vocabulary, no pose on shapes | Accepted | 2026-08 |
| [ADR-0005](0005-collision-channels-profiles.md) | Collision channels, responses and named profiles | Accepted | 2026-08 |
| [ADR-0006](0006-collision-volumes-vs-fields.md) | Collision volumes vs collision fields | Accepted | 2026-08 |
| [ADR-0007](0007-fixtures-animated-by-timeline.md) | Fixtures animated by the animation timeline | Accepted | 2026-08 |
| [ADR-0008](0008-compatibility-posture-replace-not-duplicate.md) | Compatibility posture, replace rather than duplicate | Accepted | 2026-08 |
| [ADR-0009](0009-bepu-backend-replaces-bullet.md) | Physics backend bepuphysics2 replacing BulletSharp | Accepted | 2026-08-22 |
| [ADR-0010](0010-shader-naming-convention.md) | Shader naming convention and applied renames | Accepted | 2026-09-06 (backfill) |
| [ADR-0011](0011-tilemap-render-spaces.md) | Tilemap render spaces | Accepted | 2026-09-06 (backfill) |
| [ADR-0012](0012-materials-shaders-sources-of-truth.md) | Materials and shaders sources of truth matrix | Accepted | 2026-09-06 (backfill) |
| [ADR-0013](0013-pbr-rendering-decisions.md) | PBR rendering decisions | Accepted, amended by ADR-0103 | 2026-08-09 |
| [ADR-0014](0014-generic-timeline-base-for-the-editor.md) | Generic timeline base for the editor | Accepted (decision 2 superseded by ADR-0135) | 2026-06-13 |
| [ADR-0015](0015-animation2d-editor-v1.md) | Animation2D editor V1 | Accepted | 2026-09-06 (backfill) |
| [ADR-0016](0016-ui-screen-editor-v1.md) | UI screen editor V1 | Accepted | 2026-09-06 (backfill) |
| [ADR-0017](0017-mgui-backend-extensibility.md) | MGUI backend extensibility, Apos.Shapes and NvgSharp behind CasaEngine contracts | Accepted, amended by ADR-0639 | 2026-09-06 (backfill) |
| [ADR-0018](0018-play-in-editor-session-model.md) | Play-in-editor session model | Accepted | 2026-09-06 (backfill) |
| [ADR-0019](0019-gltf-import-migration.md) | glTF import migration | Accepted | 2026-09-06 (backfill) |
| [ADR-0020](0020-cutscenes-v1-on-the-world-coroutine-manager.md) | Cutscenes V1 on the World coroutine manager | Accepted | 2026-09-06 (backfill) |
| [ADR-0021](0021-coroutines-v1.md) | Coroutines V1 | Accepted | 2026-09-06 (backfill) |
| [ADR-0022](0022-yarn-spinner-dialogue-integration.md) | Yarn Spinner dialogue integration | Accepted | 2026-09-06 (backfill) |
| [ADR-0023](0023-navigation-v1-on-tilemap-grids.md) | Navigation V1 on tilemap grids | Accepted (superseded in part) | 2026-09-06 (backfill) |
| [ADR-0024](0024-gameplaymode-v1.md) | GameplayMode V1 | Accepted | 2026-09-06 (backfill) |
| [ADR-0025](0025-kinematic-character-controller-v1.md) | Kinematic character controller V1 | Accepted | 2026-09-06 (backfill) |
| [ADR-0026](0026-animation-deformer-support-policy-and-motion-matching-rd.md) | Animation deformer support policy and motion matching as a separate R&D stream | Accepted, amended by ADR-0410 | 2026-09-06 (backfill) |
| [ADR-0027](0027-possession-and-per-player-input.md) | Possession and per-player input | Accepted | 2026-08-19 |
| [ADR-0028](0028-layering-rule-and-deferred-assembly-split.md) | Core-Engine-Framework layering rule and deferred assembly split | Accepted | 2026-09-06 (backfill) |
| [ADR-0029](0029-folder-hierarchy-and-namespace-layout.md) | Folder hierarchy and namespace layout | Accepted | 2026-09-06 (backfill) |
| [ADR-0030](0030-agents-md-single-source-and-tooling-layout.md) | AGENTS.md as the single source of AI agent rules and the tooling layout | Accepted | 2026-09-06 |
| [ADR-0031](0031-ai-agent-working-rules.md) | AI agent working rules | Accepted | 2026-09-06 |
| [ADR-0032](0032-language-policy-and-adr-practice.md) | Language policy and ADR practice | Accepted | 2026-09-06 |
| [ADR-0033](0033-screen-effect-above-ui-layer.md) | Screen effect above-UI layer | Accepted | 2026-09-19 |
| [ADR-0034](0034-screen-effect-alpha-and-depthless-veil.md) | Screen effect alpha channel and a veil that ignores depth | Accepted | 2026-09-20 |
| [ADR-0035](0035-xaml-authored-ui-screens.md) | UI screens are authored in XAML and loaded at runtime | Accepted (amended by ADR-0078) | 2026-09-20 |
| [ADR-0036](0036-reference-counted-asset-handles-and-bitmap-fonts.md) | Reference-counted asset handles with deferred release, and bitmap fonts as assets | Accepted (compatibility clause superseded by ADR-0037) | 2026-09-21 |
| [ADR-0037](0037-counted-handles-replace-load-and-categories.md) | Counted handles replace Load and asset categories | Accepted | 2026-09-21 |
| [ADR-0038](0038-game-screens-are-assets-bound-to-view-models.md) | Game screens are catalogued assets bound to observable view models | Accepted (amended by ADR-0078) | 2026-09-24 |
| [ADR-0039](0039-software-stereo-voices.md) | Software stereo voices with exact left/right gains | Accepted (game-thread path superseded in part by ADR-0056 under the software backend) | 2026-09-25 |
| [ADR-0040](0040-project-audio-mute-setting.md) | The audio mute is a project setting | Accepted | 2026-09-25 |
| [ADR-0041](0041-editor-message-boxes-are-mgui.md) | Editor message boxes are MGUI message boxes, answered asynchronously | Accepted | 2026-09-25 |
| [ADR-0042](0042-yarn-runner-extension-points.md) | Yarn dialogue runner extension points | Accepted | 2026-09-27 |
| [ADR-0043](0043-yarn-function-declarations-at-compile-time.md) | Yarn scripts compile with function declarations supplied by the game | Accepted | 2026-09-27 |
| [ADR-0044](0044-runtime-save-games.md) | The runtime owns a generic save-game service for the player's game saves | Accepted (the save game is one of the six runtime writes named by ADR-0527) | 2026-09-28 |
| [ADR-0045](0045-a-blocked-field-step-advances-to-contact.md) | A blocked step on the cell collision field advances to the contact | Accepted | 2026-09-29 |
| [ADR-0046](0046-a-logical-tick-clock-for-2d-animation-ends.md) | A logical tick clock for the ends of 2D animations | Accepted | 2026-10-01 |
| [ADR-0047](0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md) | Dynamic movement obstacles in the character controller field stage | Accepted | 2026-10-02 |
| [ADR-0048](0048-virtual-resolution-with-integer-fit-and-black-bands.md) | A project virtual resolution fitted at an integer factor with black bands | Accepted (amended by ADR-0054, ADR-0079, ADR-0087) | 2026-10-03 |
| [ADR-0049](0049-background-layers-can-be-switched-off-by-identifier.md) | Background layers can be switched off by identifier, frozen and not drawn | Accepted | 2026-10-03 |
| [ADR-0050](0050-cellular-layers-follow-the-originals-period-drawn-position-and-c-rand.md) | Cellular layers follow the original's period, drawn position and C library rand | Accepted | 2026-10-03 |
| [ADR-0051](0051-psx-semi-transparency-of-sprites-as-two-disjoint-passes.md) | PSX semi-transparency of sprites as two disjoint passes | Accepted | 2026-10-03 |
| [ADR-0052](0052-cellular-wave-counter-truncated-type-0-parallax-and-cell-order.md) | One global wave counter, a truncated type-0 parallax factor and cell 0 drawn on top in cellular layers | Accepted | 2026-10-03 |
| [ADR-0053](0053-background-layers-draw-per-texel-psx-semi-transparency.md) | Background layers draw per-texel PSX semi-transparency | Accepted | 2026-10-05 |
| [ADR-0054](0054-mgui-clip-rectangles-are-local-to-the-view.md) | MGUI clip rectangles are local to the view, the device scissor is absolute | Accepted | 2026-10-05 |
| [ADR-0055](0055-engine-owned-software-audio-mixer-with-thin-native-outputs.md) | Engine-owned software audio mixer with thin native outputs | Accepted | 2026-10-05 |
| [ADR-0056](0056-optional-audio-backend-capabilities-and-real-time-stereo-voices.md) | Optional audio backend capabilities, real-time stereo voices, loop regions and background music reads | Accepted | 2026-10-05 |
| [ADR-0057](0057-ogg-vorbis-resident-clips-and-adpcm-decoding.md) | Ogg Vorbis resident clips and ADPCM decoding in one clip loader | Accepted | 2026-10-05 |
| [ADR-0058](0058-a-software-playstation-spu-hosted-by-the-software-audio-backend.md) | A software PlayStation SPU hosted by the software audio backend | Superseded by ADR-0540 | 2026-10-06 |
| [ADR-0059](0059-a-bus-graph-with-effects-mixed-by-the-software-audio-backend.md) | A bus graph with effects, sends, ramps and snapshots mixed by the software audio backend | Accepted (amended by ADR-0540) | 2026-10-06 |
| [ADR-0060](0060-lock-free-bus-metering-and-a-read-only-audio-profiler-panel.md) | Lock-free bus metering and a read-only audio profiler panel | Accepted | 2026-10-06 |
| [ADR-0061](0061-author-decisions-for-the-audio-game-layer-mixer-asset-and-psx-module.md) | Author's decisions for the audio game layer, the mixer asset and the PSX module | Accepted (amended by ADR-0084 and ADR-0540) | 2026-10-06 |
| [ADR-0062](0062-default-spu-tables-and-a-project-switch-for-the-master-limiter.md) | Default SPU tables and a project switch for the Master limiter | Accepted (SPU tables superseded by ADR-0540) | 2026-10-06 |
| [ADR-0063](0063-sound-variations-and-voice-priorities.md) | Sound variations and voice priorities | Accepted | 2026-10-06 |
| [ADR-0064](0064-listener-spatial-audio-doppler-and-game-parameters.md) | Listener, spatial audio, Doppler and game parameters | Accepted | 2026-10-06 |
| [ADR-0065](0065-character-controller-min-move-distance-setting.md) | The character controller minimum move distance is a per-controller setting | Accepted | 2026-10-06 |
| [ADR-0066](0066-scrolling-layer-tint-draws-with-the-psx-mode-of-the-map.md) | The scrolling-layer tint draws with the PSX mode of the map | Accepted | 2026-10-06 |
| [ADR-0067](0067-a-project-mixer-asset-applied-to-the-live-mixer.md) | A project mixer asset applied to the live mixer, and an editable mixer panel | Accepted | 2026-10-06 |
| [ADR-0068](0068-free-psx-quads-draw-at-the-screen-resolution.md) | Free PSX quads draw at the screen resolution | Accepted | 2026-10-06 |
| [ADR-0069](0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md) | The `.anim2d` corner track draws a part as a free PSX quad | Accepted | 2026-10-06 |
| [ADR-0070](0070-view-layout-area-and-window-ui.md) | View layout area and window-level UI | Accepted | 2026-10-06 |
| [ADR-0071](0071-the-engine-draws-the-effect-quads-the-game-pushes.md) | The engine draws the effect quads the game pushes | Accepted | 2026-10-07 |
| [ADR-0072](0072-demos-start-on-a-menu-world-and-load-a-world-per-demo.md) | The demos start on a menu world and load a fresh world per demo | Accepted | 2026-10-08 |
| [ADR-0073](0073-the-default-music-queue-is-24-buffers-deep.md) | The default music queue is 24 buffers deep | Accepted | 2026-10-08 |
| [ADR-0074](0074-a-streamed-music-track-loops-back-to-its-loop-start-sample.md) | A streamed music track loops back to its loop-start sample (numbered ADR-0072 until 2026-10-10) | Accepted | 2026-10-08 |
| [ADR-0075](0075-script-objects-by-full-name-from-the-gameplay-assembly.md) | Script objects are created by full name, from the gameplay assembly only | Accepted | 2026-10-17 |
| [ADR-0076](0076-an-entity-lives-in-a-world-list-or-under-a-parent-never-both.md) | An entity lives in a world's entity list or under a parent entity, never both | Accepted | 2026-10-17 |
| [ADR-0077](0077-the-world-inspector-edits-the-world-game-mode.md) | The world inspector edits the world's game mode, and the project save writes it (numbered ADR-0076 until 2026-10-17) | Accepted | 2026-10-17 |
| [ADR-0078](0078-ui-screens-declare-commands-in-data.md) | UI screens declare their commands in data | Accepted (amended by ADR-0079, ADR-0080, ADR-0081, ADR-0082) | 2026-10-31 |
| [ADR-0079](0079-data-driven-screens-follow-the-design-resolution-and-hold-their-fonts.md) | Data-driven screens follow the design resolution and hold their fonts | Accepted (amended by ADR-0087) | 2026-10-31 |
| [ADR-0080](0080-data-driven-navigation-through-a-ui-input-mapping.md) | Data-driven navigation through a UI input mapping | Accepted | 2026-10-31 |
| [ADR-0081](0081-screen-fades-and-waits-in-data-driven-commands.md) | Screen fades and waits in data-driven commands | Accepted (amended by ADR-0082) | 2026-10-31 |
| [ADR-0082](0082-screens-run-a-command-on-open-and-mark-the-focus.md) | Screens run a command on open and mark the focus | Accepted (amended by ADR-0453) | 2026-11-01 |
| [ADR-0083](0083-sounds-declare-an-exclusion-group.md) | Sounds declare an exclusion group | Accepted | 2026-11-01 |
| [ADR-0084](0084-the-software-spu-follows-published-captures.md) | The software SPU follows published captures | Superseded by ADR-0540 | 2026-11-01 |
| [ADR-0085](0085-the-tiled-json-map-import-has-a-content-entry.md) | The Tiled JSON map import has a content entry beside the path entry (numbered ADR-0078 until 2026-11-07) | Accepted | 2026-11-07 |
| [ADR-0086](0086-the-engine-keeps-the-last-frame-and-shows-it-frozen.md) | The engine keeps the last frame of the active view and shows it frozen (numbered ADR-0085 until 2026-11-08) | Accepted | 2026-11-08 |
| [ADR-0087](0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md) | A world declares its design resolution and may render into a buffer (numbered ADR-0086 until 2026-11-08) | Accepted | 2026-11-08 |
| [ADR-0088](0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md) | A world starts a cutscene, and cutscenes count frames, open screens and change worlds (numbered ADR-0087 until 2026-11-08) | Accepted, amended by ADR-0392 | 2026-11-08 |
| [ADR-0089](0089-viewport-camera-navigation-follows-unreal.md) | Viewport camera navigation follows Unreal's perspective viewport, through one shared runtime class | Accepted | 2026-11-14 |
| [ADR-0090](0090-demos-carry-a-sheet-and-follow-a-learning-path.md) | Demos carry a sheet (controls, things to observe, documentation) and follow a learning path | Accepted | 2026-11-14 |
| [ADR-0091](0091-editor-user-preferences-file.md) | The editor keeps per-user mouse and camera preferences in one JSON file | Accepted | 2026-11-14 |
| [ADR-0092](0092-editor-remote-control-for-tools-and-ai-agents.md) | The running editor exposes typed commands to a CLI and an MCP server over a local pipe | Accepted | 2026-11-14 |
| [ADR-0093](0093-editor-remote-control-covers-assets-panels-and-automation.md) | Editor remote control covers assets, panels and the command-line automation | Accepted | 2026-11-14 |
| [ADR-0094](0094-converted-rigged-imports-keep-their-glb.md) | A rigged model imported from a non-glTF source keeps its converted glb | Accepted | 2026-11-15 |
| [ADR-0095](0095-3d-camera-keeps-its-vertical-field-of-view.md) | The 3d camera keeps its vertical field of view | Accepted | 2026-11-15 |
| [ADR-0096](0096-keyboard-bindings-are-key-positions.md) | Keyboard bindings are key positions | Accepted | 2026-11-15 |
| [ADR-0097](0097-desktop-runtime-owns-its-draw-transaction.md) | The desktop runtime owns its draw transaction | Accepted | 2026-11-15 |
| [ADR-0098](0098-the-ambient-term-applies-the-surface-colour-once.md) | The ambient term applies the surface colour once (numbered ADR-0089 until 2026-11-15) | Accepted | 2026-11-14 |
| [ADR-0099](0099-a-world-may-use-a-flat-ambient-term-with-a-reflection-cube.md) | A world may use a flat ambient term while keeping a reflection cube (numbered ADR-0090 until 2026-11-15) | Accepted | 2026-11-14 |
| [ADR-0100](0100-a-lit-diffuse-material-may-carry-a-detail-texture.md) | A lit diffuse material may carry a detail texture (numbered ADR-0091 until 2026-11-15) | Accepted | 2026-11-14 |
| [ADR-0101](0101-the-texture-loader-can-build-a-mipmap-chain.md) | The texture loader can build a mipmap chain (numbered ADR-0092 until 2026-11-15) | Accepted | 2026-11-14 |
| [ADR-0102](0102-shadow-settings-mode-colour-filter-fade-and-depth-range.md) | Shadow settings: application mode and colour, filter radius, fade distance and depth range (numbered ADR-0093 until 2026-11-15) | Accepted | 2026-11-14 |
| [ADR-0103](0103-pbr-scope-extends-to-bloom-transparency-skinning-and-local-probes.md) | PBR scope extends to bloom, transparency, skinning and local probes (numbered ADR-0094 until 2026-11-15) | Accepted, amended by ADR-0113 | 2026-11-14 |
| [ADR-0104](0104-a-world-selects-its-colour-pipeline-through-color-pipeline-settings.md) | A world selects its colour pipeline through colour pipeline settings (numbered ADR-0095 until 2026-11-15) | Accepted | 2026-11-15 |
| [ADR-0105](0105-the-linear-hdr-pipeline-renders-the-scene-into-a-pooled-hdr-target-and-tonemaps-before-the-ui.md) | The linear HDR pipeline renders the scene into a pooled HDR target and tonemaps before the interface (numbered ADR-0096 until 2026-11-15) | Accepted | 2026-11-15 |
| [ADR-0106](0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md) | Display colours are decoded to linear light for a view that really renders through the HDR target (numbered ADR-0097 until 2026-11-15) | Accepted | 2026-11-15 |
| [ADR-0107](0107-screen-sprites-and-text-are-flushed-after-the-tonemapping-in-the-linear-pipeline.md) | Screen sprites and text are flushed after the tonemapping in the linear pipeline (numbered ADR-0098 until 2026-11-15) | Accepted | 2026-11-15 |
| [ADR-0108](0108-bloom-is-a-threshold-and-blur-chain-added-to-the-hdr-scene-before-the-tonemapping.md) | Bloom is a threshold and blur chain added to the HDR scene before the tonemapping (numbered ADR-0099 until 2026-11-15) | Accepted | 2026-11-15 |
| [ADR-0109](0109-lit-pbr-is-a-built-in-material-definition-that-names-its-own-technique.md) | lit-pbr is a built-in material definition that names its own technique | Accepted | 2026-11-15 |
| [ADR-0110](0110-image-based-lighting-is-generated-on-the-gpu-and-the-specular-part-is-a-roughness-atlas.md) | Image-based lighting is generated on the GPU and its specular part is stored as a roughness atlas | Accepted | 2026-11-15 |
| [ADR-0111](0111-a-skinned-mesh-may-carry-a-lit-pbr-material.md) | A skinned mesh may carry a lit-pbr material | Accepted | 2026-11-15 |
| [ADR-0112](0112-the-gltf-static-model-reader-keeps-the-gltf-pbr-material-channels.md) | The glTF static model reader keeps the glTF PBR material channels | Accepted | 2026-11-15 |
| [ADR-0113](0113-pbr-scope-extends-to-clear-coat-screen-space-ambient-occlusion-and-fxaa.md) | PBR scope extends to clear coat, screen-space ambient occlusion and FXAA | Accepted | 2026-11-15 |
| [ADR-0114](0114-fxaa-filters-the-tonemapped-scene-before-the-post-tonemap-renderers-and-the-interface.md) | FXAA filters the tonemapped scene before the post-tonemap renderers and the interface | Accepted | 2026-11-15 |
| [ADR-0115](0115-lit-pbr-carries-a-clear-coat-layer-evaluated-as-a-second-lobe.md) | lit-pbr carries a clear coat layer evaluated as a second lobe | Accepted | 2026-11-15 |
| [ADR-0116](0116-a-scene-depth-pre-pass-feeds-screen-space-ambient-occlusion.md) | A scene depth pre-pass feeds screen-space ambient occlusion | Accepted | 2026-11-15 |
| [ADR-0117](0117-lit-pbr-may-carry-a-detail-texture.md) | lit-pbr may carry a detail texture | Accepted | 2026-11-16 |
| [ADR-0118](0118-serialized-properties-of-game-components.md) | Game components persist the properties they mark with [SerializedProperty] (numbered ADR-0071 until 2026-11-16) | Accepted | 2026-10-08 |
| [ADR-0119](0119-unresolved-components-are-kept.md) | A component of unknown type is kept as an unresolved component (numbered ADR-0072 until 2026-11-16) | Accepted | 2026-10-08 |
| [ADR-0120](0120-preview-and-edit-documents-for-assets-without-one.md) | Assets without a document open in a read-only preview, and textures and static models get edit documents (numbered ADR-0073 until 2026-11-16) | Accepted | 2026-10-08 |
| [ADR-0121](0121-editor-cameras-have-an-infinite-far-plane.md) | The editor cameras have an infinite far plane (numbered ADR-0074 until 2026-11-16) | Accepted | 2026-10-09 |
| [ADR-0122](0122-the-editor-names-the-elements-and-components-it-creates.md) | The editor names the screen elements and components it creates (numbered ADR-0075 until 2026-11-16) | Accepted | 2026-10-09 |
| [ADR-0123](0123-a-static-model-asset-keeps-the-tangents-of-its-meshes.md) | A static model asset keeps the tangents of its meshes | Accepted | 2026-11-16 |
| [ADR-0124](0124-a-texture-asset-can-ask-for-its-mipmap-chain.md) | A texture asset can ask for its mipmap chain | Accepted | 2026-11-17 |
| [ADR-0125](0125-the-static-mesh-draw-order-is-fully-deterministic.md) | The static mesh draw order is fully deterministic | Accepted | 2026-11-17 |
| [ADR-0126](0126-a-lit-pbr-material-can-ask-for-its-emissive-to-receive-the-shadow.md) | A lit-pbr material can ask for its emissive to receive the shadow | Accepted | 2026-11-17 |
| [ADR-0127](0127-the-tap-count-of-the-shadow-filter-is-a-setting.md) | The tap count of the shadow filter is a setting | Accepted | 2026-11-18 |
| [ADR-0128](0128-the-engine-plays-mdec-videos-through-a-video-element.md) | The engine plays MDEC videos through a Video element (numbered ADR-0089 until 2026-11-19) | Accepted, amended by ADR-0281 | 2026-11-08 |
| [ADR-0129](0129-cutscene-actions-drive-named-sprite-entities-over-time.md) | Cutscene actions drive named sprite entities over time (numbered ADR-0090 until 2026-11-19) | Accepted | 2026-11-09 |
| [ADR-0130](0130-a-world-video-component-and-an-any-key-input.md) | A world video component plays under sprites, and an input entry can react to any key (numbered ADR-0091 until 2026-11-19) | Accepted (the sound it defers is played under ADR-0281) | 2026-11-09 |
| [ADR-0131](0131-sprites-of-equal-depth-follow-a-draw-order.md) | Sprites of equal depth follow a draw order, then their submission (numbered ADR-0092 until 2026-11-19) | Accepted | 2026-11-10 |
| [ADR-0132](0132-a-world-video-can-run-to-its-end-after-its-cutscene.md) | A world video can run to its end after the cutscene that started it (numbered ADR-0093 until 2026-11-19) | Accepted (the sound it defers is played under ADR-0281) | 2026-11-12 |
| [ADR-0133](0133-the-openal-output-pulls-the-mix-with-a-small-device-buffer.md) | The OpenAL output lets OpenAL Soft pull the mix, with a small device buffer (numbered ADR-0094 until 2026-11-19) | Accepted | 2026-11-17 |
| [ADR-0134](0134-cutscene-assets-are-edited-in-the-editor-on-their-action-tree.md) | Cutscene assets are edited in the editor, on their action tree (numbered ADR-0095 until 2026-11-19) | Accepted | 2026-11-17 |
| [ADR-0135](0135-the-cutscene-editor-previews-in-an-isolated-world-and-projects-the-tree-on-a-timeline.md) | The cutscene editor previews in an isolated world and projects its action tree on a timeline (numbered ADR-0096 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0136](0136-the-cutscene-editor-shows-an-outliner-and-typed-details-and-edits-the-structure.md) | The cutscene editor shows an action outliner and typed details, and edits the tree structure (numbered ADR-0097 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0137](0137-the-cutscene-timeline-is-a-read-only-projection-with-a-play-clock.md) | The cutscene timeline is a read-only projection of the action tree, fed by a play clock (numbered ADR-0098 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0138](0138-the-cutscene-preview-pauses-steps-and-seeks-by-replay.md) | The cutscene preview pauses, steps and seeks by replay, driven by a transport of the editing services (numbered ADR-0099 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0139](0139-the-cutscene-preview-shows-the-first-instant-and-keeps-the-world-live-after-the-end.md) | The cutscene preview shows the first instant at time 0 and keeps its world live once no play runs (numbered ADR-0100 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0140](0140-the-cutscene-editor-edits-the-action-tree-structure-by-mouse.md) | The cutscene editor edits the structure of the action tree by mouse (numbered ADR-0101 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0141](0141-the-cutscene-format-gains-an-at-action-and-the-timeline-places-actions-in-time.md) | The cutscene format gains an At action, and the timeline places actions in time (numbered ADR-0102 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0142](0142-the-cutscene-preview-draws-fades-simulates-an-input-and-plays-sound-on-demand.md) | The cutscene preview draws screen fades, simulates an input and plays sound on demand (numbered ADR-0103 until 2026-11-19) | Accepted | 2026-11-19 |
| [ADR-0143](0143-every-modified-document-asks-before-its-changes-are-lost.md) | Every modified document asks before its changes are lost (numbered ADR-0104 until 2026-11-19) | Accepted | 2026-11-19 |
| [ADR-0144](0144-a-world-file-can-be-written-from-entities-that-are-not-initialized.md) | A world file can be written from entities that are not initialized (numbered ADR-0128 until 2026-11-19) | Accepted | 2026-11-18 |
| [ADR-0145](0145-editor-remote-control-edits-entity-assets.md) | Editor remote control edits entity assets through their panel (numbered ADR-0129 until 2026-11-19) | Accepted | 2026-11-19 |
| [ADR-0146](0146-a-world-can-run-under-its-own-execution-policy.md) | A world can run under its own execution policy, and the cutscene preview runs sprite animations, particles and physics | Accepted | 2026-11-19 |
| [ADR-0147](0147-simple-cameras-and-behaviour-components.md) | Cameras become simple, their behaviours become components (numbered ADR-0144 until 2026-11-20) | Accepted | 2026-11-19 |
| [ADR-0148](0148-camera-behaviours-are-components-that-pose-a-simple-camera.md) | Camera behaviours are components that pose a simple camera (numbered ADR-0145 until 2026-11-20) | Accepted | 2026-11-19 |
| [ADR-0149](0149-the-old-camera-classes-are-removed-and-their-data-is-migrated-once.md) | The old camera classes are removed and their data is migrated once | Accepted | 2026-11-19 |
| [ADR-0150](0150-the-2d-camera-is-posed-by-its-transform.md) | The 2d camera is posed by its transform | Accepted | 2026-11-19 |
| [ADR-0151](0151-a-sprite-is-drawn-with-the-world-transform-of-its-component.md) | A sprite is drawn with the world transform of its component | Accepted | 2026-11-21 |
| [ADR-0152](0152-the-bounds-of-an-entity-include-its-children.md) | The bounds of an entity include its child components, and the bounds of a camera stand on the camera | Accepted | 2026-11-21 |
| [ADR-0153](0153-a-camera-keeps-its-depth-range-when-it-joins-a-world.md) | A camera keeps its depth range when it joins a world | Accepted | 2026-11-22 |
| [ADR-0154](0154-a-lit-pbr-material-can-carry-its-own-flat-ambient-colour.md) | A lit-pbr material can carry its own flat ambient colour (numbered ADR-0146 until 2026-11-22) | Accepted | 2026-11-21 |
| [ADR-0155](0155-the-directional-shadow-can-be-projected-in-perspective-from-a-virtual-light.md) | The directional shadow can be projected in perspective from a virtual light (numbered ADR-0147 until 2026-11-22) | Accepted | 2026-11-22 |
| [ADR-0156](0156-the-colour-pipeline-gains-brightness-contrast-and-colour-offset-settings.md) | The colour pipeline gains brightness, contrast and colour offset settings (numbered ADR-0148 until 2026-11-22) | Accepted | 2026-11-22 |
| [ADR-0157](0157-skinned-meshes-multiply-their-vertex-colour-and-draw-without-a-texture.md) | Skinned meshes multiply their vertex colour into the base colour and are drawn without a texture | Accepted | 2026-11-23 |
| [ADR-0158](0158-an-animation-track-can-hold-its-values-between-keyframes.md) | An animation track can hold its values between keyframes, and the mode is kept from glTF to `.skeletonAnim` | Accepted | 2026-11-23 |
| [ADR-0159](0159-a-skinned-mesh-chooses-looping-keeps-its-speed-and-signals-the-end-of-an-animation.md) | A skinned mesh component chooses looping, keeps its playback speed and signals the end of an animation | Accepted | 2026-11-23 |
| [ADR-0160](0160-skinned-pbr-materials-and-shared-transparency.md) | Skinned PBR materials and shared transparency (PBR extensions retained on `feature/skinned-pbr`) | Accepted | 2026-11-25 |
| [ADR-0161](0161-a-cutscene-sound-or-music-can-outlive-its-world.md) | A cutscene sound or music action can outlive its world | Accepted | 2026-11-26 |
| [ADR-0162](0162-a-video-plays-its-wav-audio-section-and-paces-its-frames-on-the-played-position.md) | A video plays its WAV audio section and paces its frames on the played position of its voice | Superseded by ADR-0281 | 2026-11-26 |
| [ADR-0163](0163-global-transparency-across-renderer-boundaries.md) | Global transparency across renderer boundaries | Accepted | 2026-11-26 |
| [ADR-0164](0164-unambiguous-converted-material-alpha.md) | Unambiguous converted material alpha | Accepted | 2026-11-26 |
| [ADR-0165](0165-a-triangle-mesh-collision-field-is-an-analytic-field-with-neighbours.md) | A triangle mesh collision field is an analytic field with neighbours and a stateful move query | Accepted, amended by ADR-0282 | 2026-11-26 |
| [ADR-0166](0166-a-collision-triangle-mesh-is-a-versioned-binary-asset.md) | A collision triangle mesh is a versioned binary asset shared by the fields that use it | Accepted, amended by ADR-0282 | 2026-11-26 |
| [ADR-0167](0167-the-state-of-a-triangle-field-lives-in-the-field.md) | The dynamic state of a triangle field lives in the field, is filtered by actor mask, and is restored by snapshot | Accepted | 2026-11-26 |
| [ADR-0168](0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md) | A character controller moves on a triangle field as a circle through the stateful mover query | Accepted, amended by ADR-0283 | 2026-11-26 |
| [ADR-0169](0169-the-perspective-camera-scales-its-picture-for-non-square-pixels.md) | The perspective camera scales its picture about the camera axis for pixels that are not square | Accepted | 2026-11-27 |
| [ADR-0170](0170-translucent-sprites-are-drawn-after-the-others-farthest-first.md) | Translucent sprites are drawn after the others, farthest first, without writing depth | Accepted | 2026-11-28 |
| [ADR-0171](0171-a-static-sprite-scales-its-colour-up-to-twice.md) | A static sprite scales its colour up to twice | Accepted | 2026-11-27 |
| [ADR-0172](0172-a-frame-fade-can-sweep-the-screen-from-an-edge.md) | A frame fade can sweep the screen from an edge | Accepted, amended by ADR-0392 | 2026-11-27 |
| [ADR-0173](0173-documentation-layout.md) | Documentation layout, one index per folder, finished plans kept as summaries | Accepted, amended by ADR-0389 | 2026-11-30 |
| [ADR-0174](0174-backfill-casaengine-architecture-audit.md) | CasaEngine architecture audit for hosting a UI framework, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0175](0175-backfill-casaengine-architecture-refactor.md) | CasaEngine UI architecture refactor tasks, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0176](0176-backfill-screen-editor-implementation.md) | MGUI screen editor implementation, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0177](0177-backfill-ai-guidelines.md) | AI agent guidance files, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0178](0178-backfill-architecture-editor-refacto.md) | Runtime and editor authoring separation refactor, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0179](0179-backfill-asset-handles.md) | Reference-counted resources and bitmap fonts, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0180](0180-backfill-audio-stereo-voices-mute.md) | Software stereo voices and project audio mute, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0181](0181-backfill-audit-verify-editor-ingame-separation.md) | Editor and runtime separation audit, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0182](0182-backfill-casaengine-folder-hierarchy-refactor.md) | CasaEngine folder hierarchy refactor, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0183](0183-backfill-casaengine-material-architecture-refactor.md) | CasaEngine material architecture refactor, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0184](0184-backfill-content-browser.md) | Content Browser in the engine, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0185](0185-backfill-coroutines-v1.md) | Coroutines V1 implementation, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0186](0186-backfill-cutscene-editor-fidelity.md) | Cutscene editor preview fidelity (fades, input, sound), decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0187](0187-backfill-cutscene-editor-outliner-details.md) | Cutscene editor action tree and typed details, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0188](0188-backfill-cutscene-editor-placement.md) | Cutscene editor free placement in time, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0189](0189-backfill-cutscene-editor-preview.md) | Cutscene editor isolated world preview, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0190](0190-backfill-cutscene-editor-structure.md) | Cutscene editor structure editing by mouse, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0191](0191-backfill-cutscene-editor-timeline.md) | Cutscene editor read-only timeline, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0192](0192-backfill-cutscene-editor-transport.md) | Cutscene editor pause, step and playhead seek, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0193](0193-backfill-cutscene-property-editing.md) | Cutscene property editing in the editor, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0194](0194-backfill-data-driven-screen-flow.md) | Data-driven UI screen flow, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0195](0195-backfill-demos-onboarding.md) | Demos readable by a new user, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0196](0196-backfill-drag-n-drop.md) | Extensible asset drag and drop architecture, decisions of the plan (backfill) | Superseded by ADR-0224 | 2026-11-30 (backfill) |
| [ADR-0197](0197-backfill-editor-contextual-panels.md) | Contextual editor panels and global selection, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0198](0198-backfill-editor-contextual-tool-panels.md) | Contextual tool panels per asset type, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0199](0199-backfill-editor-infinite-view-distance.md) | Infinite view distance for editor cameras, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0200](0200-backfill-editor-material.md) | Material property editing in the editor, decisions of the plan (backfill) | Superseded by ADR-0213 and ADR-0224 | 2026-11-30 (backfill) |
| [ADR-0201](0201-backfill-editor-mouse-preferences.md) | Editor mouse and camera preferences, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0202](0202-backfill-editor-remote-control-2.md) | Editor remote control for assets and panels, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0203](0203-backfill-editor-remote-control.md) | Editor remote control by CLI and MCP, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0204](0204-backfill-editor-workspace-layout.md) | Editor workspaces with per-mode layouts, decisions of the plan (backfill) | Superseded by ADR-0197 | 2026-11-30 (backfill) |
| [ADR-0205](0205-backfill-entity-asset-remote.md) | Remote editing of entity assets, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0206](0206-backfill-forward-lighting-shadows.md) | Forward lighting shadows and light binder, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0207](0207-backfill-known-defects-gltf-alpha-probe.md) | Opaque glTF alpha and failed probe assets, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0208](0208-backfill-light-component-editor-visualization.md) | Light component editor visualization, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0209](0209-backfill-light-component.md) | Light component implementation, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0210](0210-backfill-material-inspector-stability.md) | Material inspector stability, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0211](0211-backfill-material-preview-physics-isolation.md) | Physics isolation of the material preview world, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0212](0212-backfill-material-shader-deep-audit.md) | Materials, shaders and effects deep audit, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0213](0213-backfill-material-system-modernization.md) | Material system modernization, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0214](0214-backfill-material.md) | Material system for static mesh rendering, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0215](0215-backfill-mgui-desktop-frame-nonalloc.md) | Allocation-free full MGUI desktop frame, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0216](0216-backfill-mgui-draw-nonalloc-finish.md) | Finishing allocation-free MGUI drawing, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0217](0217-backfill-mgui-nonalloc-suite.md) | Continuing allocation-free MGUI drawing, controls and text, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0218](0218-backfill-mgui-package-alignment.md) | Package alignment after the MGUI submodule update, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0219](0219-backfill-mgui-polygon-triangulation.md) | Filling polygons without DrawSolidPolygon, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0220](0220-backfill-mgui-text-nonalloc.md) | Allocation-free MGTextBlock text pipeline, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0221](0221-backfill-modern-animation-system.md) | Modern complete animation system for skinned meshes, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0222](0222-backfill-multi-view-editor.md) | Editor migration to one runtime and N viewports, decisions of the plan (backfill) | Superseded by ADR-0224 | 2026-11-30 (backfill) |
| [ADR-0223](0223-backfill-navigation-engine.md) | Navigation engine V1 on tilemap grids, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0224](0224-backfill-new-editor.md) | New pure MonoGame editor on MGUI, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0225](0225-backfill-offline-world-writer.md) | Writing a world from uninitialized entities, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0226](0226-backfill-oriented-sprites.md) | Sprites oriented by their transform, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0227](0227-backfill-origin-main-integration-2.md) | Second integration of origin/main and creation folder checks, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0228](0228-backfill-particle-system-implementation.md) | Particle system implementation plan, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0229](0229-backfill-pbr-rendering.md) | PBR rendering implementation plan, decisions of the plan (backfill) | Superseded by ADR-0103 | 2026-11-30 (backfill) |
| [ADR-0230](0230-backfill-psx-spu-capture-conformance.md) | PSX SPU capture conformance, decisions of the plan (backfill) | Superseded by ADR-0540 | 2026-11-30 (backfill) |
| [ADR-0231](0231-backfill-remote-path-segments.md) | Editor remote control path segments check, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0232](0232-backfill-rgce-editor-project-engine.md) | Loading and editing a consuming project in the editor, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0233](0233-backfill-runtime-save-jobject-cleanup.md) | Runtime Save(JObject) cleanup, decisions of the plan (backfill) | Superseded by ADR-0527 | 2026-11-30 (backfill) |
| [ADR-0234](0234-backfill-screen-effect-above-ui.md) | Screen effect drawn above the UI, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0235](0235-backfill-shader-files.md) | Shader files analysis and cleanup, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0236](0236-backfill-skeletal-animation-blending-port.md) | Skeletal animation blending demo port, decisions of the plan (backfill) | Accepted (E14 superseded by ADR-0321) | 2026-11-30 (backfill) |
| [ADR-0237](0237-backfill-sound-exclusion-groups.md) | Sound exclusion groups, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0238](0238-backfill-sprite-viewer-and-thumbnails.md) | Sprite viewer and engine-rendered thumbnails, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0239](0239-backfill-staticmodel-component-material-overrides.md) | StaticModelComponent per-slot material overrides, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0240](0240-backfill-tilemap-depth-integration.md) | TileMap 2D depth integration plan, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0241](0241-backfill-tilemap-depth-settings.md) | TileMap depth settings applied at render time, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0242](0242-backfill-timeline-generic.md) | Generic timeline Track/Item base, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0243](0243-backfill-unreal-viewport-camera.md) | Unreal-style viewport camera controls, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0244](0244-backfill-viewmanager-v2.md) | ViewManager v2 multi-view evolution, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0245](0245-backfill-world-message-bus-migration.md) | World-scoped message bus migration, decisions of the plan (backfill) | Accepted (superseded in part) | 2026-11-30 (backfill) |
| [ADR-0246](0246-backfill-xaml-runtime-bridge.md) | XAML runtime bridge for MGUI screens, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0247](0247-backfill-yarn-extension-points.md) | YarnDialogueRunner generic extension points, decisions of the plan (backfill) | Accepted | 2026-11-30 (backfill) |
| [ADR-0248](0248-every-way-an-entity-leaves-a-world-detaches-its-components.md) | Every way an entity leaves a world detaches its components; re-entry attaches them again (extends ADR-0037) (numbered ADR-0157 until 2026-11-30, ADR-0173 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0249](0249-entity-isenabled-notifies-only-a-change.md) | Entity.IsEnabled notifies only a change (numbered ADR-0158 until 2026-11-30, ADR-0174 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0250](0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md) | A component's re-entry into a world is safe, and the engine enters a component once (numbered ADR-0159 until 2026-11-30, ADR-0175 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0251](0251-a-failed-entry-leaves-the-world-as-it-was.md) | A failed entry leaves the world as it was (numbered ADR-0160 until 2026-11-30, ADR-0176 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0252](0252-the-editor-enters-an-entity-before-restoring-its-flags.md) | The editor enters an entity before restoring its flags (numbered ADR-0161 until 2026-11-30, ADR-0177 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0253](0253-the-engine-clears-the-current-world-when-the-game-closes.md) | The engine clears the current world when the game closes; a world passed by reference stays its caller's (numbered ADR-0162 until 2026-11-30, ADR-0178 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0254](0254-a-static-sprites-collision-contacts-are-dispatched-like-those-of-the-other-collideable-components.md) | A static sprite's collision contacts are dispatched like those of the other collideable components (numbered ADR-0163 until 2026-11-30, ADR-0179 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0255](0255-the-component-life-cycle-contract.md) | The component life cycle contract (replaces the `World != null` entry rule of ADR-0250) (numbered ADR-0164 until 2026-11-30, ADR-0180 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0256](0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md) | An inactive component is neither updated nor drawn, and visibility only affects rendering (numbered ADR-0165 until 2026-11-30, ADR-0181 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0257](0257-components-register-in-onenable-and-ondisable.md) | Components register in OnEnable and OnDisable (numbered ADR-0166 until 2026-11-30, ADR-0182 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0258](0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md) | Play begins and ends once per entity, the world's end always runs (numbered ADR-0167 until 2026-11-30, ADR-0183 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0259](0259-the-edit-world-sleeps-during-play.md) | The edit world sleeps during play (numbered ADR-0168 until 2026-11-30, ADR-0184 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0260](0260-a-view-keeps-an-active-camera.md) | A view keeps an active camera (numbered ADR-0169 until 2026-11-30, ADR-0185 until 2026-12-02) | Accepted | 2026-11-23 |
| [ADR-0261](0261-a-lens-flare-component-drawn-after-the-tone-curve.md) | A lens flare component drawn after the tone curve (numbered ADR-0186 until 2026-12-02) | Accepted; occlusion amended by ADR-0262 | 2026-12-01 |
| [ADR-0262](0262-the-lens-flare-is-occluded-by-an-occlusion-query.md) | The lens flare is occluded by an occlusion query (numbered ADR-0187 until 2026-12-02) | Accepted | 2026-12-02 |
| [ADR-0263](0263-the-reverb-output-resampling-has-a-gain-of-two.md) | The reverb output resampling has a gain of two (numbered ADR-0160 until 2026-12-04) | Superseded by ADR-0540 | 2026-11-30 |
| [ADR-0264](0264-a-video-plays-the-sound-of-its-container-and-follows-its-clock.md) | A video plays the sound of its container and follows its clock (numbered ADR-0161 until 2026-12-04) | Superseded by ADR-0281 | 2026-11-30 |
| [ADR-0265](0265-a-video-can-be-drawn-as-the-background-of-the-3d-view.md) | A video can be drawn as the background of the 3D view (numbered ADR-0162 until 2026-12-04) | Accepted, amended by ADR-0257 | 2026-11-30 |
| [ADR-0266](0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md) | A camera track plays a keyed pose on the video clock (numbered ADR-0163 until 2026-12-04) | Accepted, amended by ADR-0257, ADR-0352, ADR-0353 and ADR-0393 | 2026-11-30 |
| [ADR-0267](0267-a-walk-mesh-is-a-triangulated-collision-field-installed-by-a-component.md) | A walk mesh is a triangulated collision field installed by a component (numbered ADR-0164 until 2026-12-04) | Superseded by ADR-0282 | 2026-11-30 |
| [ADR-0268](0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md) | A character controller walks a walk mesh at the fixed step of the world (numbered ADR-0165 until 2026-12-04) | Superseded in part by ADR-0283 | 2026-11-30 |
| [ADR-0269](0269-solid-cylinders-block-characters-on-a-walk-mesh-and-tell-who-to-talk-to.md) | Solid cylinders block characters on a walk mesh and tell who to talk to (numbered ADR-0166 until 2026-12-04) | Accepted, amended by ADR-0282 and ADR-0257 | 2026-11-30 |
| [ADR-0270](0270-trigger-segments-raise-touch-cross-and-facing-events-for-walking-characters.md) | Trigger segments raise touch, cross and facing events for walking characters (numbered ADR-0167 until 2026-12-04) | Accepted, amended by ADR-0282 | 2026-11-30 |
| [ADR-0271](0271-a-character-hands-its-position-to-a-jump-or-a-ladder-move.md) | A character hands its position to a jump or a ladder move (numbered ADR-0168 until 2026-12-04) | Accepted, amended by ADR-0283 and ADR-0588 | 2026-11-30 |
| [ADR-0272](0272-the-editor-viewport-draws-hidden-entities-without-changing-them.md) | The editor viewport draws hidden entities without changing them (numbered ADR-0169 until 2026-12-04) | Accepted | 2026-12-01 |
| [ADR-0273](0273-the-editor-viewport-follows-the-up-axis-of-the-worlds-space-policy.md) | The editor viewport follows the up axis of the world's space policy (numbered ADR-0170 until 2026-12-04) | Accepted | 2026-12-01 |
| [ADR-0274](0274-the-bounds-of-an-entity-count-the-extent-of-its-walk-mesh.md) | The bounds of an entity count the extent of its walk mesh (numbered ADR-0171 until 2026-12-04) | Accepted, amended by ADR-0282 and ADR-0257 | 2026-12-01 |
| [ADR-0275](0275-the-editor-viewport-scales-its-fly-speed-and-its-grid-with-the-camera-distance.md) | The editor viewport scales its fly speed and its grid with the camera distance (numbered ADR-0172 until 2026-12-04) | Accepted | 2026-12-01 |
| [ADR-0276](0276-the-editor-viewport-shows-the-cameras-of-the-world-previews-and-pilots-the-selected-one.md) | The editor viewport shows the cameras of the world, previews and pilots the selected one (numbered ADR-0173 until 2026-12-04) | Accepted | 2026-12-01 |
| [ADR-0277](0277-the-screen-preview-shows-a-screen-at-the-chosen-window-size-and-design-scale.md) | The screen preview shows a screen at the chosen window size and design scale (numbered ADR-0174 until 2026-12-04) | Accepted | 2026-12-02 |
| [ADR-0278](0278-a-screen-may-fill-the-view-in-design-pixels.md) | A screen may fill the view in design pixels (numbered ADR-0175 until 2026-12-04) | Accepted | 2026-12-02 |
| [ADR-0279](0279-the-screen-preview-holds-the-bitmap-fonts-a-screen-declares.md) | The screen preview holds the bitmap fonts a screen declares (numbered ADR-0176 until 2026-12-04) | Accepted | 2026-12-03 |
| [ADR-0280](0280-the-cutscene-timeline-resizes-snaps-and-takes-keys.md) | The cutscene timeline resizes bars, snaps to its neighbours and takes keys, and the preview gets a speed (numbered ADR-0177 until 2026-12-04) | Accepted (numbered ADR-0151 on its branch until 2026-12-04) | 2026-11-21 |
| [ADR-0281](0281-one-video-player-plays-the-sound-of-its-container.md) | One video player plays the sound of its container, on a chosen bus, under the controls of its host | Accepted | 2026-12-04 |
| [ADR-0282](0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md) | One triangle field with a version 2 format, stacked floors and segments | Accepted | 2026-12-04 |
| [ADR-0283](0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md) | A character controller picks footprint, glide or heading moves by a setting | Accepted | 2026-12-04 |
| [ADR-0284](0284-the-screen-overlay-can-draw-a-picture.md) | The screen overlay can draw a picture | Accepted | 2026-11-28 |
| [ADR-0285](0285-ground-regions-are-polygons-a-game-adds-to-the-world-at-run-time.md) | Ground regions are polygons a game adds to the world at run time | Accepted | 2026-12-02 |
| [ADR-0286](0286-ground-regions-raise-enter-inside-and-exit-events-for-characters.md) | Ground regions raise enter, inside and exit events for characters | Accepted | 2026-12-02 |
| [ADR-0287](0287-the-interaction-target-search-can-take-its-facing-and-up-axis-from-the-caller.md) | The interaction target search can take its facing and up axis from the caller | Accepted | 2026-12-02 |
| [ADR-0288](0288-a-game-effect-runs-as-a-full-screen-pass-with-a-history.md) | A game effect runs as a full-screen pass with a history | Accepted | 2026-12-05 |
| [ADR-0289](0289-the-full-screen-pass-also-runs-on-a-view-drawn-into-its-own-target.md) | The full-screen pass also runs on a view drawn into its own target | Accepted | 2026-12-05 |
| [ADR-0290](0290-the-gltf-preview-draws-the-model-the-runtime-loads.md) | The glTF preview draws the model the runtime loads | Accepted | 2026-12-05 |
| [ADR-0291](0291-the-gltf-reader-names-the-nodes-that-have-no-name.md) | The glTF reader names the nodes that have no name | Accepted | 2026-12-05 |
| [ADR-0292](0292-a-rigged-material-declares-additive-or-subtractive-blending.md) | A rigged material declares additive or subtractive blending | Accepted | 2026-12-06 |
| [ADR-0293](0293-a-world-can-sleep-while-another-plays-and-resume.md) | A world can sleep while another plays, then resume | Accepted | 2026-12-07 |
| [ADR-0294](0294-the-full-screen-pass-may-cover-the-whole-window.md) | The full-screen pass may cover the whole window | Accepted | 2026-12-07 |
| [ADR-0295](0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md) | Per-component tint and blend mode override for skinned meshes | Accepted | 2026-12-08 |
| [ADR-0296](0296-per-component-base-colour-tint-for-skinned-meshes.md) | Per-component base colour tint for skinned meshes | Accepted | 2026-12-08 |
| [ADR-0297](0297-a-project-effect-is-catalogued-as-its-source-and-loaded-from-a-derived-cache.md) | A project effect is catalogued as its source and loaded from a derived cache | Accepted | 2026-12-09 |
| [ADR-0298](0298-one-gltf-reader-for-the-game-and-the-editor.md) | One glTF reader for the game and the editor | Accepted | 2026-12-09 |
| [ADR-0299](0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md) | A static model keeps the vertex colours and embedded images of its glTF source | Accepted | 2026-12-09 |
| [ADR-0300](0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md) | A world may use the whole window, or render at the presented size | Accepted | 2026-12-10 |
| [ADR-0301](0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md) | A sprite may pick its texel from its position on the screen | Accepted | 2026-12-11 |
| [ADR-0302](0302-cutscenes-take-roles-run-concurrently-and-raise-events.md) | Cutscenes take roles, run concurrently and raise events | Accepted | 2026-12-11 |
| [ADR-0303](0303-cutscenes-drive-entity-gestures.md) | Cutscenes drive entity gestures | Accepted (P6 no-follow superseded in part by ADR-0317, P5 amended by ADR-0354) | 2026-12-11 |
| [ADR-0304](0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md) | Cutscene directors may run on a clock the game advances | Accepted, amended by ADR-0352 and ADR-0392 | 2026-12-11 |
| [ADR-0305](0305-cutscene-clips-may-start-at-a-given-time.md) | Cutscene clips may start at a given time | Accepted | 2026-12-11 |
| [ADR-0306](0306-parallel-branches-start-on-the-step-of-a-game-driven-clock.md) | Parallel branches start on the step of a game-driven clock | Accepted | 2026-12-11 |
| [ADR-0307](0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md) | A viewable asset opens in the standard viewport, with its details in the Inspector | Accepted | 2026-12-11 |
| [ADR-0308](0308-the-editor-inspector-uses-the-mgui-inspector-control.md) | The editor inspector uses the MGUI inspector control | Accepted | 2026-12-11 |
| [ADR-0309](0309-a-ui-frame-lays-out-the-screens-changes-before-it-is-drawn.md) | A UI frame lays out the screens' changes before it is drawn | Superseded by ADR-0312 | 2026-12-12 |
| [ADR-0310](0310-the-cutscene-timeline-updates-its-times-apart-from-its-structure.md) | The cutscene timeline updates its times apart from its structure | Accepted | 2026-12-12 |
| [ADR-0311](0311-the-cutscene-timeline-computes-the-duration-of-a-sprite-move-from-its-distance.md) | The cutscene timeline computes the duration of a sprite move from its distance | Accepted | 2026-12-12 |
| [ADR-0312](0312-the-ui-is-laid-out-just-before-it-is-drawn.md) | The UI is laid out just before it is drawn | Accepted | 2026-12-12 |
| [ADR-0313](0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md) | Cutscenes are previewed in demo worlds that bind their roles | Accepted | 2026-12-12 |
| [ADR-0314](0314-the-cutscene-timeline-has-a-row-per-role.md) | The cutscene timeline has a row per role | Accepted | 2026-12-13 |
| [ADR-0315](0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md) | Every inspector view uses the inspector control and the editor history | Accepted, amended by ADR-0558 | 2026-12-13 |
| [ADR-0316](0316-skinned-meshes-can-blend-their-nearest-layer-only.md) | Skinned meshes can blend their nearest layer only | Accepted | 2026-12-13 |
| [ADR-0317](0317-a-cutscene-sound-may-be-placed-on-a-bone-and-follow-it.md) | A cutscene sound may be placed on a bone of its entity, and may follow it | Accepted | 2026-12-13 |
| [ADR-0318](0318-inspector-open-points-of-the-adoption.md) | The open points of the inspector adoption | Accepted | 2026-12-13 |
| [ADR-0319](0319-the-engine-enables-seamless-cube-map-filtering-under-opengl.md) | The engine enables seamless cube map filtering under OpenGL (numbered ADR-0157 until 2026-12-14) | Accepted | 2026-11-23 |
| [ADR-0320](0320-tooling-reads-a-static-model-through-the-import-read.md) | Tooling reads a static model through the import read | Accepted | 2026-12-14 |
| [ADR-0321](0321-fog-settings-are-a-world-environment-block.md) | Fog settings are a world environment block resolved per view (numbered ADR-0288 until 2026-12-21) | Accepted | 2026-12-07 |
| [ADR-0322](0322-render-only-depth-based-height-warp.md) | The depth-based height warp is render-only, resolved per view and applied identically in every pass (numbered ADR-0289 until 2026-12-21) | Accepted | 2026-12-08 |
| [ADR-0323](0323-shifting-a-group-of-entities-is-an-origin-change.md) | Shifting a group of entities is an origin change applied by the world (numbered ADR-0290 until 2026-12-21) | Accepted | 2026-12-08 |
| [ADR-0324](0324-animated-uv-transform-per-material.md) | A static model material carries one animated UV transform, driven by the time of its world | Accepted | 2026-12-21 |
| [ADR-0325](0325-uv-scroll-wrapped-in-a-texture-sub-rectangle.md) | The UV scroll of a material can wrap inside a sub-rectangle of its textures | Accepted | 2026-12-21 |
| [ADR-0326](0326-nearest-floor-query-of-the-triangle-field.md) | The triangle field answers the nearest floor above or below a height | Accepted | 2026-12-21 |
| [ADR-0327](0327-disabled-collision-groups-are-ignored-by-ground-queries.md) | A disabled collision group of a triangle field is ignored by its ground queries | Accepted | 2026-12-21 |
| [ADR-0328](0328-fallback-triangles-of-the-nearest-floor-query.md) | Fallback triangles lose the nearest floor query on their edge | Accepted | 2026-12-21 |
| [ADR-0329](0329-material-depth-bias.md) | A material carries a depth bias applied by the rasterizer state | Accepted | 2026-12-21 |
| [ADR-0330](0330-launch-arguments-reach-the-gameplay-code.md) | Launch arguments reach the gameplay code through the runtime context | Accepted (D19 amended by ADR-0400) | 2026-12-22 |
| [ADR-0331](0331-remote-command-for-material-render-states.md) | The editor remote control sets the render states of a material | Accepted | 2026-12-22 |
| [ADR-0332](0332-fallback-edges-and-triangle-order-tie-break.md) | Fallback triangles choose their fallback edges, and the nearest floor query may break ties by triangle order | Accepted | 2026-12-22 |
| [ADR-0333](0333-a-world-may-draw-its-2d-layers-at-the-virtual-size-and-its-3d-passes-at-native-size.md) | A world may draw its 2D layers at the virtual size and its 3D passes at native size | Accepted | 2026-12-22 |
| [ADR-0334](0334-data-driven-screen-element-animations.md) | Data-driven screens animate their elements with `animate` and `wait_animations` | Accepted | 2026-12-22 |
| [ADR-0335](0335-input-blocking-and-focus-markers-during-transitions.md) | A waiting screen blocks its input and may hide its focus markers | Accepted | 2026-12-22 |
| [ADR-0336](0336-input-mappings-bind-any-number-of-inputs.md) | An input mapping entry binds any number of inputs, stick directions included | Accepted | 2026-12-22 |
| [ADR-0337](0337-per-screen-navigation-directions.md) | A data-driven screen chooses the directions that navigate | Accepted | 2026-12-22 |
| [ADR-0338](0338-half-axis-release-threshold.md) | A half axis is released below a lower threshold than the one it is pressed at | Accepted | 2026-12-22 |
| [ADR-0340](0340-cutscene-screen-fades-in-seconds-match-frame-fades.md) | Cutscene screen fades in seconds match frame fades | Accepted, amended by ADR-0392 | 2026-12-22 |
| [ADR-0341](0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md) | Frame-counted cutscene and fade APIs are deprecated | Accepted, amended by ADR-0392 | 2026-12-22 |
| [ADR-0342](0342-analog-mappings-rescale-through-an-axis-dead-zone.md) | Analog mappings rescale through an axis dead zone | Accepted | 2026-12-22 |
| [ADR-0343](0343-screen-fades-can-reveal-through-a-mask-texture.md) | Screen fades can reveal through a mask texture | Accepted | 2026-12-22 |
| [ADR-0344](0344-a-cutscene-can-wait-for-a-signal-from-the-game.md) | A cutscene can wait for a signal from the game | Accepted | 2026-12-22 |
| [ADR-0345](0345-ui-screens-declare-animations-and-input-commands.md) | Data-driven UI screens declare animation trees and input commands | Accepted | 2026-12-22 |
| [ADR-0346](0346-a-cutscene-may-show-hide-and-fade-an-entity.md) | A cutscene may show, hide and fade an entity | Accepted | 2026-12-13 |
| [ADR-0347](0347-a-camera-track-may-follow-an-entity-or-a-bone.md) | A camera track may follow an entity or a bone | Accepted, amended by ADR-0352 | 2026-12-14 |
| [ADR-0348](0348-camera-tracks-can-use-hermite-keys.md) | Camera tracks can use Hermite keys | Accepted, amended by ADR-0393 | 2026-12-13 |
| [ADR-0349](0349-the-display-rate-changes-at-run-time.md) | The display rate changes at run time | Accepted | 2026-12-14 |
| [ADR-0350](0350-logic-steps-are-drawn-interpolated.md) | Logic steps are drawn interpolated | Accepted, amended by ADR-0378, ADR-0379 and ADR-0393 | 2026-12-13 |
| [ADR-0351](0351-visual-effect-assets.md) | Visual effect assets | Accepted, amended by ADR-0365 and ADR-0459 | 2026-12-15 |
| [ADR-0352](0352-a-game-driven-director-poses-camera-tracks-at-its-steps.md) | A game-driven director poses camera tracks at its steps | Accepted, amended by ADR-0393 | 2026-12-14 |
| [ADR-0353](0353-a-camera-action-chooses-the-track-it-plays.md) | A camera action chooses the track it plays | Accepted | 2026-12-14 |
| [ADR-0354](0354-moveby-may-turn-the-entity.md) | MoveBy may turn the entity | Accepted | 2026-12-14 |
| [ADR-0355](0355-cutscenes-drive-virtual-camera-shots.md) | Cutscenes drive virtual camera shots | Accepted | 2026-12-14 |
| [ADR-0356](0356-particle-arc-axis-velocity-damping-uniform-size.md) | Particle shape arc and orientation, per-axis start velocity and damping, uniform start size | Accepted | 2026-12-15 |
| [ADR-0360](0360-opt-in-clip-anchor-pose.md) | Opt-in clip anchor poses at logic steps | Accepted | 2026-12-16 |
| [ADR-0361](0361-visual-effects-target-child-entities.md) | Visual effects can target child entities | Accepted, amended by ADR-0378 | 2026-12-16 |
| [ADR-0363](0363-entity-assets-persist-child-entities.md) | Entity assets persist child entities | Accepted | 2026-12-16 |
| [ADR-0364](0364-visual-effect-editor-workspace.md) | Visual effect editor workspace | Accepted | 2026-12-16 |
| [ADR-0365](0365-bound-mesh-opacity-defaults-to-alpha-blending.md) | Bound mesh opacity defaults to alpha blending | Accepted | 2026-12-17 |
| [ADR-0366](0366-composite-the-editor-ground-grid-before-mesh-transparency.md) | Composite the editor ground grid before mesh transparency | Accepted | 2026-12-17 |
| [ADR-0367](0367-background-mesh-render-layer.md) | Background mesh render layer | Accepted | 2026-12-17 |
| [ADR-0368](0368-instrument-the-first-world-update.md) | Instrument the first world update | Accepted | 2026-12-17 |
| [ADR-0369](0369-read-joints-and-camera-tracks-at-render-time.md) | Read joints and camera tracks at render time | Accepted, amended by ADR-0393 | 2026-12-17 |
| [ADR-0370](0370-read-autonomous-tracks-at-commits-and-place-drawn-children.md) | Read autonomous tracks at commits and place drawn children | Accepted, amended by ADR-0393 | 2026-12-17 |
| [ADR-0371](0371-particle-meshes-and-contact-events.md) | Particle meshes and contact events | Accepted | 2026-12-18 |
| [ADR-0372](0372-route-inspector-history-by-text-draft.md) | Route inspector history shortcuts by text draft | Accepted | 2026-12-19 |
| [ADR-0373](0373-independent-particle-spawn-velocity-frames.md) | Independent particle spawn velocity frames | Accepted | 2026-12-19 |
| [ADR-0374](0374-configurable-particle-ground-rest-speed.md) | Configurable particle ground rest speed | Accepted | 2026-12-19 |
| [ADR-0375](0375-particle-billboard-render-pivots.md) | Particle billboard render pivots | Accepted | 2026-12-19 |
| [ADR-0376](0376-visual-effect-anchor-step-start-poses.md) | Visual effect anchor step-start poses | Accepted | 2026-12-20 |
| [ADR-0377](0377-visual-effect-preview-drives-a-stand-in-clip.md) | Visual effect preview drives a stand-in clip | Accepted | 2026-12-20 |
| [ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md) | Visual effects drawn at the render time of their clock | Accepted, amended by ADR-0379, ADR-0410 and ADR-0414 | 2026-12-20 |
| [ADR-0379](0379-a-placement-compensated-by-its-skeleton-is-cut-with-it.md) | A placement compensated by its skeleton is cut with it | Accepted, amended by ADR-0382 | 2026-12-21 |
| [ADR-0380](0380-visual-effect-trail-element.md) | Visual effect trail element | Accepted, amended by ADR-0409 and ADR-0418 | 2026-12-21 |
| [ADR-0381](0381-editor-shows-and-lists-model-joints.md) | Editor shows and lists the joints of a model | Accepted, amended by ADR-0395 | 2026-12-21 |
| [ADR-0382](0382-a-placement-that-changes-its-animation-is-cut-whole.md) | A placement that changes its animation is cut whole | Accepted | 2026-12-21 |
| [ADR-0383](0383-cutscene-preview-plays-companion-cutscenes.md) | Cutscene preview plays companion cutscenes | Accepted | 2026-12-22 |
| [ADR-0384](0384-effect-mesh-rotation-flipbook-and-particle-rows.md) | Effect mesh rotation tracks, mesh flipbooks and particle rows | Accepted | 2026-12-22 |
| [ADR-0385](0385-effect-anchors-root-axes-and-bone-walks.md) | Effect anchors take the axes of the target root, and draw their bone from bone walks | Accepted, amended by ADR-0395 | 2026-12-22 |
| [ADR-0386](0386-skinned-meshes-dissolve-with-a-glowing-edge.md) | Skinned meshes dissolve with a glowing edge | Accepted | 2026-12-22 |
| [ADR-0387](0387-a-camera-shot-point-may-orbit-the-other-point.md) | A camera shot point may orbit the other point | Accepted | 2026-12-22 |
| [ADR-0388](0388-catalogue-typed-game-data-with-explicit-schemas.md) | Catalogue typed game data with explicit schemas | Accepted | 2026-12-23 |
| [ADR-0389](0389-documentation-categories-verification-line-and-coverage-tracker.md) | Documentation categories, verification line and coverage tracker (amends ADR-0173) | Accepted | 2026-12-22 |
| [ADR-0390](0390-gpu-test-host-owns-no-leaking-window.md) | The GPU test host leaks no USER object and creates no window at discovery | Accepted | 2026-12-23 |
| [ADR-0391](0391-a-views-screen-space-layers-are-drawn-in-an-explicit-order.md) | A view's screen-space layers are drawn in an explicit order | Accepted | 2026-12-23 |
| [ADR-0392](0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md) | Cutscene durations are seconds, and version 1 cutscene files are upgraded on load | Accepted | 2026-12-23 |
| [ADR-0393](0393-camera-track-keys-are-seconds.md) | Camera track keys are seconds | Accepted | 2026-12-23 |
| [ADR-0394](0394-scenery-may-give-way-to-the-camera.md) | Scenery may give way to the camera | Accepted | 2026-12-23 |
| [ADR-0395](0395-declared-attach-points-are-not-skeleton-bones.md) | Declared attach points are not skeleton bones | Accepted | 2026-12-23 |
| [ADR-0396](0396-effect-anchor-axes-and-mesh-position-tracks.md) | Effect anchors choose the source of their axes, and effect meshes take a position track | Accepted | 2026-12-22 |
| [ADR-0397](0397-hdr-colours-for-effect-meshes-and-particles.md) | HDR colours for effect meshes and particles | Accepted, amended by ADR-0409 | 2026-12-22 |
| [ADR-0398](0398-viewport-component-handles.md) | Component handles in the world viewport: contract in the editor services, one history entry per gesture, only the release commits, shared asset written with the project | Accepted | 2026-12-23 |
| [ADR-0399](0399-a-game-instance-lives-across-worlds.md) | A game instance lives across worlds, and a host may own the window | Accepted | 2026-12-24 |
| [ADR-0400](0400-play-the-open-world-or-the-full-game.md) | Play runs the open world or the full game, in the viewport | Accepted | 2026-12-24 |
| [ADR-0401](0401-a-cutscene-can-move-an-entity-along-a-timed-path.md) | A cutscene can move an entity along a timed path | Accepted | 2026-12-23 |
| [ADR-0402](0402-a-bone-attachment-can-take-its-rotation-and-scale-in-world-space.md) | A bone attachment can take its rotation and scale in world space | Accepted, amended by ADR-0547 | 2026-12-23 |
| [ADR-0403](0403-get-yaw-pitch-roll-is-the-inverse-of-create-from-yaw-pitch-roll.md) | GetYawPitchRoll is the inverse of Quaternion.CreateFromYawPitchRoll | Accepted | 2026-12-23 |
| [ADR-0404](0404-a-spline-is-control-points-with-free-data-in-an-exact-file.md) | A spline is raw control points with free data, saved in a file that keeps every bit | Accepted | 2026-12-23 |
| [ADR-0405](0405-spline-changes-have-a-revision-and-an-edit-session.md) | Spline changes are read through a revision and an edit session, and components share the asset | Accepted | 2026-12-23 |
| [ADR-0406](0406-project-plugins-share-one-load-context.md) | A project lists its plugins, and they share one load context | Accepted | 2026-12-23 |
| [ADR-0407](0407-editor-plugins-use-a-separate-contract.md) | Editor plugins use a separate contract, and the host removes what they add | Accepted | 2026-12-23 |
| [ADR-0408](0408-mesh-particles-rotate-on-three-axes.md) | Mesh particles rotate on three axes | Accepted | 2026-12-24 |
| [ADR-0409](0409-particle-ribbons-and-stretched-billboards.md) | Particle ribbons and stretched billboards | Accepted | 2026-12-24 |
| [ADR-0410](0410-effect-meshes-play-morph-targets-read-from-gltf.md) | Effect meshes play morph targets read from glTF | Accepted | 2026-12-24 |
| [ADR-0411](0411-effect-elements-travel-between-two-anchors.md) | Effect elements travel between two anchors | Accepted | 2026-12-24 |
| [ADR-0412](0412-effect-elements-face-the-camera-or-sit-in-its-frame.md) | Effect elements face the camera or sit in its frame | Accepted | 2026-12-24 |
| [ADR-0413](0413-a-bone-attachment-follows-the-drawn-pose-of-its-mesh.md) | A bone attachment follows the drawn pose of its mesh | Accepted | 2026-12-23 |
| [ADR-0414](0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md) | Effect meshes animate their texture coordinates and take a run-time texture | Accepted, amended by ADR-0568 | 2026-12-24 |
| [ADR-0415](0415-effect-meshes-draw-in-the-background-layer.md) | Effect meshes draw in the background layer | Accepted | 2026-12-24 |
| [ADR-0416](0416-visual-effect-beam-element.md) | Visual effect beam element | Accepted | 2026-12-24 |
| [ADR-0417](0417-camera-shakes-offset-the-view.md) | Camera shakes offset the view, not the camera | Accepted | 2026-12-24 |
| [ADR-0418](0418-smoothed-trails.md) | Smoothed trails | Accepted | 2026-12-24 |
| [ADR-0419](0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md) | Cutscenes hold named sounds, and resident sounds loop a region | Accepted | 2026-12-24 |
| [ADR-0420](0420-a-screen-written-in-code-can-act-on-the-ui-cancel-action.md) | A screen written in code can act on the UI cancel action | Accepted | 2026-12-23 |
| [ADR-0421](0421-the-dialogue-box-reveals-its-line-in-characters-per-second.md) | The dialogue box reveals its line in characters per second | Accepted | 2026-12-23 |
| [ADR-0422](0422-a-world-point-is-projected-onto-the-desktop-of-its-view.md) | A world point is projected onto the desktop of its view | Accepted | 2026-12-23 |
| [ADR-0423](0423-the-dialogue-box-can-follow-a-world-point-with-a-tail.md) | The dialogue box can follow a world point, with a tail | Accepted | 2026-12-23 |
| [ADR-0424](0424-the-dialogue-box-opens-and-closes-with-an-animation-in-seconds.md) | The dialogue box opens and closes with an animation in seconds | Accepted | 2026-12-23 |
| [ADR-0425](0425-skinned-mesh-texture-flipbook-data-format.md) | Skinned mesh texture flipbook data format | Accepted | 2026-12-23 |
| [ADR-0426](0426-a-bone-attachment-component-follows-a-bone-of-its-skinned-mesh.md) | A bone attachment component follows a bone of its skinned mesh | Accepted, amended by ADR-0413 | 2026-12-23 |
| [ADR-0427](0427-a-child-entity-can-follow-a-bone-attachment-of-its-parent.md) | A child entity can follow a bone attachment of its parent | Accepted, amended by ADR-0413 | 2026-12-23 |
| [ADR-0428](0428-the-world-orientation-of-a-scene-component-is-the-rotation-of-its-world-matrix.md) | The world orientation of a scene component is the rotation of its world matrix | Accepted | 2026-12-23 |
| [ADR-0429](0429-shadow-casters-are-queried-with-the-light-volume-and-kept-out-of-the-colour-passes.md) | Shadow casters are queried with the light volume and kept out of the colour passes | Accepted | 2026-12-23 |
| [ADR-0431](0431-dynamic-body-driven-in-world-coordinates.md) | A dynamic body of a child entity is driven in world coordinates | Accepted | 2026-12-24 |
| [ADR-0432](0432-world-pose-follows-the-matrices.md) | World pose follows the matrices | Accepted, amended by ADR-0547 | 2026-12-24 |
| [ADR-0433](0433-gizmo-drags-stay-in-proportion-at-grazing-angles.md) | Gizmo drags stay in proportion at grazing angles | Accepted | 2026-12-24 |
| [ADR-0434](0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md) | Screen fades step on a game-driven clock, and screen veils are independent | Accepted | 2026-12-24 |
| [ADR-0435](0435-screen-elements-are-attached-to-the-world.md) | Screen elements are attached to the world | Accepted | 2026-12-23 |
| [ADR-0436](0436-render-groups-carry-a-tint.md) | Render groups carry a tint | Accepted | 2026-12-24 |
| [ADR-0437](0437-cutscenes-animate-entity-transforms-from-keyed-tracks.md) | Cutscenes animate entity transforms from keyed tracks | Accepted | 2026-12-24 |
| [ADR-0438](0438-particles-blend-subtractively.md) | Particles blend subtractively | Accepted | 2026-12-24 |
| [ADR-0439](0439-particle-forces.md) | Particle forces | Accepted | 2026-12-24 |
| [ADR-0440](0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md) | Tile map images and bodies follow mirrors, flips and depth scale | Accepted | 2026-12-24 |
| [ADR-0441](0441-gizmo-drags-are-cancellable-edits.md) | Gizmo drags are cancellable edits | Accepted | 2026-12-24 |
| [ADR-0442](0442-the-editor-preview-tells-descendants-that-a-parent-moved.md) | The editor preview tells descendants that a parent moved | Accepted | 2026-12-24 |
| [ADR-0443](0443-a-rectangle-collision-volume-turns-around-its-centre.md) | A rectangle collision volume turns around its centre | Accepted | 2026-12-24 |
| [ADR-0444](0444-an-animation-event-can-play-a-sound.md) | An animation event can play a sound | Accepted | 2026-12-23 |
| [ADR-0445](0445-a-model-asset-adds-events-to-the-clips-it-shows.md) | A model asset adds events to the clips it shows | Accepted, amended by ADR-0492 | 2026-12-23 |
| [ADR-0446](0446-the-dialogue-box-continues-on-the-ui-submit-action.md) | The dialogue box continues on the UI submit action | Accepted | 2026-12-23 |
| [ADR-0447](0447-every-screen-can-follow-the-design-scale-of-its-view.md) | Every screen can follow the design scale of its view | Accepted | 2026-12-23 |
| [ADR-0448](0448-engine-specs-never-name-a-consuming-project.md) | Engine specs never name a consuming project or its game | Accepted | 2026-12-23 |
| [ADR-0449](0449-any-screen-can-suspend-the-navigation-and-choose-its-directions.md) | Any screen can suspend the navigation and choose its directions | Accepted | 2026-12-23 |
| [ADR-0450](0450-a-skinned-mesh-texture-region-shows-flipbook-frames-by-uv-redirection.md) | A skinned mesh texture region shows flipbook frames by UV redirection | Accepted | 2026-12-23 |
| [ADR-0451](0451-texture-flipbooks-advance-in-seconds-with-a-per-component-random-hold.md) | Texture flipbooks advance in seconds with a per-component random hold | Accepted | 2026-12-23 |
| [ADR-0452](0452-a-static-sprite-can-face-the-camera-of-each-view.md) | A static sprite can face the camera of each view | Accepted | 2026-12-23 |
| [ADR-0453](0453-a-screen-leaving-the-stack-during-its-update-skips-no-other-screen.md) | A screen leaving the stack during its update skips no other screen | Accepted | 2026-12-23 |
| [ADR-0454](0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md) | A game played in the editor leaves the real saves and the audio mute alone | Accepted | 2026-12-24 |
| [ADR-0455](0455-an-upright-free-quad-shows-the-texel-of-each-psx-pixel-and-never-leaves-its-window.md) | An upright free quad shows the texel of each PSX pixel, and no quad leaves its window | Accepted | 2026-12-24 |
| [ADR-0456](0456-a-screen-transition-is-data-drawn-over-the-kept-image-and-the-game-owns-its-clock.md) | A screen transition is data drawn over the kept image, and the game owns its clock | Accepted | 2026-12-24 |
| [ADR-0457](0457-mirrored-sprites-are-drawn-two-sided.md) | A mirrored sprite is drawn two sided, and a sprite of no size has no body | Accepted | 2026-12-24 |
| [ADR-0458](0458-bodies-and-images-under-a-mirror-or-no-size.md) | Bodies and images follow a mirror, and no body is built at no size | Accepted | 2026-12-24 |
| [ADR-0459](0459-an-effect-anchor-reads-the-place-its-target-is-drawn-at.md) | An effect anchor reads the place its target is drawn at | Accepted | 2026-12-24 |
| [ADR-0460](0460-a-particle-is-born-with-its-curves.md) | A particle is born with its curves | Accepted | 2026-12-25 |
| [ADR-0461](0461-a-mirroring-parent-mirrors-collision-fixtures.md) | A mirroring parent mirrors the fixtures of a collision component | Accepted | 2026-12-25 |
| [ADR-0462](0462-the-mask-of-a-flipbook-region-follows-the-frame-when-it-is-in-the-same-texture.md) | The mask of a flipbook region follows the frame when it is in the same texture | Accepted | 2026-12-25 |
| [ADR-0463](0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md) | A cutscene hides a render group, and what it shows or hides is drawn with its step | Accepted | 2026-12-25 |
| [ADR-0465](0465-remove-the-ai-code-nobody-calls.md) | Remove the AI code nobody calls | Accepted | 2026-12-25 |
| [ADR-0480](0480-an-automation-run-exits-with-one-as-soon-as-a-requested-step-is-not-done.md) | An automation run exits with 1 as soon as a requested step is not done | Accepted | 2026-12-25 |
| [ADR-0485](0485-debug-tool-registry-per-game.md) | One debug tool registry per game, general commands, removal at compile time | Accepted | 2026-12-25 |
| [ADR-0486](0486-simulation-clock-apart-from-time-scale.md) | A simulation clock apart from TimeScale pauses, steps and slows a game | Accepted | 2026-12-25 |
| [ADR-0490](0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md) | A debug camera changes the viewpoint of the drawn picture only | Accepted | 2026-12-25 |
| [ADR-0491](0491-navigation-and-steering-components-save-their-settings.md) | Navigation and steering components save their settings | Accepted | 2026-12-25 |
| [ADR-0492](0492-each-model-has-its-own-skeleton-and-clips.md) | Each model has its own skeleton and clips | Accepted | 2026-12-25 |
| [ADR-0493](0493-window-without-focus-gets-no-mouse.md) | A window without the focus gets no mouse input | Accepted | 2026-12-25 |
| [ADR-0495](0495-a-root-motion-delta-is-given-in-the-frame-of-the-character.md) | A root motion delta is given in the frame of the character | Accepted (path over a loop and a transition superseded in part by ADR-0579) | 2026-12-25 |
| [ADR-0498](0498-remove-the-unused-draw-directly.md) | Remove the unused DrawDirectly of the sprite renderer | Accepted | 2026-12-25 |
| [ADR-0499](0499-a-dynamic-body-pose-is-written-again-after-the-step.md) | The pose of a dynamic body is written again after the physics step | Accepted | 2026-12-25 |
| [ADR-0500](0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md) | A bad value in a data file is named, and refused only when the object has no meaning without it | Accepted | 2026-12-25 |
| [ADR-0501](0501-the-world-delivers-the-delayed-messages-of-its-bus.md) | The world delivers the delayed messages of its bus | Accepted | 2026-12-25 |
| [ADR-0502](0502-the-unused-back-buffer-presenter-is-removed.md) | The unused back buffer presenter is removed | Accepted | 2026-12-25 |
| [ADR-0503](0503-a-draw-error-stops-play-and-is-logged-once-elsewhere.md) | A draw error stops a play session and is logged once elsewhere | Accepted | 2026-12-25 |
| [ADR-0504](0504-one-remote-server-shared-by-the-editor-and-a-game.md) | One remote server shared by the editor and a running game | Accepted | 2026-12-25 |
| [ADR-0505](0505-a-logged-error-pauses-the-game-at-the-next-frame.md) | A logged error pauses the game at the start of the next frame | Accepted | 2026-12-25 |
| [ADR-0506](0506-frame-steps-removed-at-compile-time.md) | The steps of a frame are marked by calls removed at compile time, recorded per game | Accepted | 2026-12-25 |
| [ADR-0507](0507-gpu-time-is-measured-with-opengl-timestamp-queries.md) | The GPU time of a render pass is measured with OpenGL timestamp queries | Accepted | 2026-12-25 |
| [ADR-0508](0508-the-debug-render-state-applies-after-the-environment-resolution.md) | The debug render state of a view applies after the environment resolution | Accepted | 2026-12-25 |
| [ADR-0509](0509-debug-views-draw-with-a-replacement-shader.md) | Debug views draw with a replacement shader | Accepted | 2026-12-25 |
| [ADR-0510](0510-debug-draw-is-a-public-api-that-does-nothing-without-the-tools.md) | Debug draw is a public API that does nothing without the tools | Accepted | 2026-12-25 |
| [ADR-0511](0511-one-rule-for-the-properties-that-can-be-inspected.md) | One rule for the properties that can be inspected | Accepted | 2026-12-25 |
| [ADR-0512](0512-a-recompiled-project-effect-is-drawn-without-a-restart.md) | A recompiled project effect is drawn without a restart | Accepted | 2026-12-25 |
| [ADR-0513](0513-an-imported-model-remembers-its-source-in-two-files.md) | An imported model remembers its source in two files | Accepted | 2026-12-25 |
| [ADR-0514](0514-a-reimport-follows-the-source-and-keeps-what-the-author-changed.md) | A model reimport follows the source and keeps what the author changed | Accepted | 2026-12-25 |
| [ADR-0515](0515-a-model-is-reloaded-in-place-by-evicting-its-cached-instances.md) | A model is reloaded in place by evicting its cached instances | Accepted | 2026-12-25 |
| [ADR-0516](0516-a-script-that-fails-to-draw-is-put-aside-while-the-world-is-edited.md) | A script that fails to draw is put aside while the world is edited | Accepted | 2026-12-25 |
| [ADR-0517](0517-a-gltf-that-cites-other-files-gives-a-rig-one-packed-glb.md) | A glTF that cites other files gives a rigged model one packed .glb | Accepted | 2026-12-25 |
| [ADR-0518](0518-the-seen-side-of-a-double-sided-skinned-face-comes-from-geometry.md) | The seen side of a double-sided skinned face comes from its geometry | Accepted | 2026-12-25 |
| [ADR-0519](0519-the-unused-instanced-rendering-is-removed.md) | The unused instanced rendering is removed | Accepted | 2026-12-25 |
| [ADR-0520](0520-the-unused-dynamic-script-compiler-is-removed.md) | The unused dynamic script compiler is removed | Accepted | 2026-12-25 |
| [ADR-0521](0521-the-comparison-of-two-periods-gives-no-verdict.md) | The comparison of two measured periods gives no verdict | Accepted | 2026-12-25 |
| [ADR-0522](0522-the-embedded-shader-compiler-is-mgfxc-3-8-5-1.md) | The embedded shader compiler is mgfxc 3.8.5.1, the version of MonoGame | Accepted | 2026-12-25 |
| [ADR-0523](0523-a-refused-history-step-stays-in-the-history.md) | A refused history step stays in the history | Accepted | 2026-12-26 |
| [ADR-0524](0524-the-file-keeps-what-the-author-chose.md) | The world file keeps what the author chose | Accepted | 2026-12-26 |
| [ADR-0525](0525-the-copies-of-a-reimport-live-as-long-as-the-history.md) | The copies of a reimport live as long as the history | Accepted | 2026-12-26 |
| [ADR-0526](0526-an-import-keeps-the-files-that-can-be-imported.md) | An import of several files keeps those that can be imported | Accepted | 2026-12-26 |
| [ADR-0527](0527-the-runtime-loads-and-the-editor-saves.md) | The runtime loads project data and the editor saves it | Accepted | 2026-12-26 |
| [ADR-0528](0528-a-project-file-is-written-beside-the-old-one.md) | A project file is written beside the old one, then exchanged with it | Accepted | 2026-12-26 |
| [ADR-0529](0529-old-keys-of-the-project-files.md) | What the editor does with old or redundant keys of the project files | Accepted | 2026-12-26 |
| [ADR-0530](0530-the-documentation-check-is-a-python-script.md) | The documentation check is a Python script | Accepted | 2026-12-26 |
| [ADR-0531](0531-the-edited-world-moves-no-character.md) | The edited world moves no character | Accepted | 2026-12-26 |
| [ADR-0532](0532-an-import-never-rewrites-a-texture.md) | An import never rewrites a .texture that is there | Accepted | 2026-12-26 |
| [ADR-0533](0533-a-model-chosen-in-a-world-is-loaded-at-once.md) | A mesh or model asset chosen on a component in a world is loaded at once | Accepted | 2026-12-26 |
| [ADR-0534](0534-every-collision-shape-is-saved-or-refused.md) | A collision shape is saved with its data, or the save is refused | Accepted | 2026-12-26 |
| [ADR-0535](0535-a-text-that-looks-like-a-date-is-read-as-a-text.md) | A text that looks like a date is read as a text | Accepted | 2026-12-26 |
| [ADR-0536](0536-an-asset-that-left-the-project-is-not-saved.md) | An asset that left the project is not saved, and does not fail the save | Accepted | 2026-12-26 |
| [ADR-0537](0537-every-editor-dialog-goes-through-editor-dialog.md) | Every editor dialog goes through EditorDialog | Accepted | 2026-12-26 |
| [ADR-0538](0538-a-sub-mesh-sets-the-material-its-model-keeps.md) | A sub-mesh sets the material its model keeps | Accepted | 2026-12-26 |
| [ADR-0539](0539-a-material-dropped-in-a-viewport-goes-to-the-aimed-part.md) | A material or a texture dropped in a viewport goes to the model part under the pointer | Accepted | 2026-12-26 |
| [ADR-0540](0540-the-playstation-spu-leaves-the-engine.md) | The PlayStation SPU leaves the engine | Accepted | 2026-12-26 |
| [ADR-0541](0541-material-overrides-find-their-part-by-name-before-number.md) | Material overrides find their part by name before number | Accepted | 2026-12-26 |
| [ADR-0542](0542-cutscene-delays-are-written-with-at.md) | Cutscene delays are written with At, and Wait only holds an end | Accepted | 2026-12-26 |
| [ADR-0543](0543-a-script-keeps-the-saved-state-it-does-not-write.md) | A script keeps the saved state it does not write | Accepted | 2026-12-26 |
| [ADR-0544](0544-cutscenes-draw-branches-and-delays-from-the-seed-of-the-play.md) | Cutscenes draw branches and delays from the seed of the play | Accepted | 2026-12-26 |
| [ADR-0545](0545-an-animation-event-sound-can-depend-on-the-surface-under-the-entity.md) | An animation event sound can depend on the surface under the entity | Accepted | 2026-12-23 |
| [ADR-0546](0546-the-surface-under-an-entity-is-the-surface-tag-of-its-ground.md) | The surface under an entity is the surface tag of its ground | Accepted | 2026-12-23 |
| [ADR-0547](0547-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md) | Position and scale under a bone attachment follow its world matrix | Accepted | 2026-12-26 |
| [ADR-0548](0548-a-directional-force-pushes-particles-the-same-way-at-any-step-rate.md) | A directional force pushes particles, with the same result at any step rate | Accepted | 2026-12-25 |
| [ADR-0549](0549-streamed-ogg-music-is-decoded-by-vorbispizza.md) | Streamed Ogg music is decoded by VorbisPizza | Accepted | 2026-12-26 |
| [ADR-0550](0550-one-playback-bar-and-one-set-of-keys-for-every-timeline.md) | One playback bar and one set of keys for every timeline | Accepted | 2026-12-26 |
| [ADR-0551](0551-a-document-shows-its-timeline-and-leaves-a-detached-one-alone.md) | A document shows its timeline when it opens, and a detached timeline stays where the user put it | Accepted | 2026-12-26 |
| [ADR-0552](0552-a-preview-document-does-not-repeat-what-its-playback-bar-shows.md) | A preview document does not repeat what its playback bar shows | Accepted | 2026-12-27 |
| [ADR-0557](0557-the-events-of-a-skeletal-clip-are-edited-in-its-timeline.md) | The events of a skeletal clip are edited in its timeline, and only they are saved | Accepted | 2026-12-31 |
| [ADR-0558](0558-the-clip-preview-settings-are-view-settings-above-the-viewport.md) | The clip preview settings are view settings above the viewport | Accepted | 2026-12-31 |
| [ADR-0568](0568-an-effect-captures-the-scene-and-the-view-as-named-images.md) | An effect captures the scene and the view as named images | Accepted | 2026-12-24 |
| [ADR-0569](0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md) | Dialogue boxes can be placed, live together and show live values | Accepted | 2026-12-27 |
| [ADR-0570](0570-opaque-sprites-are-drawn-before-translucent-meshes.md) | Opaque sprites are drawn before translucent meshes | Accepted | 2026-12-29 |
| [ADR-0571](0571-blended-sprites-and-translucent-meshes-share-one-order.md) | Blended sprites and translucent meshes share one order | Accepted, amended by ADR-0590 | 2026-12-31 |
| [ADR-0572](0572-an-entity-is-reindexed-when-its-bounds-change-whatever-its-policy.md) | An entity is re-indexed when its bounds change, whatever its spatial policy | Accepted | 2026-12-31 |
| [ADR-0573](0573-an-entity-without-finite-bounds-is-kept-out-of-the-index-and-drawn-in-every-view.md) | An entity without finite bounds is kept out of the spatial index and drawn in every view | Accepted | 2026-12-31 |
| [ADR-0574](0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md) | The world sorts its entities in a flat array tested with SIMD | Accepted | 2026-12-31 |
| [ADR-0575](0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md) | A root entity is drawn when the bounds of its child entities are in view | Accepted | 2026-12-31 |
| [ADR-0579](0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md) | Root motion goes on across the loop, and a layer raises the events of its clip | Accepted | 2026-12-31 |
| [ADR-0580](0580-a-pingpong-2d-animation-goes-forth-and-back.md) | A PingPong 2D animation goes forth and back, without end | Accepted | 2027-01-01 |
| [ADR-0581](0581-the-backdrop-layers-and-effect-quads-are-submitted-at-draw.md) | The backdrop layers and the effect quads are submitted once per drawn frame | Accepted | 2026-12-31 |
| [ADR-0576](0576-the-open-documents-survive-the-layout.md) | The open documents survive the layout | Accepted | 2026-12-31 |
| [ADR-0577](0577-a-copied-asset-gets-its-own-id.md) | A copied asset gets its own id | Accepted | 2026-12-31 |
| [ADR-0578](0578-what-the-editor-keeps-of-its-script-builds.md) | What the editor keeps of its script builds, and how it knows they are current | Accepted | 2026-12-31 |
| [ADR-0582](0582-root-motion-stays-on-the-walk-mesh-and-a-dash-is-refused-there.md) | Root motion stays on the walk mesh, and a dash is refused there | Accepted | 2026-12-31 |
| [ADR-0583](0583-a-disabled-entity-is-saved-as-disabled.md) | A disabled entity is saved as disabled | Accepted | 2026-12-31 |
| [ADR-0584](0584-the-effect-decides-its-loop-and-emitter-flags-take-effect.md) | The effect decides its loop, and a disabled or always visible emitter is honoured | Accepted | 2026-12-31 |
| [ADR-0585](0585-bodies-follow-changes-made-in-play.md) | Physics bodies follow the changes made in play | Accepted | 2026-12-31 |
| [ADR-0586](0586-a-stopped-coroutine-releases-at-once.md) | A stopped coroutine releases what it holds at once | Accepted | 2026-12-31 |
| [ADR-0587](0587-physics-catches-up-to-four-steps-in-a-slow-frame.md) | Physics catches up to four steps in a slow frame | Accepted | 2026-12-31 |
| [ADR-0588](0588-a-jump-has-a-duration-in-seconds.md) | A jump has a duration in seconds | Accepted | 2026-12-31 |
| [ADR-0589](0589-sixty-updates-per-second-is-the-reference-of-per-update-settings.md) | Sixty updates per second is the reference of the settings that were per update | Accepted | 2026-12-31 |
| [ADR-0590](0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md) | A particle effect is sorted as one object among the translucent ones | Accepted | 2026-12-31 |
| [ADR-0616](0616-screen-effects-are-not-an-entity-component.md) | The screen effects are not an entity component | Accepted | 2027-01-01 |
| [ADR-0617](0617-an-event-at-time-zero-fires.md) | An animation event at 0 s fires | Accepted | 2027-01-01 |
| [ADR-0618](0618-the-sway-of-a-looping-clip-follows-the-blend-weight.md) | The sway of a looping clip follows the blend weight | Accepted | 2027-01-01 |
| [ADR-0591](0591-the-viewport-reads-the-world-at-the-click.md) | The viewport reads the objects a click can take in the world, at the click | Accepted | 2026-12-31 |
| [ADR-0592](0592-a-viewport-click-selects-what-is-drawn-under-the-pointer.md) | A viewport click selects what is drawn under the pointer | Accepted | 2026-12-31 |
| [ADR-0593](0593-a-disabled-character-pauses-its-orders-and-the-last-order-gives-the-mode-back.md) | A disabled character pauses its orders, and the last order gives the mode back | Accepted | 2026-12-31 |
| [ADR-0594](0594-the-locomotion-animation-data-is-built-from-the-controller-only.md) | The locomotion animation data is built from the controller only | Accepted | 2026-12-31 |
| [ADR-0595](0595-the-world-hierarchy-compares-state-and-changes-only-the-rows-of-entered-and-left-entities.md) | The world hierarchy changes only the rows of the entities that entered or left | Accepted | 2026-12-31 |
| [ADR-0596](0596-a-gizmo-gesture-is-computed-from-the-press.md) | A gizmo gesture is computed from the press | Accepted | 2026-12-31 |
| [ADR-0597](0597-the-gizmo-handles-have-one-description-in-pixels.md) | The gizmo handles have one description, in pixels | Accepted | 2026-12-31 |
| [ADR-0598](0598-the-gizmo-is-part-of-the-editor-project.md) | The gizmo is part of the editor project | Accepted | 2027-01-01 |
| [ADR-0599](0599-the-gizmo-settings-live-in-the-preferences-and-the-toolbar.md) | The gizmo settings live in the preferences and the toolbar | Accepted | 2027-01-01 |
| [ADR-0600](0600-ship-liberation-sans-and-the-license-of-every-shipped-font.md) | Ship Liberation Sans, and the license text of every shipped font | Accepted | 2026-12-31 |
| [ADR-0601](0601-the-launcher-takes-the-project-beside-it-and-logs-in-the-users-folder.md) | The launcher takes the project beside it and logs in the user's folder | Accepted | 2026-12-31 |
| [ADR-0602](0602-a-published-game-is-a-folder-assembled-from-its-project.md) | A published game is a folder assembled from its project | Accepted | 2026-12-31 |
| [ADR-0603](0603-the-asset-dependencies-are-found-by-searching-the-texts-of-the-project.md) | The asset dependencies are found by searching the texts of the project | Accepted | 2027-01-01 |
| [ADR-0604](0604-the-remote-control-replays-input-inside-the-editor-window.md) | The remote control replays mouse and keyboard input inside the editor window | Accepted | 2027-01-01 |
| [ADR-0605](0605-undoing-a-deletion-gives-the-entity-its-place-back.md) | Undoing a deletion gives the entity its place back | Accepted | 2027-01-01 |
| [ADR-0606](0606-an-asset-dropped-in-the-view-goes-under-the-pointer.md) | An asset dropped in the view goes under the pointer | Accepted, amended by ADR-0614 | 2027-01-01 |
| [ADR-0607](0607-a-skinned-mesh-honours-the-unlit-material-of-its-file.md) | A skinned mesh honours the unlit material of its file | Accepted | 2027-01-01 |
| [ADR-0608](0608-lighting-layers-choose-the-lights-of-a-model-and-a-model-can-replace-the-ambient.md) | Lighting layers choose the lights of a model, and a model can replace the ambient | Accepted | 2027-01-01 |
| [ADR-0609](0609-a-component-follows-an-entity-by-shifting-the-picture.md) | A component follows an entity by shifting the picture of a fixed camera | Accepted | 2027-01-01 |
| [ADR-0610](0610-the-obsolete-members-are-removed.md) | The obsolete members are removed, not kept behind [Obsolete] | Accepted | 2027-01-01 |
| [ADR-0612](0612-a-parallax-layer-component-moves-the-sprite-of-its-entity-for-each-view.md) | A parallax layer component moves the sprite of its entity for each view | Accepted | 2027-01-01 |
| [ADR-0613](0613-dialogue-answers-take-their-look-from-the-box-markup-and-tell-when-the-mark-moves.md) | Dialogue answers take their look from the box markup, and the box tells when the mark moves | Accepted | 2027-01-01 |
| [ADR-0614](0614-what-is-dropped-in-the-view-stands-on-the-surface.md) | What is dropped in the view stands on the surface, by its bounds | Accepted | 2027-01-01 |
| [ADR-0615](0615-the-engine-has-its-own-icon.md) | The engine has its own icon, built from one SVG | Accepted | 2027-01-01 |
| [ADR-0620](0620-the-editor-builds-scripts-in-the-background.md) | The editor builds the scripts in the background | Accepted | 2027-01-01 |
| [ADR-0623](0623-a-remote-command-refuses-the-arguments-it-does-not-declare.md) | A remote command refuses the arguments it does not declare | Accepted | 2027-01-01 |
| [ADR-0624](0624-a-remote-command-is-not-run-after-its-client-gave-up.md) | A remote command is not run after its client gave up, and the MCP server keeps its editor | Accepted | 2027-01-01 |
| [ADR-0625](0625-an-unknown-value-of-a-list-and-a-non-public-serialized-property-are-refused.md) | An unknown value of a list and a non-public serialized property are refused | Accepted | 2027-01-01 |
| [ADR-0627](0627-a-file-changed-elsewhere-is-read-again-or-asked-about.md) | An open file changed by another program is read again, or asked about before it is overwritten | Accepted | 2027-01-01 |
| [ADR-0630](0630-idle-render-targets-and-old-generated-skies-are-freed.md) | Free the idle render targets and the old generated skies | Accepted | 2027-01-01 |
| [ADR-0633](0633-the-asset-catalog-is-written-by-name.md) | The asset catalog is written sorted by name | Accepted | 2027-01-01 |
| [ADR-0634](0634-sounds-a-whole-world-did-not-use-are-freed.md) | Sounds a whole world did not use are freed at the next world change | Accepted | 2027-01-01 |
| [ADR-0636](0636-starting-a-process-is-bounded.md) | Starting a process is bounded, in a project of its own | Accepted | 2027-01-01 |
| [ADR-0637](0637-a-freed-static-model-releases-its-gpu-buffers.md) | A freed static model releases its GPU buffers | Accepted | 2027-01-01 |
| [ADR-0638](0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md) | Cutscene paths are edited in the preview and can be smooth | Accepted | 2027-01-01 |
| [ADR-0639](0639-the-engine-draws-its-ui-with-the-drawing-code-of-mgui.md) | The engine draws its UI with the drawing code of MGUI | Accepted | 2027-01-01 |
| [ADR-0648](0648-a-texture-flipbook-can-hold-a-named-image.md) | A texture flipbook can hold a named image | Accepted | 2027-01-01 |
| [ADR-0649](0649-texture-flipbooks-can-be-shared-by-an-asset.md) | Texture flipbooks can be shared by an asset | Accepted | 2027-01-01 |
| [ADR-0656](0656-a-particle-emitter-is-a-stack-of-modules.md) | A particle emitter is a stack of modules | Proposed | 2027-01-01 |
| [ADR-0657](0657-a-particle-effect-declares-typed-parameters.md) | A particle effect declares typed parameters | Proposed | 2027-01-01 |
| [ADR-0658](0658-a-project-file-can-define-a-material-type.md) | A project file can define a material type | Accepted | 2027-01-01 |
| [ADR-0659](0659-a-material-graph-fills-an-engine-template.md) | A material graph fills an engine template | Accepted | 2027-01-01 |

Renumbering of 2026-12-31: the hierarchy rows record was numbered ADR-0590 until origin/main, which had published the particle effect decision under that number, was merged. It is now ADR-0595.

Renumbering of 2026-11-20: the two local camera records were numbered ADR-0144 and ADR-0145 until origin/main, which had published other decisions under those numbers, was merged. A camera record still written on an unmerged branch follows the same shift of three (0146 becomes 0149, 0147 becomes 0150).

Renumbering of 2026-11-22: the three render fidelity records (lit-pbr ambient colour, perspective shadow, colour settings of the image) were numbered ADR-0146, ADR-0147 and ADR-0148 until origin/main, which had published other decisions under those numbers, was merged; they are ADR-0154, ADR-0155 and ADR-0156.

Renumbering of 2026-11-30: the thirteen component life cycle records were numbered ADR-0157 to ADR-0169 until origin/main, which had published other decisions under those numbers, was merged; they were ADR-0173 to ADR-0185, in the same order (0157 became 0173, 0169 became 0185).

Renumbering of 2026-12-02: origin/main `8aba75973` published back-filled decisions under ADR-0173 to ADR-0247; the component life cycle records ADR-0173 to ADR-0185 and the lens flare records ADR-0186 and ADR-0187 became ADR-0248 to ADR-0262, in the same order (each number plus 75).
Renumbering of 2026-12-04: the eighteen local records ADR-0160 to ADR-0177 (reverb gain, video sound, video background, camera track, walk mesh, editor viewport, screen preview and fill view, cutscene timeline) were renumbered ADR-0263 to ADR-0280, in the same order (each number plus 103), before origin/main, which had published other decisions under ADR-0160 to ADR-0262, was merged.
Renumbering of 2026-12-09: origin/main published other decisions under ADR-0284 to ADR-0287 (screen overlay picture, ground regions, interaction target facing); the twelve local records ADR-0284 to ADR-0295 (full-screen pass, glTF preview and unnamed nodes, rigged blend modes, world resume, skinned tints, project effect source, single glTF reader, static model vertex colours) became ADR-0288 to ADR-0299, in the same order (each number plus 4), when origin/main was merged.
Renumbering of 2026-12-12: origin/main published other decisions under ADR-0300 to ADR-0306 (whole-window worlds, screen texel snap, cutscene roles, gestures, game-driven clock, clip start time, parallel steps); the two local records ADR-0300 (viewable assets in the standard viewport) and ADR-0301 (editor inspector on the MGUI inspector control) became ADR-0307 and ADR-0308 when origin/main was merged.

Renumbering of 2026-12-12 (second): origin/main published ADR-0307 and ADR-0308 (viewable assets in the viewport, MGUI inspector control); the local record of the UI layout before draw, numbered ADR-0307 before it was published, became ADR-0309 when origin/main was merged, and its MGUI counterpart became MGUI ADR-0043.

Renumbering of 2026-12-13: the inspector adoption record was numbered ADR-0314 until origin/main, which had published the cutscene role rows under that number, was merged; it is ADR-0315.

Renumbering of 2026-12-13 (second): origin/main published the inspector adoption record under ADR-0315; the two local records ADR-0315 (skinned meshes blend their nearest layer only) and ADR-0316 (a cutscene sound placed on a bone) became ADR-0316 and ADR-0317 when origin/main was merged. A record still written on an unmerged branch under ADR-0317 or a later number follows the same shift of one.

Renumbering of 2026-12-14: the inspector open points record was numbered ADR-0316 until origin/main, which had published the nearest-layer blending of skinned meshes under that number and the bone of a cutscene sound under ADR-0317, was merged; it is ADR-0318.

Renumbering of 2026-12-14 (second): the record of seamless cube map filtering was numbered ADR-0157 until origin/main, which had published the vertex colour of skinned meshes under that number, was merged; it is ADR-0319.

Renumbering of 2026-12-14 (eighth origin/main integration): the record of the interpolated drawing of logic steps was numbered ADR-0318 on the local main, which origin/main had meanwhile given to the inspector open points; it is ADR-0323.

Renumbering of 2026-12-21: the three fog, depth warp and entity shift records were numbered ADR-0288, ADR-0289 and ADR-0290 until origin/main, which had published other decisions under ADR-0288 to ADR-0320, was merged; they are ADR-0321, ADR-0322 and ADR-0323, in the same order.

Renumbering of 2026-12-23 (ninth origin/main integration): origin/main published other decisions under ADR-0319 to ADR-0344; the thirty-eight local records ADR-0319 to ADR-0360 (cutscene entity presence and camera follow, Hermite camera keys, run-time display rate, interpolated drawing, visual effect assets and their editor, game-driven camera tracks and shots, particle features, clip anchors, child entities, background mesh layer, render-time joints and tracks, inspector history, placement cuts, joints in the editor, companion cutscenes, effect anchors, dissolve, orbiting shot points) became ADR-0345 to ADR-0386, in the same order (each number plus 26), before origin/main was merged. The numbers 0330 to 0332 and 0335 were not used locally; every citation written on the local side follows, and the citations of the origin/main records are unchanged. A record still written on an unmerged branch under ADR-0361 or a later number follows the same shift of 26.

Renumbering of 2026-12-23 (second): origin/main then published the screen animations and input commands record under ADR-0345; the thirty-eight local records ADR-0345 to ADR-0386 became ADR-0346 to ADR-0387, in the same order (each number plus 1), before origin/main 2a872be57 was merged. Together with the first renumbering of the day, the local ADR-0319 to ADR-0360 of before the ninth integration are ADR-0346 to ADR-0387 (each number plus 27). A record still written on an unmerged branch under ADR-0361 or a later number follows the same shift of 27.

Renumbering of 2026-12-23 (third): the record of the documentation categories, the verification line and the coverage tracker was numbered ADR-0321 on its branch until origin/main, which had published the fog settings record under that number, was merged; it is ADR-0389.

Renumbering of 2026-12-23 (fourth, tenth origin/main integration): origin/main published other decisions under ADR-0388 to ADR-0390 (typed game data, documentation categories, GPU test host); the two local records ADR-0389 (effect anchor axes and mesh position tracks) and ADR-0390 (HDR colours for effect meshes and particles) became ADR-0396 and ADR-0397 before origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. ADR-0395 keeps its number. The record reserved under ADR-0388 on an unmerged branch (screen fades on the game clock) takes ADR-0398; ADR-0391 to ADR-0394 stay reserved for unmerged branches.

Renumbering of 2026-12-23 (fifth): origin/main published other decisions under ADR-0391 to ADR-0394 (screen-space layers, cutscene seconds, camera track seconds, scenery that gives way to the camera). The four local records of the splines (ADR-0391, ADR-0392) and of the project plugins (ADR-0393, ADR-0394) became ADR-0404 to ADR-0407, in the same order, before origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. ADR-0401 and ADR-0402 are not used.

Renumbering of 2026-12-23 (fourth): origin/main published other decisions under ADR-0345 to ADR-0390; the eleven local records ADR-0345 to ADR-0355 (typed reveal of the dialogue box, projection of a world point onto its view, dialogue box anchored on a world point, dialogue box animations, screen input policy, skinned mesh texture flipbooks and their data format, bone attachments, child entities on a bone attachment, timed cutscene path) became ADR-0391 to ADR-0401, in the same order (each number plus 46), when origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. A record still written on an unmerged branch under ADR-0345 or a later number follows the same shift of 46. In the same merge, the MGUI record of the text block that draws a whole number of characters and a fixed space, cited as MGUI ADR-0047 on the local side, is MGUI ADR-0050.

Renumbering of 2026-12-23 (fifth): origin/main published other decisions under ADR-0395, ADR-0396, ADR-0397 and ADR-0403 (declared attach points, effect anchor axes and mesh position tracks, HDR colours for effect meshes and particles, GetYawPitchRoll as the inverse of CreateFromYawPitchRoll); the four local records ADR-0395 (any screen can suspend the navigation), ADR-0396 (texture region flipbook frames by UV redirection), ADR-0397 (texture flipbooks advance in seconds) and ADR-0403 (a static sprite can face the camera) became ADR-0414, ADR-0415, ADR-0416 and ADR-0417 when origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. The other local records keep their numbers; ADR-0406, ADR-0407 and ADR-0413 stay reserved for unmerged branches.

Renumbering of 2026-12-24: origin/main published other decisions under ADR-0391 to ADR-0394, ADR-0398 to ADR-0400 and ADR-0404 to ADR-0407. The two local notes of 2026-12-23 just above, labelled fourth and fifth like two notes of origin/main, are those of the local side. The nine local records ADR-0391 to ADR-0394 (typed reveal of the dialogue box, projection of a world point onto its view, dialogue box anchored on a world point, dialogue box animations), ADR-0398 to ADR-0400 (skinned mesh texture flipbook data format, bone attachments, child entities on a bone attachment), ADR-0404 (world orientation of a scene component) and ADR-0405 (a screen leaving the stack during its update) became ADR-0421 to ADR-0429, in the same order, when origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. ADR-0413 and ADR-0418 to ADR-0420 stay reserved for unmerged branches; the two records written on an unmerged branch as ADR-0406 and ADR-0407 take ADR-0430 and ADR-0431. In the same merge, the MGUI record of the text block that draws a whole number of characters and a fixed space, MGUI ADR-0050 on the local side, is MGUI ADR-0052.

Renumbering of 2026-12-24 (second): origin/main then published ADR-0429 (shadow casters queried with the light volume). The local record ADR-0429 (a screen leaving the stack during its update skips no other screen) became ADR-0432, the first number that is neither used nor reserved, when origin/main was merged again. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. ADR-0421 to ADR-0428 keep their numbers; ADR-0413, ADR-0418 to ADR-0420, ADR-0430 and ADR-0431 stay reserved for unmerged branches.

Renumbering of 2026-12-24 (eleventh origin/main integration): origin/main published other decisions under ADR-0398 to ADR-0400 (viewport component handles, game instance, play modes) and under ADR-0404 to ADR-0407 (splines, project plugins). The six local records ADR-0398 (screen fades and veils), ADR-0399 (screen elements attached to the world), ADR-0404 (tint of a render group), ADR-0405 (entity transform tracks), ADR-0406 (subtractive particles) and ADR-0407 (particle forces) became ADR-0434 to ADR-0439, in the same order, before origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged. The record of the screen fades, which the fourth paragraph of 2026-12-23 above calls ADR-0398, is therefore ADR-0434. ADR-0430 stays free. ADR-0408 to ADR-0419 keep their numbers.

Renumbering of 2026-12-24 (third, twelfth origin/main integration): origin/main published other decisions under ADR-0408 to ADR-0412, ADR-0414 to ADR-0419 (particle and effect features, camera shakes, smoothed trails, held cutscene sounds) and ADR-0431 to ADR-0442 (child entity bodies, world pose, gizmo drags, screen fades and veils, screen elements attached to the world, render group tints, keyed transform tracks, particle blending and forces, tile map mirrors, editor preview of moved parents). The ten local records ADR-0408 (animation event sound), ADR-0409 (model asset clip events), ADR-0410 (dialogue continue on submit), ADR-0411 (design scale of every screen), ADR-0412 (engine specs never name a consuming project), ADR-0414 (screen navigation policy), ADR-0415 (texture flipbook UV redirection), ADR-0416 (texture flipbooks in seconds), ADR-0417 (static sprite facing the camera) and ADR-0432 (a screen leaving the stack during its update) became ADR-0443 to ADR-0452, in the same order, before origin/main was merged. Every citation written on the local side follows, and the citations of the origin/main records are unchanged; the notes above keep the numbers of their day. ADR-0401, ADR-0402 and ADR-0421 to ADR-0428 keep their numbers. ADR-0413, ADR-0420 and ADR-0430 stay reserved for unmerged branches; ADR-0418, ADR-0419 and ADR-0431, reserved by the previous note, are now records of origin/main.

Renumbering of 2026-12-24 (fourth, thirteenth origin/main integration): origin/main then published ADR-0443 (a rectangle collision volume turns around its centre). The ten local records numbered ADR-0443 to ADR-0452 by the previous note (animation event sound, model asset clip events, dialogue continue on submit, design scale of every screen, engine specs never name a consuming project, screen navigation policy, texture flipbook UV redirection, texture flipbooks in seconds, static sprite facing the camera, a screen leaving the stack during its update) became ADR-0444 to ADR-0453, in the same order, when origin/main was merged again. Every citation written on the local side follows, and the citations of the origin/main record ADR-0443 are unchanged; the notes above keep the numbers of their day.

Renumbering of 2026-12-24 (integration of the three Alundra engine commits `edd6c8cc0`, `1d1885beb`, `87d1869d7`): the upright free quad record and the screen transition record were numbered ADR-0404 and ADR-0405 on their branch; origin/main had published the spline records under those numbers, so they are ADR-0444 and ADR-0445. Their commit messages keep the old numbers.

Renumbering of 2026-12-24 (integration of play modes and Alundra sprites): origin/main then published ADR-0444 (an animation event can play a sound) and ADR-0445 (a model asset adds events to the clips it shows). The upright free quad record and the screen transition record, numbered ADR-0444 and ADR-0445 by the previous note, are ADR-0455 and ADR-0456; ADR-0454 belongs to the editor play modes. Their commit messages keep the old numbers.

Renumbering of 2026-12-24 (integration of the mirrored sprites and bodies): the two records numbered ADR-0447 and ADR-0448 on their branches, where origin/main holds the design scale of every screen and the engine specs records, are ADR-0457 and ADR-0458. Their commit messages keep the old numbers.

Renumbering of 2026-12-24 (integration of the effect culling fix): origin/main then published ADR-0454 (a game played in the editor). The record of the effect anchors, numbered ADR-0454 on its branch, is ADR-0459. Its commit messages keep the old number.

Renumbering of 2026-12-26 (integration of the surface event sounds): the two records numbered ADR-0418 and ADR-0419 on their branch, where origin/main holds the smoothed trails and the held cutscene sounds records, were renumbered ADR-0536 and ADR-0537, then ADR-0545 and ADR-0546, because origin/main published other decisions under those numbers and under 0542 and 0543. The citations of that branch follow the numbers of origin/main. Their commit messages keep the old numbers.

Renumbering of 2026-12-27 (integration of the directional particle force): the record numbered ADR-0464 on its branch is ADR-0548, because a published branch that is not merged yet uses 0464 and another branch in progress uses 0547. The version of `.particle` that it adds is 10 instead of 9 for the same reason. Its commit messages keep the old numbers.

Renumbering of 2026-12-29 (integration of the scene captures of effects): the record numbered ADR-0413 on its branch, where origin/main holds the bone attachment and the drawn pose record, is ADR-0568. The citations of that branch follow, and so do those that announced the captures under 0413: ADR-0414 and the change `add-effect-mesh-texture-inputs`. Its commit messages keep the old number.

Renumbering of 2026-12-29 (dialogue boxes, before their integration): origin/main then published ADR-0547 (position and scale under a bone attachment). The record of the placed dialogue boxes, numbered ADR-0547 on its branch, is ADR-0569. Its earlier commit messages keep the old number.
