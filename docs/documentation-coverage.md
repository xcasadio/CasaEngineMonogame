# Documentation coverage

Living tracker of the documentation of CasaEngine: one row per system, updated in the commit of each task that changes the documents of a system ([ADR-0389](decisions/0389-documentation-categories-verification-line-and-coverage-tracker.md)). It was initialised on 2026-12-22 from the matrix of the audit [audits/retrodoc-audit.md](audits/retrodoc-audit.md) (section 3.2, measured at `a9ee85c17`). The audit is a photograph and no longer changes; this file does.

State after the merge of origin/main (2026-12-23, commit `369c26ec8`): every row below was established on the code of the branch, before origin/main (416 commits of engine and editor changes) was merged. The 23 documents that were in conflict were merged by hand and carry `Verification: manual check missing`; the 11 documents added on main carry the same line and are not yet attached to a system below. Only two systems were checked again on the merged code: S16 and S19, where main fixed defects that their documents described (see part 9 of their review audits); these documents were updated from the code on 2026-12-23 and read `incomplete` until an independent verification confirms them. The other rows were not checked again and may be stale as well.

The final report of the retrodocumentation, [audits/retrodoc-final-report.md](audits/retrodoc-final-report.md), gives the coverage reached at its date, the verification levels, the manual screenshots still to take and the questions left to the author.

## Values

- **Implementation**: `in use` (tests or a demo exercise the system; a lone TODO, empty body or `[Obsolete]` goes to the known limits), `partial` (part of the API of the system throws `NotImplementedException`), `unverified` (neither test nor demo found, or nothing launched).
- **Engine guide, Editor guide, Architecture, Tutorial**: `verified`, `incomplete`, `outdated`, `missing`, `n/a`. A document is `verified` once the independent verification returned `CONFIRMED` on it; every existing document starts as `incomplete`, until its system is documented.
- **Verification**: the values of the `Verification` header line reached by the documents of the system (`code`, `build`, `tests`, `demo`, `editor`, `manual check missing`). Empty until the system is documented.
- **PSX imitation**: `established` when the code, a comment, a document or an ADR names the PSX, the decompilation, or the original game or engine for a feature of the system; `suspected` when a behaviour only looks like it; `none` otherwise. A starting value is confirmed or discarded by the review of the system. The global report [audits/retrodoc-psx-imitations.md](audits/retrodoc-psx-imitations.md) lists every established imitation and every hypothesis, by system.
- **Review audit**: the review audit of the system in `docs/audits/`, once written.

## Systems

