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
| S01 | Application and game loop | `application-and-game-loop` | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | — | none | [review](audits/retrodoc-review-application-and-game-loop.md) | — | A world requested by instance after a name is cleared and the name stays pending (D1); SetWorldToLoad(World) is not deferred (D2); an unknown world name clears the current world then throws every frame (D3); Update and Draw allocate every frame (D4); the FINAL configuration does not compile (D10). MonoGame behaviour was not read. The game instance has its own page, `engine/game-instance.md`; the editor does not start one yet. |
| S02 | World, scene, entities and components | `world-and-entities` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-world-and-entities.md) | The Add Component dialog of the entity asset Inspector (not reachable by the remote control); the entity document in a docked layout after a manual double-click in the Content Browser | D1 to D3 (SceneComponent world values) fixed with ADR-0432; D4, D5, D7 to D17 documented as facts in the engine and architecture documents; in the editor guide: a load error of a .entity is swallowed (D6), child entities are not saved (D18), the preview runs the saved instance (D19), saving drops the flow_graph key (D21), an entity document has no Reload (D22), components cannot be removed from the UI; the policy cache does not follow a child component (D23); a cloned child entity keeps its Parent (D24). The editor was driven by remote commands only; pointer gestures and step 9 of the tutorial were not replayed. |
| S03 | Cameras and views | `cameras-and-views` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-cameras-and-views.md) | — | D1 and D2 (blocking defects) documented; BackBufferPresenter unusable; D3 to D16 documented as limits (D32 of the sprites review cross-referenced); ViewResized and ViewInvalidated have no subscriber; the group camera (ADR-0469) was documented with its change; no editor run apart from the group camera, so editor hosts, ResolutionScale and inspector statements are unverified; OnDemand back-buffer quadrant of ViewManagerSandbox shown white, cause not investigated. |
| S04 | Input | `input` | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-input.md) | — | Per-view routing is wired only by the editor; the game has the fallback source alone. D1 (view wheel delta), D2 to D4 (PlayerInput.GetButtonState; since ADR-0464 a `PlayerInputMapping` gives each player its own actions), D5 (no validation of the actions of a .buttonsMapping; its input sequences are validated since ADR-0475), D11, D14 are documented as limits; D10 is corrected by ADR-0483 (what is held when the inputs return is not a new press; unit tests, not tried in a game); Axis, InputConfigurations and Win32WindowInputSource are unreachable code. Input sequences (ADR-0475): the demo and the document of a `.buttonsMapping` were launched, and no move was made by hand. |
| S05 | Physics and collision | `physics-and-collision` | partial | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-physics-and-collision.md) | Inspector of a CollisionComponent in the editor, categories Physics and Collision Fixtures (read from PhysicsComponentEditor only, editor not opened) | Body mobility follows Mass, not PhysicsType (D2); Restitution is not read (D12); an unknown collision profile throws (D27); dynamic write-back (D34) fixed with ADR-0431; the Overlap response is not applied per pair (D18); DebugColor has no effect on a Kinetic component (D19); WorldRayCast and three other members throw NotImplementedException. TopDownElevationDemo, TriangleCollisionFieldDemo and the character controller tests were not run. |
| S06 | Character motion | `character-motion` | in use | verified | n/a | verified | verified | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-character-motion.md) | walk, jump and ladder with the keyboard, and the flight with the keyboard and the game pad (inputs cannot be sent by the automation) | D1 Move ignores the heading mode; D2 legacy MoveTo driver fixed to the X/Z plane; D3 overlapping MoveTo requests restore the wrong control mode; D4 AdvanceBlockedAxisToContact can return an untested advance; D5 FixedTimeStep and MaxStepsPerFrame unchecked; D6 enums read as numbers; D7 Deceleration unused in heading mode; D8 interface lacks the follow overload; X1 duplicate MoveTo logic; D9 RequestJump and RequestDash accepted without effect in heading mode; D10 a heading-mode controller that finds no triangle under its foot stays frozen without a message. The flying mode (ADR-0473, `FlyingCharacterDemo`) and the Inspector section were added and verified on 2026-12-23; the keyboard path is not verified. |
| S07 | Scripting and coroutines | `scripting-and-coroutines` | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-scripting-and-coroutines.md) | File menu open on Build Scripts; World Inspector Script row with a class chosen; Alert element and note for an unresolved script class name; Logs panel after File > Build Scripts | D1: coroutine enumerators disposed at the next Update, not at the stop; D5: wait instructions are single use; D3: reload failure leaves the previous state; D6: CasaEngine.DotNetCompiler referenced by no project (dead code); Build Scripts and Play rebuild are synchronous with a 180 s timeout; D12: the script proxy of a world never receives Draw, OnHit nor OnHitEnded; D13: CreateProject swallows every exception without a message outside Debug. |
| S08 | Save games | `save-games-guide` | in use | verified | n/a | n/a | verified | code, build, tests, demo, manual check missing | — | none | [review](audits/retrodoc-review-save-games-guide.md) | — | ListSlots omits hand-renamed files with a different extension case (D1), logs twice for a locked slot (D2), Delete/Exists rely on File.Exists (D3), the demo lamp is grey for a refused existing file (D4); file-system behaviour of D1-D3 not exercised. Player settings (user-settings.md): no numeric setting, no profile, no editor for `.userSettings`. |
| S09 | Assets: catalogue, loading, serialization | `assets` | in use | verified | verified | verified | n/a | code, build, tests, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-assets.md) | The Content Browser import dialog (Import files into the Content Browser) and the Import File... item of the empty-area context menu; both are OS or menu elements not reached by the automation. | D2 (assets loaded under the same name overwrite each other in the name index: blocking), D1 (a missing JSON key gives a NullReferenceException or ArgumentNullException without key or file), D3, D4 (homonymous types: first wins), D5 (ElementFactory caches without a lock), D10, D11, D12, D13, D14, D15, D17 (the texture document viewport has no pan and no F), D19; D20 (file-name index overwritten like the name index), D21 (AssetContentManager.RootDirectory never read), D22 (a folder dropped in the Content Browser is copied without registering its files), D23 (a non-public marked property is ignored without an error), D25 (the status line of the texture document is inverted after an undo or a redo), D26 (a Tiled import can rewrite the .tileMap and .tileset files of another map of the same folder), D27 (an image embedded in a model is written over an existing file of the same name). Edit, save, reload, undo and the import flows not replayed in the editor; .NET behaviour checked on .NET 10, not on .NET 9. |
| S10 | 3D render pipeline | `render-pipeline` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | suspected | [review](audits/retrodoc-review-render-pipeline.md) | — | One shadow-casting directional light per view; point and spot CastShadows has no effect (D9). Shadow map creation failure is silent (D4). Several allocation and exception defects in the view loop and passes (D1, D2, D4 and D5). D15 (a caster outside the camera frustum cast no shadow) is fixed (ADR-0429). RegisterPostShadowCallback replaces the existing callback instead of adding to it (D16). Not run: multi-size views with shadows, shadow atlas failure, throttled-view HDR eviction. |
| S11 | Environment, sky and lens flare | `environment-and-sky` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | none | [review](audits/retrodoc-review-environment-and-sky.md) | World inspector, Environment category (backgroundMode, cubemaps, ambient, Rebuild Environment button) on a copied sample; reflection probes in ColorPipelineDemo (probe cases A, blend, B) in a running demo | Reflection probes exist in code only (no serialization, component or editor); the resolver never sets the linear-light flags of the cubes (D14: blocking); .environment assets have a loader but no writer outside tests (D15); EnvironmentLightingResolver has no caller (D16); a missing panorama file fails without a message (D17); world environment loading has no validation or context; generated cubes and their IBL are never freed; IblConvolution shader correctness not verified (S12). |
| S12 | Materials and shaders | `materials-and-shaders` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | none | [review](audits/retrodoc-review-materials-and-shaders.md) | Emission section and end of the Lit PBR Inspector (below the visible area); the Materials category of the Static Model component unfolded with its slots; the Select Asset window of a texture property; the Advanced section (Disable Fog); the Edit menu undo and redo entries; the T key of the MaterialDemo (tint) before and after | 17 review defects, notably D2 (shader looked up and logged per draw), D3 (texture holds dropped by Compile and CompileRuntimeMaterial; the editor preview holds every texture for the session), D4 (swallowed exceptions; a material that fails to load is refused without a log), D6 (a recompiled project effect does not reach the ShaderManager wrappers), D7 and D8 (dead flags, legacy format, one invalid value refuses the material), D9 (the Inspector edits definition properties only), D10 (unlit fallback to LitForward), D12 (built-in shader compile on the game thread), D13 (material.get reopens a closed panel), D14 (DebugSolidColor does not decode colour); added during verification: D18 (MaterialCache.Clear, ShaderManager.Clear and Dispose have no production caller), D19 (built-in shader hot reload compiles for DirectX_11 on a DesktopGL runtime, question), D20 (the last technique fallback drops AlphaTest, Transparent and Skinned without a warning, question), D21 (overridden property label shows its [b] markup, MGUI), D22 (material.set_property checks a texture by the texture extension only), D23 (material preview fixed to the sphere), D24 (MaterialDemo glass cube and alpha-test panel not seen as the code describes, question), D25 (MaterialDemo on-screen texts contradict its code). The editor guide was driven on a temporary copy; clicks, menus, shortcuts and the picker window were not exercised. Render group tint (ADR-0436) described in [render-groups.md](engine/render-groups.md), author check of its demo missing. |
| S13 | Static and skinned 3D models | `models` | in use | verified | verified | verified | n/a | code, build, tests, demo, editor, manual check missing | — | established | [review](audits/retrodoc-review-models.md) | Static model document with a material set; material picker open; Save/Reload/undo of a material change; close question (Save changes to 'box' before closing?); read-only glb/gltf preview; Static Model component inspector (Model and Materials categories) in the world editor; SkinnedMeshDemo not launched | D1 (SkinnedMeshComponent copy loses SkinnedMeshAssetId, blocking); D2 (SkinnedMesh.Initialize rewrites the shared RiggedModel); D3 (no bone-count check, 128 joints or more); D4 (per-frame allocations); D5 (static model GPU buffers never released); D7 (index ranges not validated, Flush throws each frame); D10, D13, D15 (questions); added during verification: D16 (skinning_mode_selection is read but never written, the skinning mode of a component is lost on save), D17 (RootMotionMode is neither read nor written, question). No reader produces morph targets. The automation options --set-static-model-material and --document-undo-smoke exist and were not launched. Render group tint of static and skinned models (ADR-0436) described in [render-groups.md](engine/render-groups.md). |
| S14 | Skeletal animation | `skeletal-animation` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | established | [review](audits/retrodoc-review-skeletal-animation.md) | Clip tab after a click on Pause, after ticking Apply Root Motion and after moving Speed or Blend Weight; Edit menu showing `Undo Set Speed`; visual effects of the layers, graph transitions, inertialization and foot lock | D1 (layers not advanced during a graph), D2 (cross-fade clock runs while paused), D3 (no clip events in a graph, so Last Event stays <none> in the clip preview), D4 (Apply Root Motion ignores the character orientation), D5, D6 to D18, D20 to D22; added during verification: D23 (a .skeletonAnim that cannot be read opens nothing, without a message), D24 (root motion delta at a loop turn, question), D25 (AnimationEventTriggered not filtered by the execution policy), D26 (events of a clip played in a layer never fire), D27. The visual results of D1, D2, D8, D12, D15, the demo controls, and Pause, Play, Reset, Mode, the Playback rows and undo in the editor were read from code, not driven. skinned-mesh-animation.md was re-read in part only. |
| S15 | Sprites (pilot) | `sprites` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | `sprite-rendering` | established | [review](audits/retrodoc-review-sprites.md) | Sprite document with sockets and collision shapes (rectangle and circle outlines over the preview, Socket and Collision groups in the Inspector); Edit menu after "Add Socket" showing `Undo Add Socket`; world viewport of the editor in 2D view with the three discs of `SpriteDrawOrderSample` readable; Inspector of a `Static Sprite` component with `DrawOrder` and `BlendMode` visible | Review: 35 code defects, 5 blocking and 8 major; twelve of them (D24 to D35) were found while the documents were verified and added to the review on 2026-12-23. Two suspected PSX imitations await the author (H1 `color_scale` over 128, H2 screen texel margin of 1/4096). The review flags `Renderer2DComponent` and `Rendering/Draw2D/` as misplaced in S15. Added on 2026-12-23: the orientation modes of the sprites (ADR-0467), which also concern the `AnimatedSpriteComponent` of S16, and the depth offset of the sprites (ADR-0470) and the blending of the animated sprites (ADR-0471); the author has not looked at them on the screen yet. |
| S16 | 2D animation | `animation2d` | in use | incomplete | verified | verified | incomplete | code, build, tests, demo, editor, manual check missing | `animation2d` | established | [review](audits/retrodoc-review-animation2d.md) | AnimatedSpriteComponent playing an animation in the Tile map demo, framed without the HUD window covering the character; Animation2D Inspector with a keyframe selected; right-click menu of a lane (Add at cursor / Add at playhead); preview during Play | 21 review defects, notably D1 (any change in the editor erases the collision keyframes at the next save), D2 (Once end test), D3 (per-frame error log), D5 (collision data throws from Update), D6 (unordered keyframes), D10 (PingPong is offered and plays as Once); added during verification: D22 (Update returns before base.Update when the policy stops animated sprites), D23 (the status line of the editor panel is never shown), D24 (dead save, reload, add event and validation code in the panel). Without a DepthSortable2DComponent the parts are drawn opaque even with a PSX semi-transparency mode (question for the author). Mouse and keyboard operations of the editor and the editing steps of the tutorial were not driven. Directional animations (2026-12-23) have their own engine and editor guides; the author tried the sample and the editor preview and approved them on 2026-12-23. |
| S17 | Tile maps | `tilemaps` | in use | verified | verified | verified | verified | code, build, tests, demo, manual check missing | — | suspected | [review](audits/retrodoc-review-tilemaps.md) | Tile map document of Maps/map_1_1.tileMap on a copy of Projects/RPGDemo (Hierarchy with four layers, Inspector on a selected layer, Collisions ticked); Tile map demo with the character walked to a collision outline, and during a fade (keys 1 and 2); tile map layers with different depth.role values and an entity passing in front of and behind a foreground layer; TileMapSurfaceScreenDemo and TileMap3dDemo were not launched | 22 review defects, notably three blocking ones: merged collision rectangle bound to its top-left cell (D1, fixed for breakable cells, which have one body each), first tileset only in TileCollisionManager.GetTileData (D2), auto tile on a dynamic-sort layer throws at every draw (D3); Tiled importer z_offset reaches 1 at layer 10 (D4, ADR-0241 Proposed); Tiled import limits D6, D10, D14, D15 and preview gaps D7, D16, D17; added during verification: D19 (changing ChunkTileSize after initialisation misaligns chunk marking), D20 (an auto tile ignores the flip flags of its cell), D21 (correction of D13: 128 cells per side fit in 16-bit indices, question), D22 (a refused Tiled import leaves the copied map and the files already written, with no history entry). The tile map document is read-only and was never seen on screen (two automated launches on a copy of RPGDemo ran to their time limit without a screenshot). |
| S18 | 2D backdrop layers and screen effects | `backdrop-layers-and-screen-effects` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | `sprite-rendering` (one requirement) | established | [review](audits/retrodoc-review-backdrop-layers-and-screen-effects.md) | Frozen frame actually frozen while the scene changes behind it (needs a timed capture mid-sequence); screen feedback effect applied on a step tour; screen veil fade and wipe (no demo captured); scrolling layers with a PSX semi-transparency mode (PsxBackdropLayers content, no demo uses it) | Missing texture id (D1) and missing SetConfiguration (D2) raise an exception at every update; several updates before one draw submit layers, quads and the below-UI veil several times (D3) and the scissor is read at update time (D4), both open questions. Three cellular passages depend on game data outside the repository and the MonoGame frame-rate figures of screen-effects.md section 5.2 were not read. |
| S19 | Particles | `particles` | in use | incomplete | incomplete | incomplete | incomplete | code, build, tests, demo, editor, manual check missing | — | none | [review](audits/retrodoc-review-particles.md) | Inspector scrolled to a Size Curve group and a Color Lifetime group; a Bursts group with one burst; World Viewport with a selected entity carrying a particle effect (shape wire and bounding box); the Fire Loop preview after Blend is set to Alpha | 14 review defects, notably: a Local emitter (the default, made by Add Emitter) is drawn around the world origin (D1); a .particle is loaded without validation (D2); texture failure swallowed (D3); open, thumbnail and set_property failures are silent (D4, D5, D6); Looping, Enabled, RenderMode, AlwaysVisible, SortMode.Layer and the start-gradient keys after time 0 have no runtime effect (D7, D8, D13); added during verification: D15 (an unreadable .particle or an id missing from the catalog makes InitializeWithWorld throw), D16 (the simulation space is absent from the Inspector and refused by particle.set_property), D17 (the Fire, Smoke and Magic gradients start at alpha 0; fixed in the editor presets and the demo, and no longer offered as start gradient), D18 (a version of 0 or below is refused with the message newer than supported). Clicks, folder menu, drag and drop and Save by mouse were not driven. |
| S20 | Audio | `audio` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | — | established | [review](audits/retrodoc-review-audio.md) | Mixer document with the live banner (AudioMixerAsset set in the project file) and meters moving while a sound plays; Audio panel with meters moving; sound Inspector scrolled to the Playback and Spatial groups | 12 review defects, notably D2 (six .sound keys read without a type check: one value that cannot be converted loses the sound), D3 (a play that throws an unexpected exception loses its slot), D4 (a clip that fails to load is requested again at every PlaySound), D10 (sound.set_property cannot give a sound an unlimited distance), D11 (sound.get is declared read-only but opens the panel), D12 (bounded busy wait of the game thread when the command ring is full, then the command is dropped); added during verification: D13 (SoundEmitterComponent.Load reads three more keys without a type check), D14 (sound.set_property says it is not undoable while the change enters the history, which history.undo does not reach), D15 (the status line of the sound Inspector keeps its start text after the load), D16 (the mixer faders subscribe to the allocating MGSlider event), D17 (Reload of a sound drops unsaved changes and the history without asking, question). Only the loop start of resident sounds was listened to (accepted by the author on 2026-12-23), not the other previews, the mixer, the effects or the rest of the demo. Ogg cannot stream; effects, sends, ducking, limiter, mono output, SPU and the loop point of resident sounds (ADR-0466) need the software backend; five measurements of earlier sessions stay unverified. The mixer document and the Audio panel cannot be opened by the remote control or start-up options; the live banner and the play-session lock were not seen. |
| S21 | MDEC video | `video-guide` | in use | verified | n/a | verified | n/a | code, build, tests, manual check missing | — | established | [review](audits/retrodoc-review-video-guide.md) | — | Sound never heard on a real device; no editor or encoder for the asset; container bounds gaps D1, D2; D4 is_visible on save unobserved; duplicate resolution X1; VideoSpriteComponent.Draw skips base.Draw (world-and-entities D10); benchmark figures of video.md unverified. |
| S22 | Cutscenes | `cutscenes` | in use | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | `cutscene-actions` | suspected | [review](audits/retrodoc-review-cutscenes.md) | real mouse drag of an action in the tree; typing in an Inspector field and in the Roles row; preview with Sound on; 3D preview view; Cutscene Binding component editor with roles; the `PlaySpriteAnimation` and `TintSprite` of an animated sprite seen in the sample and in the editor preview (ADR-0477); the `PlayTransformTrack` of the sample (ADR-0478); the fades of the sound sample by ear (ADR-0479) | 14 review defects, notably D1 (an unknown FadeScreen blend_mode plays as Additive), D2 (a malformed value in an action fails the whole asset load), D10 (an unknown action type is rewritten with its type only), D11 to D13 on the editor side; added during verification: D15 (the remote project.save answers saved: true when the cutscene save guard refuses the write). The label of an optional property that holds a value shows its bold markup (D21 of the materials audit). No pause member on the director. A cutscene tab cannot be opened or undone through the remote control. `TintGroup` (ADR-0436) described in the reference page, author check of its preview missing. `FadeScreen` on a game-driven clock (ADR-0434) described, author check of its demo missing. |
| S23 | Dialogue and bitmap fonts | `dialogue-and-fonts` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | none | [review](audits/retrodoc-review-dialogue-and-fonts.md) | The dialogue box open on a line and on a choice list in UIOverlayDemo; the bitmap font preview of a .fnt in the asset preview panel | 14 review defects, notably D1 (Yarn options are not connected: the runner shows nothing and the dialogue does not go on), D2 (nothing attaches DialogueService to a world or closes it on a world change; the gameplay input is not blocked by the dialogue folder), D3 (markup errors go to Debug.WriteLine only), D4 (no chain turns a .yarn into a .dialogue outside the tests); added during verification: D15 (disposing a font removes from the text engine the family of another font still held, when two .fnt share a face), D16 (the one-argument DialogueScreen constructor shows a Close button that does nothing). The dialogue box was not opened in game; PixelUiSample and TimedScreenSample were read, not launched; the Yarn Spinner and FontStashSharp libraries were not read. |
| S24 | UI screens | `ui-screens` | partial | verified | verified | verified | verified | code, build, tests, demo, editor, manual check missing | `screen-editor`, `ui-screen-commands` | none | [review](audits/retrodoc-review-ui-screens.md) | pause menu, modal dialog and projected mouse of the demos; Export PNG file dialog; close and quit save questions | 24 review defects, notably D5 (UIRoot.Dispose leaves handlers and GPU objects), D9 (silent failures), D23 (CasaDrawTransaction.Dispose does not restore the device state, open), D24 (the screen editor writes no other field of the .uiscreen envelope than world_attachments, ADR-0435; a restore from the Content Browser trash can rewrite the file names in it); added during verification: D26 (a modal screen stops the Update of the screens below, not their input), D30 (toolbox add position against the spec, question). Several Launcher and real gamepad measurements of data-driven-screens stay Unverified. `UIGamePads` was tried by the author with two real gamepads on PixelUiSample on 2026-12-23 ("manettes OK"). Not replayed in the editor: Export PNG, cut, copy, paste, duplicate, delete, move and resize, close questions, reload, keyboard undo. The options menus of data-driven-screens (ADR-0463, 2026-12-23) are proved by tests on injected inputs; the keyboard, mouse and gamepad try in PixelUiSample is missing. The rows that exchange the buttons of a player (`input_binding_rows`, ADR-0464, 2026-12-23) are proved by tests on injected inputs; the author, asked to try the BUTTONS screen of PixelUiSample with a gamepad, answered "touches OK" on 2026-12-23. The parameters of a screen (ADR-0474, 2026-12-23) are proved by tests, the PixelUiSample files included; the keyboard and two-gamepad try of BUTTONS 1 and BUTTONS 2, and the views of the editor (preview values, OpenScreen rows), are missing. The class of a screen (ADR-0480, 2026-12-23) is proved by tests with a compiled assembly; no sample uses it, and it was not seen in a running game. The assembly unloads after its screen closed (test). |
| S25 | AI: navigation and steering | `ai-navigation` | in use | verified | n/a | verified | n/a | code, build, tests, demo, manual check missing | — | suspected | [review](audits/retrodoc-review-ai-navigation.md) | — | Only the grid pathfinder with its agent and driver is used (cutscene NavigateTo, demo, tests); no engine, demo or sample code creates the steering components, and the 14 steering behaviours and the older graph and search stack have no caller; the navigation and steering components save only id, name and type; a grid built from a tile map is always at the world origin (D30, added during verification). |
| S26 | AI: decision and learning | `ai-decision` | unverified | verified | n/a | n/a | n/a | code, build, tests | — | none | [review](audits/retrodoc-review-ai-decision.md) | — | Deferred bus messages are never delivered because nothing calls DispatchDueMessages; most of AI/Algorithms has no caller and no test, with blocking defects. |
| S27 | Core utilities | `core-utilities` | partial | n/a | n/a | n/a | n/a |  | — | none | [review](audits/retrodoc-review-core-utilities.md) | — | part of the API throws `NotImplementedException` (audit, section 6.2) |
| S28 | Editor shell | `editor-shell` | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-editor-shell.md) | an open menu (File, Edit, Windows); the project launcher; the Quit question; the Editor Preferences panel | 22 review defects; D1, D3, D8 to D13, D15 and D18 touch documented gestures; added during verification: D23 (Edit > Cut and Ctrl+X outside a screen overwrite the node clipboard), D24 and D25 (the timeline allocates at each draw and at each pointer move over a track). Menus, project launcher, message boxes, Editor Preferences panel and layout save and load were not reachable by automation and are described from the code. |
| S29 | World editing | `world-editing` | in use | n/a | verified | verified | verified | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-world-editing.md) | Add Component dialog; Hierarchy context menu; Rename Entity dialog; gizmo in rotate and scale modes; Edit menu with the Undo and Redo descriptions | 20 review defects, 18 of which touch documented gestures, among them data loss in D1 (an entity that references an asset saves only its pose), D5 (child entities are not saved) and D9 (Ctrl+D, Ctrl+X, Ctrl+V and the Edit menu entries act on the last UI screen, not on entities); added during verification: D21 (no rotation around Z in the 2D view), D22 (EditorWorldOperations does not report a command refused during Play), D23 (a disabled entity keeps the hidden-entity box and stays clickable), D24 (the selection outline pass is never wired), D25 (2D drop spacing along the 3D camera axis), D26 (typing in a Rotation box of the Inspector wrote another rotation than the one shown, blocking). D4 (held Delete key) is fixed: one deletion per press. D26 is fixed: `GetYawPitchRoll` is the inverse of `CreateFromYawPitchRoll` (ADR-0403). Pointer gestures, keys, dialogs, drops from the Content Browser, the gizmo drag, Play, Pause and Pilot were not performed in the editor; the tutorial was replayed through the casa-editor command line. Component handles and spline editing were added on 2026-12-23 (ADR-0398): driven in the running editor by remote commands and in a test by a simulated mouse; the manual check is waiting for the author. The gizmo drags at grazing angles (ADR-0433, 2026-12-24) are covered by tests; the manual check is waiting for the author. |
| S30 | Play in editor | `play-in-editor-guide` | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-play-in-editor-guide.md) | the viewport while paused (Pause toggle checked) | 11 review defects, notably D1 (a world a script switches to is not cleared at Stop), D2 (the view keeps the old camera) and D8 (the edit world is not untouched by a session); added during verification: D12 (stale class summary of EditorWorldSleepService). Pause freezes only the time scale and the voices; no frame step, no remote pause. A Start that rebuilds the scripts empties the world history. Pause toggle, F5 shortcuts, fail-stop and --play-smoke were not run. |
| S31 | Content Browser | `content-browser` | in use | n/a | verified | n/a | n/a | code, build, tests, editor, manual check missing | — | none | [review](audits/retrodoc-review-content-browser.md) | Content Browser panel enlarged (the bottom tab group shows one row of cards only); Grid view with multiple selection (Ctrl + click) and the drop highlight during a drag; the Delete and Delete Items question boxes in Grid view; the preview tab of a fallback file (image, sound with Play and Stop); the Properties dialog (the automated capture showed the path of the temporary copy and was not kept) | Renames, moves and deletes do not inform open documents (D3); a failed multi-item move or copy leaves a partial state outside the history (D5); toolbar buttons have no label (D20); the Delete key in the tree offers to delete the project root (D21); in Details view the right-click menu acts on the selected row, not on the clicked one (D24). Keyboard shortcuts, copy/cut/paste, import and drag and drop were not driven in the editor. |
| S32 | Remote control and automation | `remote-control-and-automation` | in use | n/a | verified | verified | n/a | code, build, tests, editor, manual check missing | — | suspected | [review](audits/retrodoc-review-remote-control-and-automation.md) | Window title bar ending with [Remote Control]; Tools menu open with the Remote Control check box ticked | Automation exit code ignores most step failures (D1); document undo smoke on a sound leaves the .sound file edited (D2); world.create does not save the catalog (D3); read-only and destructive flags do not follow their definition (D5); diagnostics log source has no cursor (D6); MCP server not run, play.start and project.save not run. |
| S33 | Demos and sample projects | `demos-and-samples` | in use | verified | n/a | n/a | n/a | code, build, tests, demo, manual check missing | — | established | [review](audits/retrodoc-review-demos-and-samples.md) | — | Launcher reads args[0] unchecked (D1); demos depend on the current folder (D2); five sheets name another subject's page (D7) and five have none (D8); SandBoxGame draws one box and allocates in Draw (D3, D4). Sample READMEs not replayed except VideoSample; SandBoxGame not started; RPGDemo started without input (launcher and editor). |
| S34 | Repository tooling | `repo-tooling` | in use | n/a | n/a | n/a | n/a |  | — | none | [review](audits/retrodoc-review-repo-tooling.md) | — | — |
| S35 | Splines | `splines` | in use | incomplete | n/a | incomplete | n/a | code, build, tests, demo, manual check missing | `splines`, `spline-assets` (in the change `add-spline-asset`, not archived yet) | none | — | — | Added on 2026-12-23, after the retrodocumentation: no review audit and no independent verification yet. No editor document or viewport handle for a curve; keys and gamepad of the demo not tried by hand. |
| S36 | Project plugins | `project-plugins` | in use | incomplete | incomplete | n/a | incomplete | code, build, tests, demo, editor, manual check missing | `project-plugins`, `editor-extensions` (in the change `add-project-plugins`, not archived yet) | none | — | — | Added on 2026-12-23, after the retrodocumentation: no review audit and no independent verification yet. The old code can stay in memory after a reload in the editor in the cases listed in `editor/editor-plugins.md`. |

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
| Materials | S12 | `MaterialDemo` | verified: [tutorials/materials.md](tutorials/materials.md) |
| Skinned character | S14 | `Projects/SkinnedAnimationSample` | verified: [tutorials/skinned-character.md](tutorials/skinned-character.md) |
| Particles | S19 | `ParticleSystemDemo`, `ParticleModulesDemo` | verified: [tutorials/particles.md](tutorials/particles.md) |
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
- [engine/input-sequences.md](engine/input-sequences.md) — Implemented, guide.
- [editor/buttons-mapping-editor.md](editor/buttons-mapping-editor.md) — Implemented, editor guide.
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
- [engine/user-settings.md](engine/user-settings.md) — Implemented, guide of the player settings (ADR-0462), written on 2026-12-23 with the change `add-user-settings`.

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
- [engine/fog.md](engine/fog.md) — Implemented, reference; colour intensity and materials without fog (ADR-0465), manual check missing.

