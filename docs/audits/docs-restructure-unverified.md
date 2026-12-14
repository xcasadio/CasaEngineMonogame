# Restructuration des documents : passages non vérifiables

Liste des passages marqués `Unverified` dans `docs/engine` et `docs/editor` à la clôture de la phase 4 de [docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md) (point ouvert O3). Chaque passage est une affirmation que le code de ce dépôt ne tranche pas : mesure faite à la main, comportement d'un dépôt ou d'un paquet extérieur, essai non rejoué. Rapport figé au 2026-11-30 ; la source à jour est `rg -n "Unverified:" docs/engine docs/editor`.

62 passages dans 26 documents.


## `docs/engine/animation-deformer-support-policy-design-notes.md`

- L10 : Unverified:** the passages below describe an Assimp-based import path. `GltfRiggedModelReader` states that non-glTF formats are converted to glTF first (`AssimpToGltfConverter`), and neither the reader nor the converter creates `MorphTarget` or `MorphClip` objects. Nothing below was found in the code.

## `docs/engine/animation2d-composed-format-v1.md`

- L110 : Unverified:** whether dropping `lane_id` on write is intentional; the code does not say.
- L134 : Unverified:** whether an older schema ever existed in this repository's history; the current code does not special-case one.

## `docs/engine/audio-system.md`

- L456 : Unverified:** les mesures citées par l'ADR-0073 (marge de 2045 ms au pire raccord mesuré, 81 trames, piste 13 de
- L731 : Unverified:** la mesure faite sur le PC de l'auteur, à 48 kHz : 22 ms de tampon (60 ms sans le `alsoft.ini`
- L740 : Unverified:** le résultat de deux passages de 60 s du mode stress (ramasse-miettes forcé toutes les 500 ms) :
- L750 : Unverified:** la valeur « environ 15,6 ms » de cette minuterie : elle dépend de la résolution de minuterie de
- L794 : Unverified:** l'offset 60 des données du WAV et sa génération par `docs/plan-e19-loop-annexe/la-1008/gen_loop_point_demo.py`

## `docs/engine/casaengine-mgui-backend.md`

- L68 : Unverified:** manual visual validation of `UIOverlayDemo`, `WorldSpaceUIDemo` and a real editor launch path: it is a human check that no file of the repository records.

## `docs/engine/cellular-layers.md`

- L156 : Unverified:** the claim of zero `ScriptTrack` cells in the shipped corpus (8360 cells measured) concerns the game's converted data, which is not in this repository.
- L166 : Unverified:** that all 92 shipped cellular layers have `Ground = true` (so the `Background` branch is unused by the corpus) concerns the game's converted data, which is not in this repository.
- L197 : Unverified:** that the converter's 8 `Cellular` fields and 16 `Cell` fields are copied 1:1 (and "up to 8 sheets per map" in §10) concerns the converter, which is not in this repository.

## `docs/engine/color-pipeline.md`

- L143 : Unverified:** the measured +0.12 ms / +5 % on the `Material system demo` is a one-off measurement on a given machine; the code does not settle it.
- L162 : Unverified:** the timings of the previous paragraph (FXAA, SSAO, clear coat, totals) are one-off measurements on one Intel UHD machine; the code does not settle them.

## `docs/engine/data-driven-screens.md`

