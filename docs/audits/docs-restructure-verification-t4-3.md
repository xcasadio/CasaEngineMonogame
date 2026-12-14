# Documentation restructure: verification against the code, t4-3

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| rendering-2d-3d-spaces.md | Implemented | yes | 7 | 0 | 1 |
| screen-effects.md | Implemented | yes | 6 | 0 | 1 |
| scrolling-layers.md | Implemented | yes | 3 | 0 | 0 |
| cellular-layers.md | Implemented | yes | 2 | 0 | 3 |
| perspective-camera-component.md | Implemented | yes | 1 | 0 | 0 |
| oriented-sprites.md | Implemented | yes | 1 | 0 | 0 |
| camera-behaviour-components.md | Implemented | yes | 1 | 0 | 0 |
| static-sprite-component.md | Implemented | yes | 3 | 0 | 1 |
| sprite-psx-semi-transparency.md | Implemented | yes | 1 | 0 | 0 |
| effect-quads.md | Implemented | yes | 0 | 0 | 0 |
| frozen-frame.md | Implemented | yes | 1 | 0 | 0 |

No design-notes file was needed: everything described exists in the code.

## rendering-2d-3d-spaces.md

- Corrected: `Camera2dComponent` property `Target` -> no `Target`; the camera is posed by its transform (`LocalPosition` default `(0, 0, DefaultDistance)`, `CentreOn(point)`), view = inverse of `WorldMatrixNoScale` (`Camera2dComponent.cs`).
- Corrected: `PixelSnap` "never modifies the stored Target" -> never modifies the component transform; it snaps x and y (`ComputeViewMatrix`).
- Corrected: depth window `[Target.Z - 500, Target.Z + 499]` -> relative to the centred point (`CentreOn`, `DefaultDistance`, `CameraComponent.DefaultNearPlane`).
- Corrected: layer `zOffset` table -> layer Z = `zOffset` plus the render-pass depth offset for chunked layers with depth metadata (`TileMapComponent.GetLayerRenderZOffset`).
- Corrected: dynamic sprite sort "by world Z" -> sort key when present, else world Z, then `DrawOrder` (`SpriteRendererComponent.CompareSpriteDisplayData`).
- Corrected: debug overlay "strings precomposed, no allocation" -> only the PixelPerfect line is made of constants (`PixelPerfectDiagnostics.DescribeOverlayLine`); the overlay itself builds a list of interpolated strings.
- Corrected: the `Camera3dIn2dAxisComponent` section is reduced to the current migration behaviour (loading fails with `Unknown type`, `ElementFactory`).
- Unverified: the sentence on camera "enregistrement" for an infinite far plane (no writer found in `CameraComponent`).
- History removed: "former perspective trick", removal rationale of `Camera3dIn2dAxisComponent` (recorded in ADR-0011), "since ADR-0150" narrative.

## screen-effects.md

- Corrected: cutscene action path `CasaEngine/Cutscenes/CutsceneActionCoroutineFactory.cs` -> `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`.
- Corrected: `TileMapDemo` listed as a caller of the service -> removed (no ScreenEffect use there in `CasaEngine.Demos`).
- Corrected: "no editor surface" -> `FadeScreen` and `FadeScreenFrames` are in the editor cutscene catalogue (`CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs`); no UI `fade_screen` panel found.
- Corrected: "fifth action" wording removed; `FadeScreen` start colour is the service colour at instruction creation, alpha 255, layer not set (`FadeScreenInstruction`).
- Added from code: `ignoresDepth: true` (ADR-0034), AboveUI registration conditions and `Draw` path, non-back-buffer scissor (`ScreenEffectComponent.ResolveOverlayScissor`).
- Unverified: "no editor panel for UI screen actions" (rests on ADR-0078; only the asset serializer mentions `fade_screen`).
- History removed: "V1", "now two ways", "no longer", "values of before", plan references.

## scrolling-layers.md

- Corrected: section 4 rewritten as current behaviour (`ScrollingLayerComponent.Submit`).
- Corrected: texture resolution section now states warnings, handle release and the `ResetLayerRuntimeState` call (`ScrollingLayerComponent.ResolveTextures`).
- Corrected: section 7 reworded without the old `BackdropRenderer` comparison.
- History removed: "corrects the previous policy" narrative (see Decisions without ADR), "(V1)", plan ids.

## cellular-layers.md

- Corrected: Ground/Background depth section no longer cites 86 of 132 layers and "92 shipped layers" as facts; plan ids and "before this chantier" removed.
- Corrected: section 10 no longer states "no pixel left the converter before".
- Unverified: zero `ScriptTrack` cells in the corpus (8360 cells); all 92 shipped layers `Ground = true`; converter field counts and "up to 8 sheets per map". These concern converted game data and the converter, not in this repository.
- History removed: plan references, "(V1)", task ids in headings.

## perspective-camera-component.md

- Corrected: added the `FieldOfView` clamp 0.1 .. pi - 0.1 (`PerspectiveCameraComponent.FieldOfView`).
- History removed: "What comes next" (slices 2 and 3 done).

## oriented-sprites.md

- Corrected: entity bounds count the drawable child components (`SceneComponent.ExpandByDrawableDescendants`), not all children.
- History removed: "nothing changed" for sprites without rotation; "still" in a limit.