### S12 — Materials and shaders

- [engine/effect-file-inventory.md](engine/effect-file-inventory.md) — Implemented, reference.
- [engine/lit-detail-texture.md](engine/lit-detail-texture.md) — Implemented, linked page (to confirm).
- [engine/material-hot-reload-flow.md](engine/material-hot-reload-flow.md) — Implemented, architecture reference.
- [engine/materials-sources-of-truth.md](engine/materials-sources-of-truth.md) — Implemented, reference.
- [engine/materials-workflow.md](engine/materials-workflow.md) — Implemented, linked page.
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
- [engine/skeletal-animation.md](engine/skeletal-animation.md) — Implemented, guide (written by the retrodocumentation).
- [editor/skeletal-animation-editor.md](editor/skeletal-animation-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/skeletal-animation.md](architecture/skeletal-animation.md) — Implemented, architecture (written by the retrodocumentation).

### S15 — Sprites (pilot)

- [engine/oriented-sprites.md](engine/oriented-sprites.md) — Implemented, linked page.
- [engine/sprite-psx-semi-transparency.md](engine/sprite-psx-semi-transparency.md) — Implemented, linked page.
- [architecture/sprites.md](architecture/sprites.md) — Implemented, architecture (written by the retrodocumentation).
- [editor/sprites-editor.md](editor/sprites-editor.md) — Implemented, guide (written by the retrodocumentation).
- [engine/sprites.md](engine/sprites.md) — Implemented, guide (written by the retrodocumentation).
- [engine/static-sprite-component.md](engine/static-sprite-component.md) — Implemented, linked page.
- [tutorials/sprites.md](tutorials/sprites.md) — Implemented, tutorial (written by the retrodocumentation).