| Id | System | Slug | Implementation | Engine guide | Editor guide | Architecture | Tutorial | Verification | Spec | PSX imitation | Review audit | Manual screenshots to take | Known limits |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| S01 | Application and game loop | `application-and-game-loop` | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | — | none | [review](audits/retrodoc-review-application-and-game-loop.md) | — | SetWorldToLoad(World) is not deferred (D2); the FINAL configuration does not compile (D10); an absent project setting takes its default (D26, settings part fixed); D12 (fallback texture), D17 (a null world to load is refused) and D25 (a demo loaded its world twice) are fixed, and a project setting with a wrong value names its key. MonoGame behaviour was not read. The game instance has its own page, `engine/game-instance.md`; the play modes of the editor use it. The launcher takes `Game/project.json` beside it and logs in the user's folder (ADR-0601, checked by tests and by launches); the automated suites do not cover the window title or icon. |
| S02 | World, scene, entities and components | `world-and-entities` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-world-and-entities.md) | The Add Component dialog of the entity asset Inspector (not reachable by the remote control); the entity document in a docked layout after a manual double-click in the Content Browser | D1 to D3 (SceneComponent world values) fixed with ADR-0432; D4, D5, D7 to D17 documented as facts in the engine and architecture documents (the missing identifiers and keys of D5 are named, ADR-0500, and the view frustum of D4 is reused); in the editor guide: child entities are not saved (D18), the preview runs the saved instance (D19), saving drops the flow_graph key (D21), an entity document has no Reload (D22), components cannot be removed from the UI; D11, D12, D13, D14, D15, D23 and, for the disabled state, D18 are fixed, and a player start with an unknown player index keeps the first player (rest of D5); a cloned child entity keeps its Parent (D24). The editor was driven by remote commands only; pointer gestures and step 9 of the tutorial were not replayed.; every entity whose bounds change is moved in the spatial index whatever its spatial policy, a setting the editor no longer offers (ADR-0572) |
| S03 | Cameras and views | `cameras-and-views` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-cameras-and-views.md) | — | BackBufferPresenter removed (ADR-0502); D3 to D16 documented as limits except D4 (debug overlay text, rebuilt twice a second) and D5 (camera loading now warns); D17 fixed (the start camera is an active one, children included) (D32 of the sprites review cross-referenced); ViewResized and ViewInvalidated have no subscriber; the viewpoint override of a debug camera (ADR-0490) is documented, set by the free camera of the debug tools; the picture follow (ADR-0609) is documented, with its sample; no editor run, so editor hosts, ResolutionScale and inspector statements are unverified; OnDemand back-buffer quadrant of ViewManagerSandbox shown white, cause not investigated. |
| S04 | Input | `input` | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | — | suspected | [review](audits/retrodoc-review-input.md) | — | Per-view routing is wired only by the editor; the game has the fallback source alone. D2 and D4 (PlayerInput.GetButtonState), D10, D11, D14 are documented as limits; the unreachable input classes were removed. Nothing was run in a demo or the editor. |
| S05 | Physics and collision | `physics-and-collision` | partial | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-physics-and-collision.md) | Inspector of a CollisionComponent in the editor, categories Physics and Collision Fixtures (read from PhysicsComponentEditor only, editor not opened) | Body mobility follows Mass, not PhysicsType (D2); Restitution is not read (D12); an unknown collision profile throws for a component or a fixture, not for a sprite volume (D27); dynamic write-back (D34) fixed with ADR-0431; the Overlap response is not applied per pair (D18); DebugColor has no effect on a Kinetic component (D19); the sweep of the character controller reads no fixture offset (ADR-0461); two debug draw members throw NotImplementedException; the two ray casts that did too are removed (ADR-0465). TopDownElevationDemo, TriangleCollisionFieldDemo and the character controller tests were not run. |
| S06 | Character motion | `character-motion` | in use | verified | n/a | verified | verified | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-character-motion.md) | walk, jump and ladder with the keyboard (keys cannot be sent by the automation); no editor screenshot | D4 AdvanceBlockedAxisToContact can return an untested advance; D5 FixedTimeStep and MaxStepsPerFrame unchecked; D6 fixed: an enum number outside the list is refused (ADR-0625); D7 Deceleration unused in heading mode; D8 interface lacks the follow overload; X1 duplicate MoveTo logic; D9 RequestJump accepted without effect in heading mode; D10 a heading-mode controller that finds no triangle under its foot stays frozen without a message. Keyboard path, footprint and triangle mover demos and the editor not verified. The surface tag of the ground also chooses the sounds of animation events (ADR-0546, see S14). |
| S07 | Scripting and coroutines | `scripting-and-coroutines` | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-scripting-and-coroutines.md) | File menu open on Build Scripts; World Inspector Script row with a class chosen; Alert element and note for an unresolved script class name; Logs panel after File > Build Scripts | D1 fixed: a stopped coroutine runs its finally blocks during the stop (ADR-0586); D5 fixed: a finished timed or frame wait waits again when reused (ADR-0586); D3: reload failure leaves the previous state; D6 closed: the dynamic script compiler is removed (ADR-0520); D4, D9, D10 and D11 closed: old builds and copies removed, English texts and escaped engine path in a new project, rebuild after an added, renamed or removed source (ADR-0578); Build Scripts and the Play rebuild run in the background with a 180 s timeout while the editor lives (ADR-0620); D12: the script proxy of a world never receives Draw, OnHit nor OnHitEnded. |
| S08 | Save games | `save-games-guide` | in use | verified | n/a | n/a | verified | code, build, tests, demo, manual check missing | — | none | [review](audits/retrodoc-review-save-games-guide.md) | — | ListSlots omits hand-renamed files with a different extension case (D1), logs twice for a locked slot (D2), Delete/Exists rely on File.Exists (D3), D4 (demo lamp grey for a refused existing file) is fixed; file-system behaviour of D1-D3 not exercised. |
| S09 | Assets: catalogue, loading, serialization | `assets` | in use | verified | verified | verified | n/a | code, build, tests, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-assets.md) | The Content Browser import dialog (Import files into the Content Browser) and the Import File... item of the empty-area context menu; both are OS or menu elements not reached by the automation. | D2 (assets loaded under the same name overwrite each other in the name index: blocking), D1 (a missing JSON key is named only where the reader uses the named forms of ADR-0500), D3 (fixed: an unreadable catalog entry names the file, the entry and the value), D4 (homonymous types: first wins), D5 (ElementFactory caches without a lock), D10, D11, D12, D13, D14, D15, D17 (the texture document viewport has no pan and no F), D19; D20 (file-name index overwritten like the name index; a removal now hands it to the other entry), D21 (AssetContentManager.RootDirectory never read), D22 (a folder dropped in the Content Browser is copied without registering its files), D23 (fixed: a non-public marked property is refused, ADR-0625), D25 (the status line of the texture document is inverted after an undo or a redo). The record of the source of a model import (ADR-0513) is checked by `ImportSourceStoreTests`, not in the editor. The all or nothing replacement of files is checked by `FileReplacementTests`. The dependency index and the warning on name lookups (ADR-0603) are checked by `AssetDependencyIndexTests` and `AssetNameLookupTests`. Edit, save, reload, undo and the import flows not replayed in the editor; .NET behaviour checked on .NET 10, not on .NET 9. |
| S10 | 3D render pipeline | `render-pipeline` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | suspected | [review](audits/retrodoc-review-render-pipeline.md) | — | One shadow-casting directional light per view; point and spot CastShadows has no effect (D9). D1 and D2 (view loop), D4 (shadow map creation), D5 (non-finite transparent depth) and D6 (settings loading) are fixed. D15 (a caster outside the camera frustum cast no shadow) is fixed (ADR-0429). RegisterPostShadowCallback replaces the existing callback instead of adding to it (D16). Images of a scene for the effects (ADR-0568) are covered by tests and a demo, accepted by the author on 2027-01-01. The transparent meshes drawn after the opaque sprites (ADR-0570) are covered by tests and a demo, author acceptance pending. Not run: multi-size views with shadows, shadow atlas failure, throttled-view HDR eviction. The lighting layers and the ambient of a model (ADR-0608) are covered by tests and a demo, author acceptance pending. |
| S11 | Environment, sky and lens flare | `environment-and-sky` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | none | [review](audits/retrodoc-review-environment-and-sky.md) | World inspector, Environment category (backgroundMode, cubemaps, ambient, Rebuild Environment button) on a copied sample; reflection probes in ColorPipelineDemo (probe cases A, blend, B) in a running demo | D1 (sky states) and D2 (world environment loading) are fixed; reflection probes exist in code only (no serialization, component or editor); .environment assets have a loader but no writer outside tests (D15); the resolver without a caller (D16) was removed; generated cubes and their IBL are never freed; IblConvolution shader correctness not verified (S12). |
| S12 | Materials and shaders | `materials-and-shaders` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | none | [review](audits/retrodoc-review-materials-and-shaders.md) | Emission section and end of the Lit PBR Inspector (below the visible area); the Materials category of the Static Model component unfolded with its slots; the Select Asset window of a texture property; the Edit menu undo and redo entries; the T key of the MaterialDemo (tint) before and after | 17 review defects (D1: the variant lookup no longer allocates since fix-content-runtime-audit-majors 4.5; the composed technique names of the Lit materials remain), notably D2 (fixed: a variant without a technique is logged once; the lookup of a missing shader per draw was fixed by fix-content-runtime-audit-majors 4.2), D3 (texture holds dropped by Compile and CompileRuntimeMaterial; the editor preview gives its holds back since fix-content-runtime-audit-majors 4.3), D4 (swallowed exceptions; a material that fails to load is refused without a log), D6 (fixed: a recompiled project effect reaches the ShaderManager wrappers, ADR-0512), D7 and D8 (dead flags, legacy format, one invalid value refuses the material), D9 (the Inspector edits definition properties only), D10 (unlit fallback to LitForward), D12 (built-in shader compile on the game thread), D13 (material.get reopens a closed panel), D14 (DebugSolidColor does not decode colour); added during verification: D18 (MaterialCache.Clear, ShaderManager.Clear and Dispose have no production caller), D19 (fixed by fix-content-runtime-audit-majors 4.4: built-in shader hot reload compiles for DesktopGL; not seen in a running editor), D20 (the last technique fallback drops AlphaTest, Transparent and Skinned without a warning, question), D21 (overridden property label shows its [b] markup, MGUI), D22 (material.set_property checked a texture by the texture extension only; the cube map of the reflection takes a .dds since 2027-01-01), D23 (material preview fixed to the sphere), D24 (MaterialDemo glass cube and alpha-test panel not seen as the code describes, question), D25 (MaterialDemo on-screen texts contradict its code). The editor guide was driven on a temporary copy; clicks, menus, shortcuts and the picker window were not exercised. Render group tint (ADR-0436) described in [render-groups.md](engine/render-groups.md), author check of its demo missing. Project material types (`.matdef`, ADR-0658): [material-definitions.md](engine/material-definitions.md), Partial while `add-material-graph` is in progress. Material graph files: [material-graphs.md](engine/material-graphs.md), Partial; their editor: [material-graph-editor.md](editor/material-graph-editor.md), Partial (paste, comment editing, the regeneration menu and the refusal messages not checked in the editor; no compiler error provoked). Tutorial: [material-graph.md](tutorials/material-graph.md), replayed on a copy of `Projects/MaterialGraphSample`, published (2027-01-02). |
| S13 | Static and skinned 3D models | `models` | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | — | established | [review](audits/retrodoc-review-models.md) | Static model document with a material set; material picker open; Save/Reload/undo of a material change; close question (Save changes to 'box' before closing?); read-only glb/gltf preview; Static Model component inspector (Model and Materials categories) in the world editor; SkinnedMeshDemo not launched | D1 (SkinnedMeshComponent copy loses SkinnedMeshAssetId, blocking); D2 (SkinnedMesh.Initialize rewrote the shared RiggedModel; fixed by fix-content-runtime-audit-majors 3.1, ADR-0492); D3 (no bone-count check; fixed by fix-content-runtime-audit-majors 3.3); D4 (queue entries and sub-mesh bounds no longer allocate since fix-content-runtime-audit-majors 8.2); D5 (static model GPU buffers never released); D7 (index ranges were not validated; fixed by fix-content-runtime-audit-majors 3.2; a malformed id still gives a bare FormatException); D8 fixed (the bounds of an animated model no longer always hold the origin); D10, D13, D15 (questions); added during verification: D16 (the skinning mode was not saved; fixed by fix-editor-file-safety 3.1), D17 (RootMotionMode is neither read nor written, question). No reader produces morph targets. The automation options --set-static-model-material and --document-undo-smoke exist and were not launched. Render group tint of static and skinned models (ADR-0436) described in [render-groups.md](engine/render-groups.md). The reimport of a static or rigged model (ADR-0514, described in [architecture/models.md](architecture/models.md)) is offered by the Content Browser (**Reimport**, checked by `ContentBrowserReimportTests`, not seen in the running editor). Reload of a changed model in place (ADR-0515) in [architecture/models.md](architecture/models.md); not seen in the running editor. |
| S14 | Skeletal animation | `skeletal-animation` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | established | [review](audits/retrodoc-review-skeletal-animation.md) | Clip tab after a click on Pause, after ticking Root Motion and after moving Speed or Blend Weight; visual effects of the layers, graph transitions, inertialization and foot lock | D3 (no clip events in a graph; the clip preview now shows the events it crosses), D5 (unreadable models were skipped without a word; fixed by fix-content-runtime-audit-majors 3.5), D6 (missing values were silent; fixed by fix-content-runtime-audit-majors 3.4), D7 to D18, D20 to D22 (D12, a pause moving the pose, and D13, the Z axis, are fixed); added during verification: D23 (a .skeletonAnim that cannot be read opens nothing, without a message), D24 (root motion at a loop turn; corrected, ADR-0579), D25 (fixed: the event is held while the execution policy turns gameplay notifications off), D26 (events of a clip played in a layer; corrected, ADR-0579), D27. D1 (layers not advanced under a graph) and D2 (cross-fade clock running in pause) fixed and tested. D4 (Apply Root Motion ignored the character orientation) fixed and tested; the posture and the path of a root that turns, with and without a bind rotation, are fixed, tested and seen in the preview (ADR-0495). The visual results of D8, D12, D15, the demo controls, and Pause, Play, Reset, Mode, the Playback rows and undo in the editor were read from code, not driven. skinned-mesh-animation.md was re-read in part only. Footsteps and other event sounds per surface (ADR-0545, ADR-0546): the ground is read under the root, not under the bone of the sound; a controller on physics bodies reports no tag, so the default plays; the editor edits the entries in the Inspector of the event (ADR-0557); the two grounds of SkinnedAnimationSample were not listened to. The unlit materials of a skinned model (ADR-0607) are covered by tests and a demo, accepted by the author on pictures on 2027-01-01. The facing drift through blends of swaying clips is corrected (ADR-0618, 2027-01-01). |
| S15 | Sprites (pilot) | `sprites` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | `sprite-rendering` | established | [review](audits/retrodoc-review-sprites.md) | Sprite document with sockets and collision shapes (rectangle and circle outlines over the preview, Socket and Collision groups in the Inspector); Edit menu after "Add Socket" showing `Undo Add Socket`; world viewport of the editor in 2D view with the three discs of `SpriteDrawOrderSample` readable; Inspector of a `Static Sprite` component with `DrawOrder` and `BlendMode` visible | Review: 35 code defects, 5 blocking and 8 major; twelve of them (D24 to D35) were found while the documents were verified and added to the review on 2026-12-23. Two suspected PSX imitations await the author (H1 `color_scale` over 128, H2 screen texel margin of 1/4096). The review flags `Renderer2DComponent` and `Rendering/Draw2D/` as misplaced in S15. Fixed by fix-content-runtime-audit-majors: D30 (sprite effect kept alive on reload), D7 (an unreadable sprite is reported), D5 (an unreadable sort value is reported), D2 (the sprite preview gives back its sheet holds), D17 (a thumbnail no longer replaces the loaded sprite), D18 (a reload matches by id, not by name), D4 (the unused DrawDirectly is removed, ADR-0498), D3 (the 2d queues restore the device states). The place of the transparent meshes among the sprites (ADR-0570) is described, author check of its demo pending. |
| S16 | 2D animation | `animation2d` | in use | incomplete | verified | verified | incomplete | code, build, tests, demo, editor, manual check missing | `animation2d` | established | [review](audits/retrodoc-review-animation2d.md) | AnimatedSpriteComponent playing an animation in the Tile map demo, framed without the HUD window covering the character; Animation2D Inspector with a keyframe selected; right-click menu of a lane (Add at cursor / Add at playhead); preview during Play | 21 review defects (D4, a silent open failure, fixed by fix-content-runtime-audit-majors 2.2), notably D1 (any change in the editor erases the collision keyframes at the next save), D2 (Once end test, fixed by fix-content-runtime-audit-majors 2.5), D3 (per-frame error log, fixed by fix-content-runtime-audit-majors 2.3), D5 (a fixture without a shape throws from Update; an unknown profile no longer does since fix-content-runtime-audit-majors 2.1), D6 (unordered keyframes, sorted at load since fix-content-runtime-audit-majors 2.4), D10 (PingPong played as Once; fixed by repair-animation-and-layer-playback 2.2, ADR-0580); added during verification: D22 (fixed: the children of a sprite stopped by the policy are still updated), D23 (the status line of the editor panel is never shown), D24 (fixed: the dead save, reload, add event and validation code of the panel is removed). Without a DepthSortable2DComponent the parts are drawn opaque even with a PSX semi-transparency mode (question for the author). Mouse and keyboard operations of the editor and the editing steps of the tutorial were not driven. |
| S17 | Tile maps | `tilemaps` | in use | verified | verified | verified | verified | code, build, tests, demo, manual check missing | — | suspected | [review](audits/retrodoc-review-tilemaps.md) | Tile map document of Maps/map_1_1.tileMap on a copy of Projects/RPGDemo (Hierarchy with four layers, Inspector on a selected layer, Collisions ticked); Tile map demo with the character walked to a collision outline, and during a fade (keys 1 and 2); tile map layers with different depth.role values and an entity passing in front of and behind a foreground layer; TileMapSurfaceScreenDemo and TileMap3dDemo were not launched | 22 review defects, notably one open blocking one: merged collision rectangle bound to its top-left cell (D1, fixed for breakable cells, which have one body each); Tiled import limits D6, D10, D14 (grouped layers and empty XML tiles fixed; D15 closed) and preview gaps D7, D16, D17; added during verification: D19 (changing ChunkTileSize after initialisation misaligns chunk marking), D20 (an auto tile ignores the flip flags of its cell), D21 (correction of D13: 128 cells per side fit in 16-bit indices, question). The tile map document is read-only and was never seen on screen (two automated launches on a copy of RPGDemo ran to their time limit without a screenshot). |
| S18 | 2D backdrop layers and screen effects | `backdrop-layers-and-screen-effects` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | `sprite-rendering` (one requirement) | established | [review](audits/retrodoc-review-backdrop-layers-and-screen-effects.md) | Frozen frame actually frozen while the scene changes behind it (needs a timed capture mid-sequence); screen feedback effect applied on a step tour; screen veil fade and wipe (no demo captured); scrolling layers with a PSX semi-transparency mode (PsxBackdropLayers content, no demo uses it) | A missing texture id is now logged and skipped (D1, fix-content-runtime-audit-majors 1.1); without SetConfiguration the layers are now held, with one warning (D2, 1.2); several updates before one draw submitted the below-UI veil several times (D3; corrected for layers, quads and the veil, ADR-0581) and the scissor is read outside the render passes (D4, open question). Three cellular passages depend on game data outside the repository and the MonoGame frame-rate figures of screen-effects.md section 5.2 were not read. |
| S19 | Particles | `particles` | in use | incomplete | incomplete | incomplete | incomplete | code, build, tests, demo, editor, manual check missing | — | none | [review](audits/retrodoc-review-particles.md) | Inspector on a Size over Life module and on a Color over Life module, and on a Bursts module with one burst; World Viewport with a selected entity carrying a particle effect (shape wire and bounding box); the Fire Loop preview after Blend is set to Alpha | 14 review defects, notably: a Local emitter (the default, made by Add Emitter) is drawn around the world origin (D1); a .particle with problems loads with one warning and an unbuildable effect is skipped (D2, fixed); a texture failure is warned about once (D3); a change that throws is now an error of particle.set_property (D6 fixed on 2027-01-01), D4 and D5, open and thumbnail, warn; RenderMode, SortMode.Layer and the start-gradient keys after time 0 have no runtime effect (D8, D13); D7 and, for a disabled emitter and Always Visible, D8 are fixed (ADR-0584); added during verification: D15 (an unreadable .particle or an id missing from the catalog makes InitializeWithWorld throw), D16 (the simulation space was absent from the Inspector and refused by particle.set_property; both fixed, the command on 2027-01-01), D17 (the Fire, Smoke and Magic gradients start at alpha 0; fixed in the editor presets and the demo, and no longer offered as start gradient), D18 (the message for a version of 0 or below was wrong; fixed on 2027-01-01, as is the silent skip of an emitter that is not an object, D2). Clicks, folder menu, drag and drop and Save by mouse were not driven. |
| S20 | Audio | `audio` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | none | [review](audits/retrodoc-review-audio.md) | Mixer document with the live banner (AudioMixerAsset set in the project file) and meters moving while a sound plays; Audio panel with meters moving; sound Inspector scrolled to the Playback and Spatial groups; listening to a streamed Ogg music, its loop and its crossfade with a WAV | 12 review defects, notably D2 (fixed for .sound files; six .sound keys were read without a type check: one value that cannot be converted loses the sound), D3 (a play that throws an unexpected exception loses its slot), D4 (fixed: a clip that fails to load is not read again until its file changes), D10 (sound.set_property cannot give a sound an unlimited distance; fixed on 2027-01-01), D11 (sound.get is declared read-only but opens the panel), D12 (bounded busy wait of the game thread when the command ring is full, then the command is dropped); added during verification: D13 (SoundEmitterComponent.Load reads three more keys without a type check), D14 (sound.set_property says it is not undoable while the change enters the history, which history.undo does not reach), D15 (the status line of the sound Inspector keeps its start text after the load), D16 (the mixer faders subscribe to the allocating MGSlider event), D17 (fixed: Reload of a sound now asks before it drops unsaved changes). Nothing was listened to (previews, mixer, effects, demo). Ogg Vorbis streams since ADR-0549; effects, sends, ducking and limiter need the software backend; five measurements of earlier sessions stay unverified. The suspension of the game audio by the debug tools is documented (not wired in the loop yet, not heard). The mixer document and the Audio panel cannot be opened by the remote control or start-up options; the live banner and the play-session lock were not seen; first Ogg `Play` after the warm-up measured at 6.0 to 8.8 ms (2 of 16 runs above 8 ms); Ogg tried on Windows only |
| S21 | MDEC video | `video-guide` | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | — | established | [review](audits/retrodoc-review-video-guide.md) | — | Sound never heard on a real device; no editor or encoder for the asset; container bounds gaps D1, D2; D4 is_visible on save unobserved; duplicate resolution X1; VideoSpriteComponent.Draw skips base.Draw (world-and-entities D10); benchmark figures of video.md unverified. |
| S22 | Cutscenes | `cutscenes` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | `cutscene-actions` | suspected | [review](audits/retrodoc-review-cutscenes.md) | real mouse drag of an action in the tree; typing in an Inspector field and in the Roles row; preview with Sound on; the key `C` of the curved path of `WalkMeshSample`; Cutscene Binding component editor with roles | 14 review defects (D6 fixed: a path that is not found is logged), notably D10 (an unknown action type is rewritten with its type only), D11 to D13 on the editor side; added during verification: D15 (the remote project.save answers saved: true when the cutscene save guard refuses the write), fixed on 2027-01-01. The label of an optional property that holds a value shows its bold markup (D21 of the materials audit). No pause member on the director. A cutscene tab cannot be opened or undone through the remote control. `TintGroup` (ADR-0436) described in the reference page, author check of its preview missing. `FadeScreen` on a game-driven clock (ADR-0434) described, author check of its demo missing. Delays written with `At` and the report of delaying waits (ADR-0542), author check of the editor missing. `RandomChoice` and `random_extra_seconds` (ADR-0544) described in the guide and in the reference page, shown by `RandomWorld.world` of `SpriteCutsceneSample`, author check of the timeline and of the sample missing. `ShowDialogue` and `CloseDialogue` (ADR-0569) described in the guide and in the reference pages, shown by the "Placed dialogue boxes" demo and by the editor preview, author check missing. Points of `FollowPath` edited in the Inspector and movement keys shown, dragged and deleted in the timeline (ADR-0638), replayed with `input.replay`; not tried with a real mouse. Paths of `FollowPath` and `AnimateTransform` drawn and edited in the preview, and the action chosen by a click on an entity (ADR-0638), replayed on copies of `WalkMeshSample` and `SkinnedAnimationSample`; not tried with a real mouse; the points added by clicks were replayed in the 2D view and on the surfaces of a 3D view (floor, slope, plateau, empty sky). |
| S23 | Dialogue and bitmap fonts | `dialogue-and-fonts` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | none | [review](audits/retrodoc-review-dialogue-and-fonts.md) | The dialogue box open on a line and on a choice list in UIOverlayDemo; the bitmap font preview of a .fnt in the asset preview panel | Review defects (D13 fixed: a speaker name is shown as written), notably D1 (Yarn options are not supported: the runner logs an error and stops the dialogue), D2 (nothing attaches DialogueService to a world or closes it on a world change; the gameplay input is not blocked by the dialogue folder), D4 (no chain turns a .yarn into a .dialogue outside the tests); added during verification: D15 (disposing a font removed the family of another font still held, when two .fnt share a face; corrected), D16 (the one-argument DialogueScreen constructor shows a Close button that does nothing). The dialogue box was not opened in game; Several placed boxes at once, `World.DialogueBoxes`, live values and the choice of blocking the player (ADR-0569) described in the guide, shown by the "Placed dialogue boxes" demo, tried and accepted by the author on 2026-12-31. The frame of the chosen answer (MGUI ADR-0062) came after that try, author check missing. The look of the answers from `btnChoice`, the answer marked at first and `MarkedChoiceChanged` (ADR-0613) described in the guide, shown by the same demo, author check missing. PixelUiSample and TimedScreenSample were read, not launched; the Yarn Spinner and FontStashSharp libraries were not read. |
| S24 | UI screens | `ui-screens` | partial | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | `screen-editor`, `ui-screen-commands` | none | [review](audits/retrodoc-review-ui-screens.md) | pause menu, modal dialog and projected mouse of the demos; Export PNG file dialog; close and quit save questions | 24 review defects, notably D5 (UIRoot.Dispose leaves handlers and GPU objects), D23 (CasaDrawTransaction.Dispose does not restore the device state, open), D24 (the screen editor writes no other field of the .uiscreen envelope than world_attachments, ADR-0435; a restore from the Content Browser trash can rewrite the file names in it); added during verification: D26 (a modal screen stops the Update of the screens below, not their input), D30 (toolbox add position against the spec, question). Which screen takes the keys when several are open (`AcceptsInput`, ADR-0569) described in the guide, tried by the author with the dialogue boxes demo on 2026-12-31. The look of the focused element (`FocusedBackground`, MGUI ADR-0062) described in the authoring conventions, author check missing. Several Launcher and real gamepad measurements of data-driven-screens stay Unverified. The default font (`Sans`, Liberation Sans) is named in the data-driven guide; screens compared before and after the font change on 2027-01-01, author check missing. Not replayed in the editor: Export PNG, cut, copy, paste, duplicate, delete, move and resize, close questions, reload, keyboard undo. |
| S25 | AI: navigation and steering | `ai-navigation` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | suspected | [review](audits/retrodoc-review-ai-navigation.md) | — | Only the grid pathfinder with its agent and driver is used (cutscene NavigateTo, demo, tests); no engine, demo or sample code creates the steering components, and the 14 steering behaviours have no caller; the older steering behaviours and the older graph and search stack are deleted (ADR-0465); the navigation and steering components save their settings (D15, fixed by fix-editor-file-safety 3.2, ADR-0491), not the grid, behaviours or destination; the neighbour grid and the three neighbourhood behaviours no longer allocate (D11, D12, fixed by fix-editor-and-ui-audit-majors 6.1); a grid built from a tile map is always at the world origin (D30, added during verification); D21 fixed (the grid path is the cheapest one when a cost is under 1). |
| S26 | AI: decision and learning | `ai-decision` | unverified | verified | n/a | n/a | n/a | code, build, tests | — | none | [review](audits/retrodoc-review-ai-decision.md) | — | The world delivers the delayed messages of its bus (ADR-0501) and logs one whose recipient is gone (D4 and D7 fixed); the decision and learning algorithms and the global message router are deleted (ADR-0465). |
| S27 | Core utilities | `core-utilities` | partial | n/a | n/a | n/a | n/a |  | — | none | [review](audits/retrodoc-review-core-utilities.md) | — | part of the API throws `NotImplementedException` (audit, section 6.2) |
| S28 | Editor shell | `editor-shell` | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-editor-shell.md) | an open menu (File, Edit, Windows); the project launcher; the Quit question; the Editor Preferences panel | 22 review defects, of which D3 (history of a closed Animation2D document), D5 (exit code read from the last 256 lines), D6 (floating or hidden documents), D7 (documents of a loaded layout), D8 (documents kept by Reset Layout) D16 (a failed crash report no longer hides the error) and D18 (copy of an unreadable editor file) are fixed and tested; D1, D8 to D13, D18 touch documented gestures; added during verification: D23 (Edit > Cut and Ctrl+X outside a screen overwrite the node clipboard). Menus, project launcher, message boxes, Editor Preferences panel and layout save and load were not reachable by automation and are described from the code. |
| S29 | World editing | `world-editing` | in use | n/a | verified | verified | verified | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-world-editing.md) | Hierarchy context menu; Rename Entity dialog; gizmo in rotate and scale modes; Edit menu with the Undo and Redo descriptions | 20 review defects, 18 of which touch documented gestures, among them data loss in D1 (an entity that references an asset saves only its pose), D5 (child entities are not saved) and D9 (Ctrl+D, Ctrl+X, Ctrl+V and the Edit menu entries act on the last UI screen, not on entities); added during verification: D21 (no rotation around Z in the 2D view), D22 (EditorWorldOperations does not report a command refused during Play), D23 (a disabled entity keeps the hidden-entity box and stays clickable), D24 (the selection outline pass is never wired), D25 (2D drop spacing along the 3D camera axis), D26 (typing in a Rotation box of the Inspector wrote another rotation than the one shown, blocking). D4 (held Delete key) is fixed: one deletion per press. D26 is fixed: `GetYawPitchRoll` is the inverse of `CreateFromYawPitchRoll` (ADR-0403). Pointer gestures, keys, dialogs, drops from the Content Browser, the gizmo drag, Play, Pause and Pilot were not performed in the editor; the tutorial was replayed through the casa-editor command line. Component handles and spline editing were added on 2026-12-23 (ADR-0398): driven in the running editor by remote commands and in a test by a simulated mouse; the manual check is waiting for the author. The gizmo drags at grazing angles (ADR-0433, 2026-12-24) are covered by tests; the manual check is waiting for the author. The dialogs close with their cross or Escape (ADR-0537), covered by tests. The viewport selection kept across the events of the world (2026-12-31) is covered by tests; not tried in the running editor. The objects a click can take are read in the world at the click (ADR-0591, 2026-12-31). A click takes what is drawn under the pointer (ADR-0592, 2026-12-31): covered by tests, not tried in the running editor. The viewport gizmo was replaced on 2027-01-01 (ADR-0596, ADR-0597): D6, D7, D12 and D21 no longer apply; its three modes were seen on captures of the editor, its drags were not performed there. |
| S30 | Play in editor | `play-in-editor-guide` | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-play-in-editor-guide.md) | none | 11 review defects; D1 to D5 and D10 are fixed since the two play modes (ADR-0400), D8 (the edit world is not untouched by a session) remains; added during verification: D12 (stale class summary of EditorWorldSleepService). Pause freezes only the time scale and the voices; no frame step, no remote pause. A Start that rebuilds the scripts empties the world history. Both modes, the toolbar, F5, Shift+F5 and Pause were played by an agent with scripted input on 2026-12-24; the fail-stop, a real mouse and keyboard and a pad were not. |
| S31 | Content Browser | `content-browser` | in use | n/a | verified | n/a | n/a | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-content-browser.md) | Content Browser panel enlarged (the bottom tab group shows one row of cards only); Grid view with multiple selection (Ctrl + click) and the drop highlight during a drag; the Delete and Delete Items question boxes in Grid view; the preview tab of a fallback file (image, sound with Play and Stop); the Properties dialog (the automated capture showed the path of the temporary copy and was not kept) | Renames, moves and deletes do not inform open documents (D3); the tree menu acts on the right-clicked folder (D15 fixed, checked by tests); a catalog entry written with / follows the file operations (D17 fixed); a copied asset gets its own id and a moved font takes its pages along (D18 fixed for both); toolbar buttons have no label (D20). Keyboard shortcuts, copy/cut/paste, import and drag and drop were not driven in the editor. |
| S32 | Remote control and automation | `remote-control-and-automation` | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-remote-control-and-automation.md) | Window title bar ending with [Remote Control]; Tools menu open with the Remote Control check box ticked; `asset.reimport` then `history.undo` with `content_browser` in an open editor | Automation exit code (D1) fixed and tested, also run in the editor; the .sound file of the document undo smoke (D2) is restored, seen in the editor; world.create saves the catalog (D3 fixed); `input.replay` (ADR-0604) covered by tests and tried in the editor, not through the MCP server; read-only and destructive flags do not follow their definition (D5); diagnostics log source has no cursor (D6); MCP server not run, play.start and project.save not run. A command its client gave up on is no longer run (D7 fixed, ADR-0624), and the MCP server keeps its editor until it closes (D10 fixed). Since 2027-01-01 `project.save` fails and names every document left modified. An argument a command does not declare is refused (ADR-0623). |
| S33 | Demos and sample projects | `demos-and-samples` | in use | verified | n/a | n/a | n/a | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-demos-and-samples.md) | — | Launcher reads args[0] unchecked (D1); the demos no longer depend on the current folder (D2 fixed, D5 too); five sheets name another subject's page (D7) and five have none (D8); SandBoxGame shows its box without the checkerboard it loads (D4). Sample READMEs not replayed except VideoSample; RPGDemo not started. |
| S34 | Repository tooling | `repo-tooling` | in use | n/a | n/a | n/a | n/a |  | — | none | [review](audits/retrodoc-review-repo-tooling.md) | — | — |
| S35 | Splines | `splines` | in use | incomplete | n/a | incomplete | n/a | code, build, tests, demo, manual check missing | `splines`, `spline-assets` (in the change `add-spline-asset`, not archived yet) | none | — | — | Added on 2026-12-23, after the retrodocumentation: no review audit and no independent verification yet. No editor document for a curve: it is edited by viewport handles and in the Inspector (S29); keys and gamepad of the demo not tried by hand. |
| S36 | Project plugins | `project-plugins` | in use | incomplete | incomplete | n/a | incomplete | code, build, tests, demo, editor, manual check missing | `project-plugins`, `editor-extensions` (in the change `add-project-plugins`, not archived yet) | none | — | — | Added on 2026-12-23, after the retrodocumentation: no review audit and no independent verification yet. The old code can stay in memory after a reload in the editor in the cases listed in `editor/editor-plugins.md`. |
| S37 | Debug tools | `debug-tools` | partial | incomplete | n/a | incomplete | n/a | code, build, tests, demo | `debug-tools`, `simulation-pause`, `debug-camera` (in the change `add-debug-tools-foundation`, not archived yet) | none | — | — | Added on 2026-12-25: no review audit and no independent verification yet. The registry, `physics.debug_draw`, the time tools, the free camera, the in-game menu, the editor panel and the `debug.*` remote commands; the screen checks of the author (volumes, menu, free camera, pause and sound, editor panel, demo) passed on 2026-12-25; a mesh moved by physics is drawn one step late, fixed apart. The frame step recorder (ADR-0506) and the `perf.*` measure tools (periods, comparison, export and graphics card times included) are in the guide and the architecture document. A game run alone serves the `debug.*` commands when the launcher is asked to (`CASAENGINE_DEBUG_REMOTE`). The effect and family switches `render.*` (ADR-0508) are in the guide; the menu seen over a hidden game interface is not checked on screen yet. |
| S38 | Game publishing | `game-publishing` | in use | incomplete | incomplete | incomplete | n/a | code, build, tests, demo, editor, manual check missing | — | none | — | — | Added on 2027-01-01 with the feature ([ADR-0602](decisions/0602-a-published-game-is-a-folder-assembled-from-its-project.md)): no independent verification yet. Not tried on a PC without .NET installed. |