- L104 : Unverified:** that headless-desktop measurement was not repeated and no test of `CasaEngine.Tests/UI` was found for it; `DataDrivenScreenTests.DuringAWait_AMappedProjectIgnoresItsKeys_AndTheFocusStays` and `DuringAWait_MGUIsOwnPathStops_AndTheFocusStays` cover the focus that already exists.
- L115 : Unverified:** the four Launcher runs (gaps of 0.2 to 3 ms, the values drawn) are measurements made outside the repository and were not repeated; the fixed-step counts above are the arithmetic of `ScreenEffectService.Update`, not a measurement.
- L119 : Unverified:** the 250 and 245 values and the frame counts of this popup were measured in the Launcher under a fixed step and were not repeated.
- L125 : Unverified:** the 960x540 measurement of the sample without its camera was made outside the repository and was not repeated.
- L142 : Unverified:** that pixel result is a Launcher measurement, not covered by a test and not repeated. That a `Subtractive` image saturates at 0 and keeps the destination alpha is MGUI's behaviour (MGUI ADR-0024) and lives in the submodule.
- L180 : Unverified:** the three observations below come from Launcher runs made when the feature was written and were not repeated here.
- L450 : Unverified:** the 2 quads on frame 1, then 1, are a measurement made in the Launcher (two runs per kind of step), not reproduced here; no test counts the quads. The code does show the cause: `ScreenEffectComponent.Update` submits one quad per call while the layer is `BelowUI`.
- L452 : Unverified:** the 389 and 404 ms are Launcher measurements (two runs), not reproduced; when the sound is heard has not been measured at all.
- L454 : Unverified:** the Launcher measurement with `Game.SuppressDraw` (300 Updates all at time zero) was not repeated; the `BeginDraw` case comes from reading MonoGame's IL, outside this repository, and was never run.
- L457 : Unverified:** from reading the code, never run; no test covers a text box during a wait (the gate is `UINavigationInput.IsSuspended`, which only stops the mapping's own reading).
- L461 : Unverified:** the absence of a run on a real gamepad cannot be settled from the repository. The injected-state tests do exist: `UINavigationInputTests.Suspended_TheGamepadReachesNothing_Either` and `DataDrivenScreenTests.AModalPushedOverAWait_HasTheKeyboardAndTheGamepad_AndTheListResumesWhenItCloses`.
- L463 : Unverified:** the headless-desktop observation (a key on that frame gave no focus, moved nothing, ran nothing) was made outside the test suite and is not covered by a test; the next-frame focus was never run.
- L465 : Unverified:** the observation that the focus returned to the button that opened the popup, in the sample, was not repeated. `DataDrivenScreenTests.AClosedScreen_GivesTheKeyboardBackToTheScreenBelow` covers the keyboard, not which element MGUI picks.
- L467 : Unverified:** the confirm case is covered by `XamlCommandFocusTests.TheFirstEnter_WithNothingFocusedOrHovered_AutoFocusesTheFirstButton_AndRunsItsCommand`; the direction case (focus on the first element, then on to the next) and the run without a mapping are a headless-desktop measurement with no test.
- L469 : Unverified:** the `TextBox` measurement on a headless desktop (modal or not) was not repeated. `DataDrivenScreenTests.AScreenWithoutADefaultFocus_SkipsAButtonThatCannotTakeIt` and `AScreenWithoutADefaultFocus_TakesNothing_WhenNoOtherScreenHoldsTheFocus` cover the neighbouring cases only.
- L471 : Unverified:** the dropped click is covered by `DataDrivenScreenTests.AClick_OffTheTopOfTheStack_IsDropped_EvenWhenTheScreenBecomesTopAgain`; that the click still raises the window and moves the keyboard focus is an observation with no test here.
- L474 : Unverified:** the `ComboBox` measurement (Up changed its selection, Enter opened its list) was made on a headless desktop and has no test.
- L478 : Unverified:** Launcher measurements on both kinds of step (ADR-0082) were not repeated; the second-`Update` case comes from reading the code and was never run.
- L480 : Unverified:** the windows, fade values and pixels (no channel above 8) are Launcher measurements not repeated, and the `ScreenStack` measurement of a `close_screen` from a screen not at the top has no test found by name; the cases with windows of screens below come from reading the code and were never run.
- L484 : Unverified:** the absence of a run on a real gamepad cannot be settled from the repository; repeat on injected states is covered by `UINavigationInputTests.AHeldDirection_RepeatsAfterTheDelay_ThenAtTheInterval`, the held key in the Launcher is a manual run.
- L491 : Unverified:** the two measurements on a headless desktop (mouse and key on one frame) were not repeated; `DataDrivenScreenTests.AMoveCommand_DoesNotRun_ForAFocusTheMouseGave` covers only the pointer-mode half.
- L495 : Unverified:** this is MGUI's own reading, taken from its behaviour and said to be proved on injected states; no test of this repository was found for it.
- L497 : Unverified:** `GamePadState.IsButtonDown` belongs to MonoGame, outside this repository; it was not read.
- L505 : Unverified:** never tried under this scale, and no test covers them.
- L507 : Unverified:** no `UIFontRegistry` or `fonts` handling exists in `CasaEngine.EditorServices/ScreenEditor` or `CasaEngine.Editor` (the code shows the missing hold); what the preview then displays was never run.

## `docs/engine/pbr-rendering.md`

- L126 : Unverified:** every timing in this section (wall times, ms deltas) is a one-off measurement on the development machines; the code does not settle them.
- L163 : Unverified:** the test suite is reported to abort or hang sometimes with no failing test, most often in `EntityDetailsScriptRowTests` (open point O14, cause unknown); the code does not settle it.

## `docs/engine/psx-spu.md`

- L96 : Unverified:** "with a Gaussian table supplied, all 27 comparable captures and all 39 tables match, compared outside
- L105 : Unverified:** the direction of the 8-frame gap. ADR-0084 says only that a voice muted by an end flag stops 8
- L119 : Unverified:** the reverb "may come out about half as loud as on the console". The code confirms the missing gain

## `docs/engine/rendering-2d-3d-spaces.md`

- L376 : Unverified:** the sentence on camera registration (what "enregistrement" refers to) could not be matched to a code path; `CameraComponent.IsValidDepthRange` accepts an infinite far plane and `CameraComponent.Load` reads `viewport`, but no writer was found in the camera class.

## `docs/engine/screen-effects.md`

- L231 : Unverified:** "no panel for UI screen actions" rests on ADR-0078; the only editor-side `fade_screen` code found is the asset serializer `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`.

## `docs/engine/skinned-mesh-animation.md`

- L25 : Unverified:** the claim that an older engine ignores the keys and plays the clip linearly concerns past engine versions; the current reader only reads them as above.

## `docs/engine/static-sprite-component.md`

- L72 : Unverified:** the figures below come from a capture; the code settles only that the hotspot is `SpriteData.Origin`, which `SpriteRendererComponent` uses as the quad origin.

## `docs/engine/tilemaps-gestion-profondeur.md`

- L264 : Unverified:** le document d'origine affirmait que les 483 cartes d'un portage Alundra ne portent qu'une propriete `depth.role = CollisionOnly` ; ces cartes ne sont pas dans ce depot. Le comportement garanti (un layer sans cle `depth.*` dessine a `translation.Z + zOffset`) est verifie dans `GetLayerRenderZOffset`.

## `docs/engine/video.md`

- L371 : Unverified:** the figures of this section come from that program, which is not in the repository; they cannot be reproduced from the code. `CasaEngine.Tests/Video/MdecTestEncoder.cs` only builds the synthetic frames.

## `docs/engine/yarn_spinner_integration.md`

- L121 : Unverified:** le défaut connu du pluriel français intégré à Yarn Spinner 3.2.1, cité par le document d'origine : il concerne le paquet tiers, le dépôt ne permet pas de le vérifier.

## `docs/editor/animation2d_editor_casaengine.md`

- L88 : Unverified:** le comportement réel dans l’éditeur lancé (glisser, menus, rendu de la preview, centrage), le contenu exact de chaque ligne d’état n’ont pas été exécutés ni lus en détail ; seuls les types, les clés de format, le panneau d’inspection (`Animation2dAssetInspectorPanel`, 4800 lignes, lu par parties) et la sérialisation l’ont été.

## `docs/editor/audio-mixer-panel.md`

- L56 : Unverified:** that the faders (`MGSlider`) allocate on each change and that an MGUI fix is expected; the allocation is in MGUI and was not traced.

## `docs/editor/cutscene-editor.md`

- L261 : Unverified:** the behaviour of the skeletal animation of 3D models in the preview. `GameplayExecutionPolicy` has no flag for it and no code read for this check settles it.

## `docs/editor/editor-message-boxes.md`

- L91 : Unverified:** whether text typed in a field and not yet validated counts as a change (the document says it does not, except for the cutscene and the audio mixer); not checked per panel.
- L94 : Unverified:** the behaviour of documents after `Reset Layout` / `Load Layout` stated in the next bullet was not traced in the dock host code.

## `docs/editor/gameplay-csproj-scaffolding-design-notes.md`

- L10 : Unverified:** the table describes other engines; the repository cannot confirm it.

## `docs/editor/graph_node_architecture_recommendation.md`

- L85 : Unverified:** that MGUI never depends on CasaEngine. `MGUI/MGUI.Core/MGUI.Core.csproj` has no project reference to CasaEngine, but the dependency graph of the whole submodule was not audited.

## `docs/editor/timeline-generic.md`

- L148 : Unverified:** le rendu pixel par pixel (forme exacte du losange, du bloc, de la plage), le défilement horizontal à la molette et le comportement réel de la souris et du clavier n'ont pas été exécutés ; seuls le code et les noms de tests ont été lus.

## `docs/editor/timeline_control_architecture.md`

- L99 : Unverified:** l'absence d'allocation par frame dans le dessin et la gestion des survols n'a pas été auditée. Constat lu : `TimelineViewport.DrawItems` crée un `TimelineRenderContext` à chaque dessin et résout la police à chaque dessin.

## `docs/editor/ui-screen-editor/architecture.md`

- L119 : Unverified:** la règle « l'Editor UI n'appelle pas le serializer pour muter le document » : `UIScreenPreviewPanel` et `GameEditor` instancient `UIScreenXamlParser` / `UIScreenXamlSerializer` (chargement, sauvegarde, presse-papiers de nœuds) ; aucun outil du dépôt ne vérifie la règle.

## `docs/editor/ui-screen-editor/screen-authoring-conventions.md`

- L142 : Unverified:** that an image that is entirely clipped (not collapsed) is also not updated: `MGElement.Update` calls `UpdateSelf` in the code read, and the clipped case was not settled.