## camera-behaviour-components.md

- Corrected: added the negative `Distance` behaviour and the defaults (distance 5, yaw pi, pitch 0) (`OrbitCameraComponent`).
- History removed: "replaced the arc ball", "equals the removed arc ball view (360 combinations)", "specified anew".

## static-sprite-component.md

- Corrected: ordering paths: the component calls the world-transform overloads of `DrawSprite` (with sort key, or blend mode and `DrawOrder`), not the old key-less scissor overloads (`StaticSpriteComponent.Submit`).
- Corrected: copy constructor also carries `DrawOrder`; editor saves `color`, `blend_mode`, `draw_order` only when not default (`EditorEntityJsonSerializer`).
- Corrected: "2D camera centred on its target" -> centred on the posed point (ADR-0150); cutscene doc anchor `...-adr-0090` -> `...-adr-0129` (heading in the cutscene doc).
- Unverified: the figures of the "2D convention" section come from a capture.
- History removed: "fields added by", "former behaviour", "used to be left to the sort", "same calls as before".

## sprite-psx-semi-transparency.md

- Confirmed: modes, key `psx_semi_transparency`, alpha windows, `DrawPsxQuad`, `PsxQuad.fx`, tests.
- Corrected: queue capacity wording (`NbSprites` is the initial size).
- History removed: "existing files keep their bytes", "as before", the removed demos and commit ids (the "Demos" section became "Tests"); no demo source references `CasaEngine.Demos/Content/PsxBackdropLayers`.

## effect-quads.md

- Confirmed: service members, component behaviour, `ComponentUpdateOrder.EffectQuads`.
- History removed: "Demo and proof" section (removed demo, commit and parent-repository script) replaced by "Tests"; "E19.g G2e" id.

## frozen-frame.md

- Corrected: sentence on target freeing made explicit (both targets freed on `Dispose`); "a later change adds fill colour, slices or iris" removed (not in the code).
- History removed: "render path is the one of before", task id in the title.

## Decisions without ADR

- Scrolling layers, Z policy of a `Background` layer (`ScrollingLayerConfiguration.BackgroundDepth`, default 1; `ScrollingLayerComponent.Submit` and `CellularLayerComponent.Submit` place it at `cameraTarget.Z - BackgroundDepth`). `rg BackgroundDepth docs/decisions` finds only an unrelated depth pre-pass constant. Full removed text (section 4 of `scrolling-layers.md`; the current behaviour is kept in the document):

  > A `RenderPass2D.Background` layer is submitted at `cameraTarget.Z - configuration.BackgroundDepth` (`ScrollingLayerConfiguration.BackgroundDepth`, default 1 - Alundra's camera target Z is 0, so a background layer lands at z = -1). Every other pass, and the tint quad, stay at `cameraTarget.Z` - and so does the full-screen fade (`ScreenEffectComponent.SubmitOverlay`, `cameraPosition.Z`), the camera's own depth being the one value both components read it from.
  >
  > This corrects the previous policy - z = 0 for every quad, exactly like the retired `BackdropRenderer` (`:418`, `:467`) - which the original E9.b measurement (map 321, `scratchpad/port-321-before-a/b.png`) had judged correct because it only examined the *empty sky* above the arena floor: clouds were visible there and never in front of the floor's lower half, so the floor appeared to win the tie unconditionally. Slice E9.c measured further and found map 321's topmost bone row (`Render_0`, z_offset 0.0, rows 13-19) is drawn through `SpriteRendererComponent.DrawStaticBatch`'s IMMEDIATE static batch during `World.Draw`, i.e. BEFORE the sprite queue (backdrop included) is flushed - at equal depth (`LessEqual` + depth write), the *later*-drawn quad wins, and the backdrop is queued and flushed after the static batch. So a Background layer at z = 0 overpainted that topmost bone row all along, cloud cutting cleanly at the row where the bone's silhouette changes - invisible against an empty sky, visible only where a static tile shares the same world Z.
  >
  > The original itself places `Ground = false` layers at `-0x10000000 + order` (`GraphicManager.cs:825-826`) - behind every floor, wall and entity, never at equal depth. In this engine a smaller world Z is FARTHER from the camera, so receding a Background layer to `cameraTarget.Z - BackgroundDepth` makes its depth write lose against both the static tile batch (world Z 0, drawn first) and the sorted overlay (also world Z 0, drawn after within the same flush) - while still being correctly REJECTED nowhere it shouldn't, since nothing else writes a farther depth. The full-screen fade (`RenderPass2D.ScreenEffects`, z = `cameraPosition.Z`, the camera depth) still covers everything, as it did before.

- Screen effects: the overlay view size is `(Viewport.Width / Zoom, Viewport.Height / Zoom)` in world units (`ScreenEffectComponent.TryGetCameraViewSize`), falling back to the screen size in pixels. It is kept in the document; `rg "TryGetCameraViewSize|D-E9b-12" docs/decisions` is empty. It is a rendering behaviour rather than an API or format decision; the main session decides whether it needs an ADR.

## Index lines

Not needed: no new file. The `Summary` of each header is self-sufficient.

## Check

`bash Tools/check-docs.sh --strict --only <the 11 documents>`: `# violations: 0` (no BROKEN-LINK, no NO-HEADER). Run before this report was written.