S27 and S34 are reviewed for PSX imitations and duplicates only; they receive no guide.

## Cross-cutting documents

| Document | Folder | State | Verification |
|---|---|---|---|
| [`overview.md`](architecture/overview.md) (architecture overview) | `docs/architecture/` | verified | code, build |
| [`overview.md`](engine/overview.md) (engine overview) | `docs/engine/` | verified | code, build, tests, demo, editor |
| [`core-concepts.md`](engine/core-concepts.md) (core concepts) | `docs/engine/` | verified | code, build, tests |

## Planned tutorials

| Tutorial | System | Demo or sample | State |
|---|---|---|---|
| First scene in code | S02 | `HelloWorldDemo` | verified: [tutorials/first-scene-in-code.md](tutorials/first-scene-in-code.md) |
| First world in the editor | S29 | copy of `Projects/EmptyProject` | verified: [tutorials/first-world-in-the-editor.md](tutorials/first-world-in-the-editor.md) |
| Sprites | S15 | copy of `Projects/SpriteDrawOrderSample` | verified: [tutorials/sprites.md](tutorials/sprites.md) |
| Tile map | S17 | `TileMapDemo` | verified: [tutorials/tile-map.md](tutorials/tile-map.md) |
| 2D animation | S16 | chosen by the task of the system | verified: [tutorials/animation2d.md](tutorials/animation2d.md) |
| Materials | S12 | `MaterialDemo`, `Projects/MaterialGraphSample` | verified: [tutorials/materials.md](tutorials/materials.md), [tutorials/material-graph.md](tutorials/material-graph.md) |
| Skinned character | S14 | `Projects/SkinnedAnimationSample` | verified: [tutorials/skinned-character.md](tutorials/skinned-character.md) |
| Particles | S19 | `ParticleSystemDemo`, `ParticleModulesDemo` (state 10: parameters) | verified: [tutorials/particles.md](tutorials/particles.md) |
| Cutscene | S22 | chosen by the task of the system | verified: [tutorials/cutscene.md](tutorials/cutscene.md) |
| UI screen | S24 | `Projects/SampleProject` | verified: [tutorials/ui-screen.md](tutorials/ui-screen.md) |
| Sound and mixer | S20 | `AudioDemo` | verified: [tutorials/sound-and-mixer.md](tutorials/sound-and-mixer.md) |
| Character on a walk mesh | S06 | `Projects/WalkMeshSample` | verified: [tutorials/character-on-a-walk-mesh.md](tutorials/character-on-a-walk-mesh.md) |
| Save game | S08 | `SaveGameDemo` | verified: [tutorials/save-game.md](tutorials/save-game.md) |
| Project plugin | S36 | copy of `Projects/EmptyProject` | replayed once, independent verification missing: [tutorials/project-plugin.md](tutorials/project-plugin.md) |