### S16 — 2D animation

- [engine/animation2d-composed-format-v1.md](engine/animation2d-composed-format-v1.md) — Implemented, architecture reference.
- [editor/animation2d_editor_casaengine-design-notes.md](editor/animation2d_editor_casaengine-design-notes.md) — Design only, design notes.
- [editor/animation2d_editor_casaengine.md](editor/animation2d_editor_casaengine.md) — Partial, linked page.
- [engine/animation2d.md](engine/animation2d.md) — Implemented, guide (written by the retrodocumentation).
- [engine/directional-animations.md](engine/directional-animations.md) — Implemented, guide.
- [editor/directional-animations-editor.md](editor/directional-animations-editor.md) — Implemented, editor guide.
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
- [engine/scrolling-layers.md](engine/scrolling-layers.md) — Implemented, architecture reference.
- [engine/backdrop-layers-and-screen-effects.md](engine/backdrop-layers-and-screen-effects.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/backdrop-layers-and-screen-effects.md](architecture/backdrop-layers-and-screen-effects.md) — Implemented, architecture (written by the retrodocumentation).

### S19 — Particles

- [engine/particle-system-features-design-notes.md](engine/particle-system-features-design-notes.md) — Design only, design notes.
- [engine/visual-effects.md](engine/visual-effects.md) — Implemented, guide; the additions of version 12 (ADR-0410, ADR-0411, ADR-0412, ADR-0414, ADR-0415) each have a sample captured on 2026-12-24, listed in [engine/demos-check-notes.md](engine/demos-check-notes.md#effect-element-samples).
- [engine/particle-system-features.md](engine/particle-system-features.md) — Partial, linked page.
- [engine/particle-system-v1-v2-migration-design-notes.md](engine/particle-system-v1-v2-migration-design-notes.md) — Design only, design notes.
- [engine/particle-system-v1-v2-migration.md](engine/particle-system-v1-v2-migration.md) — Partial, architecture reference.
- [engine/particles.md](engine/particles.md) — Partial, guide (written by the retrodocumentation).
- [editor/particles-editor.md](editor/particles-editor.md) — Implemented, guide (written by the retrodocumentation).
- [architecture/particles.md](architecture/particles.md) — Implemented, architecture (written by the retrodocumentation).

### S20 — Audio

- [engine/audio-system-design-notes.md](engine/audio-system-design-notes.md) — Design only, design notes.
- [engine/audio-system.md](engine/audio-system.md) — Partial, linked page.
- [engine/psx-spu.md](engine/psx-spu.md) — Implemented, linked page.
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

### S36 — Project plugins

- [engine/project-plugins.md](engine/project-plugins.md) — Implemented, guide (written with the feature).
- [editor/editor-plugins.md](editor/editor-plugins.md) — Implemented, guide (written with the feature).
- [tutorials/project-plugin.md](tutorials/project-plugin.md) — Implemented, tutorial.