## Existing documents by system

The documents of each system, with their `Status` header: the 114 documents that existed on 2026-12-22, with the role proposed by the audit annex [audits/retrodoc-audit-existing-docs.md](audits/retrodoc-audit-existing-docs.md) and confirmed by the task of the system, and the documents written by the retrodocumentation, marked as such. S01, S13, S27, S31 and S34 had no document on 2026-12-22. The tutorials are listed in the table « Planned tutorials » above, except the pilot tutorial of S15, which is also listed here.

### S01 — Application and game loop

- [engine/application-and-game-loop.md](engine/application-and-game-loop.md) — Implemented, guide (written by the retrodocumentation).
- [engine/game-instance.md](engine/game-instance.md) — Implemented, linked page (written with the feature).
- [architecture/application-and-game-loop.md](architecture/application-and-game-loop.md) — Implemented, architecture (written by the retrodocumentation).

### S02 — World, scene, entities and components

- [engine/component-persistence.md](engine/component-persistence.md) — Implemented, architecture reference.
- [engine/entity-component-lifecycle.md](engine/entity-component-lifecycle.md) — Implemented, linked page.
- [engine/gameplay-mode-design-notes.md](engine/gameplay-mode-design-notes.md) — Design only, design notes.
- [engine/gameplay-mode.md](engine/gameplay-mode.md) — Partial, linked page.
- [engine/gameplay-possession.md](engine/gameplay-possession.md) — Implemented, linked page.
- [engine/world-execution-policy.md](engine/world-execution-policy.md) — Implemented, architecture reference.
- [engine/world-and-entities.md](engine/world-and-entities.md) — Implemented, guide (written by the retrodocumentation).
- [editor/world-and-entities-editor.md](editor/world-and-entities-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/world-and-entities.md](architecture/world-and-entities.md) — Implemented, architecture (written by the retrodocumentation).

### S03 — Cameras and views

- [engine/camera-behaviour-components.md](engine/camera-behaviour-components.md) — Implemented, linked page (to confirm).
- [engine/perspective-camera-component.md](engine/perspective-camera-component.md) — Implemented, linked page (to confirm).
- [engine/rendering-2d-3d-spaces.md](engine/rendering-2d-3d-spaces.md) — Implemented, linked page.
- [engine/cameras-and-views.md](engine/cameras-and-views.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/cameras-and-views.md](architecture/cameras-and-views.md) — Implemented, architecture (written by the retrodocumentation).

### S04 — Input

- [engine/player-input.md](engine/player-input.md) — Implemented, guide.
- [engine/input.md](engine/input.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/input.md](architecture/input.md) — Implemented, architecture (written by the retrodocumentation).

### S05 — Physics and collision

- [engine/collision-2d-3d-architecture-design-notes.md](engine/collision-2d-3d-architecture-design-notes.md) — Design only, design notes.
- [engine/collision-2d-3d-architecture.md](engine/collision-2d-3d-architecture.md) — Partial, architecture reference.
- [engine/ground-regions.md](engine/ground-regions.md) — Implemented, linked page.
- [engine/triangle-collision-field.md](engine/triangle-collision-field.md) — Implemented, linked page.
- [engine/physics-and-collision.md](engine/physics-and-collision.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/physics-and-collision.md](architecture/physics-and-collision.md) — Implemented, architecture (written by the retrodocumentation).

### S06 — Character motion

- [engine/character-controller-features-design-notes.md](engine/character-controller-features-design-notes.md) — Design only, design notes.
- [engine/character-controller-features.md](engine/character-controller-features.md) — Partial, linked page.
- [engine/walk-mesh.md](engine/walk-mesh.md) — Implemented, guide.
- [engine/character-motion.md](engine/character-motion.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/character-motion.md](architecture/character-motion.md) — Implemented, architecture (written by the retrodocumentation).

### S07 — Scripting and coroutines

- [engine/coroutines_specifications-design-notes.md](engine/coroutines_specifications-design-notes.md) — Design only, design notes.
- [engine/coroutines_specifications.md](engine/coroutines_specifications.md) — Partial, linked page.
- [editor/gameplay-csproj-scaffolding-design-notes.md](editor/gameplay-csproj-scaffolding-design-notes.md) — Design only, design notes.
- [editor/gameplay-csproj-scaffolding.md](editor/gameplay-csproj-scaffolding.md) — Partial, architecture reference.
- [engine/scripting-and-coroutines.md](engine/scripting-and-coroutines.md) — Implemented, guide (written by the retrodocumentation).
- [editor/scripting-and-coroutines-editor.md](editor/scripting-and-coroutines-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/scripting-and-coroutines.md](architecture/scripting-and-coroutines.md) — Implemented, architecture (written by the retrodocumentation).

### S08 — Save games

- [engine/save-games.md](engine/save-games.md) — Implemented, guide.

### S09 — Assets: catalogue, loading, serialization

- [engine/asset-handles-and-bitmap-fonts-design-notes.md](engine/asset-handles-and-bitmap-fonts-design-notes.md) — Design only, design notes.
- [engine/asset-handles-and-bitmap-fonts.md](engine/asset-handles-and-bitmap-fonts.md) — Partial, linked page.
- [engine/texture-mipmaps.md](engine/texture-mipmaps.md) — Implemented, guide.
- [editor/asset-documents.md](editor/asset-documents.md) — Implemented, linked page; attachment to this system to confirm.
- [engine/assets.md](engine/assets.md) — Implemented, guide (written by the retrodocumentation).
- [editor/assets-editor.md](editor/assets-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/assets.md](architecture/assets.md) — Implemented, architecture (written by the retrodocumentation).

### S10 — 3D render pipeline

- [engine/color-pipeline.md](engine/color-pipeline.md) — Implemented, linked page.
- [engine/light-component.md](engine/light-component.md) — Implemented, linked page (to confirm).
- [engine/lit-ambient-and-ambient-source.md](engine/lit-ambient-and-ambient-source.md) — Implemented, architecture reference.
- [engine/render-stats-demo-workflow.md](engine/render-stats-demo-workflow.md) — Implemented, journal or note; attachment to this system to confirm.
- [engine/shadow-settings.md](engine/shadow-settings.md) — Implemented, linked page (to confirm).
- [engine/render-pipeline.md](engine/render-pipeline.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/render-pipeline.md](architecture/render-pipeline.md) — Implemented, architecture (written by the retrodocumentation).

### S11 — Environment, sky and lens flare

- [engine/environment-system-v1.md](engine/environment-system-v1.md) — Implemented, linked page.
- [engine/lens-flare-component.md](engine/lens-flare-component.md) — Implemented, guide.
- [engine/environment-and-sky.md](engine/environment-and-sky.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/environment-and-sky.md](architecture/environment-and-sky.md) — Implemented, architecture (written by the retrodocumentation).

### S12 — Materials and shaders

- [engine/effect-file-inventory.md](engine/effect-file-inventory.md) — Implemented, reference.
- [engine/lit-detail-texture.md](engine/lit-detail-texture.md) — Implemented, linked page (to confirm).
- [engine/material-hot-reload-flow.md](engine/material-hot-reload-flow.md) — Implemented, architecture reference.
- [engine/materials-sources-of-truth.md](engine/materials-sources-of-truth.md) — Implemented, reference.
- [engine/materials-workflow.md](engine/materials-workflow.md) — Implemented, linked page.
- [engine/material-graphs.md](engine/material-graphs.md) — Partial, guide.
- [engine/pbr-rendering.md](engine/pbr-rendering.md) — Implemented, linked page (to confirm).
- [engine/project-effect-cache.md](engine/project-effect-cache.md) — Implemented, architecture reference.
- [engine/shader-naming-convention.md](engine/shader-naming-convention.md) — Implemented, reference.
- [engine/materials-and-shaders.md](engine/materials-and-shaders.md) — Implemented, guide (written by the retrodocumentation).
- [editor/materials-and-shaders-editor.md](editor/materials-and-shaders-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/materials-and-shaders.md](architecture/materials-and-shaders.md) — Implemented, architecture (written by the retrodocumentation).

### S13 — Static and skinned 3D models

- [engine/models.md](engine/models.md) — Implemented, guide (written by the retrodocumentation).
- [editor/models-editor.md](editor/models-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/models.md](architecture/models.md) — Implemented, architecture (written by the retrodocumentation).

### S14 — Skeletal animation

- [engine/animation-blend-demo.md](engine/animation-blend-demo.md) — Implemented, linked page (to confirm); attachment to this system to confirm.
- [engine/animation-clip-loop-period.md](engine/animation-clip-loop-period.md) — Implemented, linked page (to confirm).
- [engine/animation-deformer-support-policy-design-notes.md](engine/animation-deformer-support-policy-design-notes.md) — Design only, design notes.
- [engine/animation-deformer-support-policy.md](engine/animation-deformer-support-policy.md) — Partial, architecture reference.
- [engine/animation-foot-lock.md](engine/animation-foot-lock.md) — Implemented, linked page (to confirm).
- [engine/animation-ik-demo.md](engine/animation-ik-demo.md) — Implemented, linked page (to confirm); attachment to this system to confirm.
- [engine/animation-motion-matching.md](engine/animation-motion-matching.md) — Design only, design notes.
- [engine/skinned-mesh-animation.md](engine/skinned-mesh-animation.md) — Implemented, linked page (to confirm).
- [editor/texture-flipbooks-editor.md](editor/texture-flipbooks-editor.md) — Implemented, guide.
- [engine/skeletal-animation.md](engine/skeletal-animation.md) — Implemented, guide (written by the retrodocumentation).
- [editor/skeletal-animation-editor.md](editor/skeletal-animation-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/skeletal-animation.md](architecture/skeletal-animation.md) — Implemented, architecture (written by the retrodocumentation).

### S15 — Sprites (pilot)

- [engine/oriented-sprites.md](engine/oriented-sprites.md) — Implemented, linked page.
- [engine/sprite-psx-semi-transparency.md](engine/sprite-psx-semi-transparency.md) — Implemented, linked page.
- [architecture/sprites.md](architecture/sprites.md) — Implemented, architecture (written by the retrodocumentation).
- [editor/sprites-editor.md](editor/sprites-editor.md) — Implemented, guide (written by the retrodocumentation).
- [engine/sprites.md](engine/sprites.md) — Implemented, guide (written by the retrodocumentation).
- [engine/parallax-layers.md](engine/parallax-layers.md) — Implemented, linked page.
- [engine/static-sprite-component.md](engine/static-sprite-component.md) — Implemented, linked page.
- [tutorials/sprites.md](tutorials/sprites.md) — Implemented, tutorial (written by the retrodocumentation).

### S16 — 2D animation

- [engine/animation2d-composed-format-v1.md](engine/animation2d-composed-format-v1.md) — Implemented, architecture reference.
- [editor/animation2d_editor_casaengine-design-notes.md](editor/animation2d_editor_casaengine-design-notes.md) — Design only, design notes.
- [editor/animation2d_editor_casaengine.md](editor/animation2d_editor_casaengine.md) — Partial, linked page.
- [engine/animation2d.md](engine/animation2d.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/animation2d.md](architecture/animation2d.md) — Implemented, architecture (written by the retrodocumentation).

### S17 — Tile maps

- [engine/tilemaps-gestion-profondeur-design-notes.md](engine/tilemaps-gestion-profondeur-design-notes.md) — Design only, design notes.
- [engine/tilemaps-gestion-profondeur.md](engine/tilemaps-gestion-profondeur.md) — Partial, linked page.
- [engine/tilemaps.md](engine/tilemaps.md) — Implemented, guide (written by the retrodocumentation).
- [editor/tilemaps-editor.md](editor/tilemaps-editor.md) — Partial, guide (written by the retrodocumentation).
- [architecture/tilemaps.md](architecture/tilemaps.md) — Implemented, architecture (written by the retrodocumentation).

### S18 — 2D backdrop layers and screen effects

- [engine/cellular-layers.md](engine/cellular-layers.md) — Implemented, architecture reference.
- [engine/effect-quads.md](engine/effect-quads.md) — Implemented, architecture reference.
- [engine/frozen-frame.md](engine/frozen-frame.md) — Implemented, linked page.
- [engine/screen-effects.md](engine/screen-effects.md) — Implemented, linked page. Independent veils and the `screen_veil` element (ADR-0434): author check of the demo and of the preview missing.
- [engine/screen-feedback-pass.md](engine/screen-feedback-pass.md) — Implemented, linked page.
- [engine/screen-transitions.md](engine/screen-transitions.md) — Implemented, linked page.
- [engine/scrolling-layers.md](engine/scrolling-layers.md) — Implemented, architecture reference.
- [engine/backdrop-layers-and-screen-effects.md](engine/backdrop-layers-and-screen-effects.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/backdrop-layers-and-screen-effects.md](architecture/backdrop-layers-and-screen-effects.md) — Implemented, architecture (written by the retrodocumentation).

### S19 — Particles

- [engine/particle-system-features-design-notes.md](engine/particle-system-features-design-notes.md) — Design only, design notes.
- [engine/visual-effects.md](engine/visual-effects.md) — Implemented, guide; the additions of version 12 (ADR-0410, ADR-0411, ADR-0412, ADR-0414, ADR-0415) each have a sample captured on 2026-12-24, listed in [engine/demos-check-notes.md](engine/demos-check-notes.md#effect-element-samples); the beam and `random_seed` of version 15 (ADR-0416) have two samples there, captured on 2026-12-25. Captured images and opaque surface (version 14, ADR-0568) have [their sample](engine/demos-check-notes.md#captured-images-sample), accepted by the author on 2027-01-01. The line mode of a trail (version 17, ADR-0409) has a projectile in the [effect demo](engine/demos-check-notes.md#visual-effect-asset-demo), and the smoothing of a trail (ADR-0418) has two arcs there, both checked by tests and a capture, accepted by the author on 2027-01-01.
- [engine/particle-system-features.md](engine/particle-system-features.md) — Partial, linked page.
- [engine/particles.md](engine/particles.md) — Partial, guide (written by the retrodocumentation).
- [editor/particles-editor.md](editor/particles-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/particles.md](architecture/particles.md) — Implemented, architecture (written by the retrodocumentation).

### S20 — Audio

- [engine/audio-system-design-notes.md](engine/audio-system-design-notes.md) — Design only, design notes.
- [engine/audio-system.md](engine/audio-system.md) — Partial, linked page.
- [editor/audio-mixer-panel.md](editor/audio-mixer-panel.md) — Implemented, linked page (to confirm).
- [editor/audio-profiler-panel.md](editor/audio-profiler-panel.md) — Implemented, linked page (to confirm).
- [engine/audio.md](engine/audio.md) — Implemented, guide (written by the retrodocumentation).
- [editor/audio-editor.md](editor/audio-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/audio.md](architecture/audio.md) — Implemented, architecture (written by the retrodocumentation).

### S21 — MDEC video

- [engine/video.md](engine/video.md) — Implemented, linked page.
- [engine/video-guide.md](engine/video-guide.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/video-guide.md](architecture/video-guide.md) — Implemented, architecture (written by the retrodocumentation).

### S22 — Cutscenes

- [engine/cutscene_commandes_sequentielles_async_coroutine-design-notes.md](engine/cutscene_commandes_sequentielles_async_coroutine-design-notes.md) — Design only, design notes.
- [engine/cutscene_commandes_sequentielles_async_coroutine.md](engine/cutscene_commandes_sequentielles_async_coroutine.md) — Partial, linked page.
- [editor/cutscene-editor-design-notes.md](editor/cutscene-editor-design-notes.md) — Design only, design notes.
- [editor/cutscene-editor.md](editor/cutscene-editor.md) — Implemented, guide (upgraded by the retrodocumentation).
- [engine/cutscenes.md](engine/cutscenes.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/cutscenes.md](architecture/cutscenes.md) — Implemented, architecture (written by the retrodocumentation).

### S23 — Dialogue and bitmap fonts

- [engine/dialogue-choices-and-bitmap-fonts.md](engine/dialogue-choices-and-bitmap-fonts.md) — Implemented, architecture reference.
- [engine/yarn_spinner_integration-design-notes.md](engine/yarn_spinner_integration-design-notes.md) — Design only, design notes.
- [engine/yarn_spinner_integration.md](engine/yarn_spinner_integration.md) — Partial, linked page.
- [engine/dialogue-and-fonts.md](engine/dialogue-and-fonts.md) — Partial, guide (written by the retrodocumentation).
- [architecture/dialogue-and-fonts.md](architecture/dialogue-and-fonts.md) — Partial, architecture (written by the retrodocumentation).

### S24 — UI screens

- [engine/casaengine-mgui-backend-extensibility-design-notes.md](engine/casaengine-mgui-backend-extensibility-design-notes.md) — Design only, design notes.
- [engine/casaengine-mgui-backend-extensibility.md](engine/casaengine-mgui-backend-extensibility.md) — Partial, architecture reference.
- [engine/casaengine-mgui-backend.md](engine/casaengine-mgui-backend.md) — Implemented, linked page.
- [engine/data-driven-screens.md](engine/data-driven-screens.md) — Implemented, linked page (to confirm).
- [editor/ui-screen-editor/architecture-design-notes.md](editor/ui-screen-editor/architecture-design-notes.md) — Design only, design notes.
- [editor/ui-screen-editor/architecture-entry-points.md](editor/ui-screen-editor/architecture-entry-points.md) — Implemented, reference.
- [editor/ui-screen-editor/architecture.md](editor/ui-screen-editor/architecture.md) — Partial, architecture reference.
- [editor/ui-screen-editor/screen-authoring-conventions.md](editor/ui-screen-editor/screen-authoring-conventions.md) — Implemented, linked page (to confirm).
- [editor/ui-screen-editor/xaml-support-matrix-design-notes.md](editor/ui-screen-editor/xaml-support-matrix-design-notes.md) — Design only, design notes.
- [editor/ui-screen-editor/xaml-support-matrix.md](editor/ui-screen-editor/xaml-support-matrix.md) — Partial, reference.
- [engine/ui-screens.md](engine/ui-screens.md) — Implemented, guide (written by the retrodocumentation); its section on the elements attached to the world (ADR-0435) is shown by the "World-attached UI demo", run and captured on 2026-12-24.
- [editor/ui-screens-editor.md](editor/ui-screens-editor.md) — Partial, guide (written by the retrodocumentation).
- [architecture/ui-screens.md](architecture/ui-screens.md) — Implemented, architecture (written by the retrodocumentation).

### S25 — AI: navigation and steering

- [engine/navigation-engine-features-design-notes.md](engine/navigation-engine-features-design-notes.md) — Design only, design notes.
- [engine/navigation-engine-features.md](engine/navigation-engine-features.md) — Partial, linked page.
- [engine/ai-navigation.md](engine/ai-navigation.md) — Partial, guide (written by the retrodocumentation).
- [architecture/ai-navigation.md](architecture/ai-navigation.md) — Partial, architecture (written by the retrodocumentation).

### S26 — AI: decision and learning

- [engine/world-message-bus-migration-notes.md](engine/world-message-bus-migration-notes.md) — Partial, journal or note.
- [engine/ai-decision.md](engine/ai-decision.md) — Partial, guide (written by the retrodocumentation).

### S28 — Editor shell

- [editor/editor-history.md](editor/editor-history.md) — Implemented, architecture reference.
- [editor/editor-input-routing-architecture.md](editor/editor-input-routing-architecture.md) — Implemented, architecture reference.
- [editor/editor-inspector.md](editor/editor-inspector.md) — Implemented, linked page.
- [editor/editor-message-boxes.md](editor/editor-message-boxes.md) — Implemented, linked page.
- [editor/editor-preferences.md](editor/editor-preferences.md) — Implemented, reference.
- [editor/editor-workspace-layouts.md](editor/editor-workspace-layouts.md) — Implemented, architecture reference.
- [editor/graph_node_architecture_recommendation-design-notes.md](editor/graph_node_architecture_recommendation-design-notes.md) — Design only, design notes.
- [editor/graph_node_architecture_recommendation.md](editor/graph_node_architecture_recommendation.md) — Partial, architecture reference.
- [editor/timeline-playback.md](editor/timeline-playback.md) — Implemented, editor guide of the shared playback bar.
- [editor/timeline-generic-design-notes.md](editor/timeline-generic-design-notes.md) — Design only, design notes.
- [editor/timeline-generic.md](editor/timeline-generic.md) — Partial, architecture reference.
- [editor/timeline_control_architecture-design-notes.md](editor/timeline_control_architecture-design-notes.md) — Design only, design notes.
- [editor/timeline_control_architecture.md](editor/timeline_control_architecture.md) — Partial, architecture reference.
- [editor/editor-shell.md](editor/editor-shell.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/editor-shell.md](architecture/editor-shell.md) — Implemented, architecture (written by the retrodocumentation).

### S29 — World editing

- [editor/editor-2d-viewport.md](editor/editor-2d-viewport.md) — Implemented, linked page.
- [editor/viewport-camera-controls.md](editor/viewport-camera-controls.md) — Implemented, linked page (to confirm).
- [editor/world-viewport-cameras.md](editor/world-viewport-cameras.md) — Implemented, linked page (to confirm).
- [editor/world-viewport-hidden-entities-and-up-axis.md](editor/world-viewport-hidden-entities-and-up-axis.md) — Implemented, linked page.
- [editor/world-editing.md](editor/world-editing.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/world-editing.md](architecture/world-editing.md) — Implemented, architecture (written by the retrodocumentation).
- [editor/viewport-component-handles.md](editor/viewport-component-handles.md) — Implemented, guide of the component handles and of spline editing.
- [architecture/viewport-component-handles.md](architecture/viewport-component-handles.md) — Implemented, architecture of the component handles.

### S30 — Play in editor

- [editor/play-in-editor-design-notes.md](editor/play-in-editor-design-notes.md) — Design only, design notes.
- [editor/play-in-editor.md](editor/play-in-editor.md) — Implemented, guide (upgraded by the retrodocumentation).
- [architecture/play-in-editor-guide.md](architecture/play-in-editor-guide.md) — Implemented, architecture (written by the retrodocumentation).

### S31 — Content Browser

- [editor/content-browser.md](editor/content-browser.md) — Implemented, guide (written by the retrodocumentation).

### S32 — Remote control and automation

- [editor/editor-remote-control.md](editor/editor-remote-control.md) — Implemented, guide (upgraded by the retrodocumentation).
- [architecture/remote-control-and-automation.md](architecture/remote-control-and-automation.md) — Implemented, architecture (written by the retrodocumentation).

### S33 — Demos and sample projects

- [engine/demos-check-notes.md](engine/demos-check-notes.md) — Implemented, journal or note (corrected by the retrodocumentation; its dated measurements were not taken again).
- [engine/demos-main-menu.md](engine/demos-main-menu.md) — Implemented, guide (upgraded by the retrodocumentation).
- [engine/demos-and-samples.md](engine/demos-and-samples.md) — Implemented, guide (written by the retrodocumentation).

### S35 — Splines

- [engine/splines.md](engine/splines.md) — Implemented, guide.
- [architecture/splines.md](architecture/splines.md) — Implemented, architecture.

### S37 — Debug tools

- [engine/debug-tools.md](engine/debug-tools.md) — Partial, guide (written with the feature).
- [architecture/debug-tools.md](architecture/debug-tools.md) — Partial, architecture (written with the feature).

### S36 — Project plugins

- [engine/project-plugins.md](engine/project-plugins.md) — Implemented, guide (written with the feature).
- [editor/editor-plugins.md](editor/editor-plugins.md) — Implemented, guide (written with the feature).
- [tutorials/project-plugin.md](tutorials/project-plugin.md) — Implemented, tutorial.

### S38 — Game publishing

- [engine/publishing-a-game.md](engine/publishing-a-game.md) — Implemented, guide (written with the feature).
- [engine/asset-dependencies.md](engine/asset-dependencies.md) — Implemented, guide (written with the feature).
- [editor/publish-game.md](editor/publish-game.md) — Implemented, editor guide.
- [architecture/game-publishing.md](architecture/game-publishing.md) — Implemented, architecture (written with the feature).
