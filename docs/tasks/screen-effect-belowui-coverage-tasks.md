# Plan agent IA — Voile d'écran `BelowUI` en espace écran sous toute caméra

« **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

Plan d'un chantier moteur (rendu) : un effet d'écran de la couche `ScreenEffectLayer.BelowUI` (fondu de couleur, flash additif, volet) couvre **toute la vue sous toute caméra**, 2D ou en perspective, quelle que soit sa pose, dessiné en **espace écran** après toute la scène 3D, particules comprises, et avant l'interface. ADR : **ADR-0391** (ADR-0364 était réservée ; les ADR locales du moteur ont été décalées de +27 par l'intégration d'`origin` du 2026-12-23, numéro donné par le coordinateur ; les ADR d'`origin` 0319 à 0345 gardent leur numéro).

Besoin, décrit de façon générique d'après la demande du coordinateur du 2026-12-23 : un jeu à caméra en perspective joue un flash ou un fondu sous l'interface ; aujourd'hui ce voile est un rectangle du monde, projeté par la caméra, et ne couvre la vue que pour certaines poses (note « Couverture de `BelowUI` aujourd'hui » du plan `screen-fade-game-clock-tasks.md`, branche `chantier/screen-fade-game-clock`, et point O1 de [screen-effect-perspective-camera-tasks.md](screen-effect-perspective-camera-tasks.md)).

**État : approuvé par le coordinateur en l'absence de l'auteur, 2026-12-23, sur SCREEN-EFFECT-BELOWUI-PV.** La vérification indépendante du plan (SCREEN-EFFECT-BELOWUI-PV, commit du plan `7918b5717`) a rendu « APPROVE avec réserves » ; les réserves R1 à R7 sont appliquées dans ce fichier telles qu'écrites ; O1 à O6 sont pris à leur recommandation (O1 en A avec le fait corrigé de R1, O5 seulement si le protocole de R4 mesure un écart). Le lancement est donné par la même approbation ; exécution dans l'ordre du plan.

**État depuis le 2026-12-23 : amendé par la décision de l'auteur sur R1 (ci-dessous), en attente d'une nouvelle vérification indépendante.** O7 à O10 sont répondus le 2026-12-23 (« Points ouverts ») ; le plan amendé passe par une courte revérification avant T0.3. Cette revérification (SCREEN-EFFECT-BELOWUI-PV2) a rendu « APPROVE avec réserves P1 à P8 » ; le coordinateur a approuvé l'amendement le 2026-12-23 avec les huit réserves appliquées telles qu'écrites (section « Réserves de PV2 » ci-dessous). Le `main` intégré est posé (`977287a20`, message du coordinateur du 2026-12-23, ADR-0391) : exécution reprise à T0.3, dans l'ordre du plan, jusqu'à la recette T2.1. T0.1 et T0.2 sont faits (caractérisation, inchangée par la décision). Aucune tâche à partir de T0.3 ne démarre avant la vérification du plan amendé et l'accord du coordinateur. Ce qui suit dans ce fichier est le plan amendé ; là où un passage d'avant l'amendement contredit la section « Décision de l'auteur », la section l'emporte.

## Décision de l'auteur du 2026-12-23 sur R1 (ordre explicite des couches d'écran)

Transmise par le coordinateur le 2026-12-23, texte cité mot pour mot :

> « The author is back and decided on R1 (2026-12-23): explicit sort order, as in Godot (CanvasLayer.layer) or Unity (sortingOrder). Screen-space layers (the BelowUI veil, the screen-space 2D layer of Renderer2DComponent, the UI) get an editable order. By default the veil sits above the scene and below the UI, and a screen-space 2D layer chooses above or below the veil; the existing demos keep their current look. This replaces 'O1 A with Renderer2D veiled' and 'a HUD above a fade goes through UIView' as the rule. »

Et, du même jour, sur les cutscenes :

> « The author decided (2026-12-23) that WaitFrames, FadeScreenFrames and every other frame-counted cutscene action or key will be removed from the engine: sequences work in seconds, as in modern engines. An engine plan (chantier/cutscene-seconds) is being written; old files will be upgraded on load, and the game converter will write seconds in a separate game plan. Do not add new uses of frame-counted actions or keys in your work; where you need one now, use the seconds-based form if it exists, else keep the existing use unchanged and list it in your report. »

Références modernes : `CanvasLayer.layer` de Godot (https://docs.godotengine.org/en/latest/classes/class_canvaslayer.html : la scène 2D par défaut est à 0, une couche d'indice plus haut est dessinée au-dessus) ; `Canvas.sortingOrder` d'Unity (https://docs.unity3d.com/ScriptReference/Canvas-sortingOrder.html : un entier, un canvas d'ordre plus haut est dessiné au-dessus des canvas d'ordre plus bas de la même couche de tri).

Ce que la décision change dans ce plan :

- **Remplacé** : « option A avec la file de `Renderer2DComponent` voilée sous une caméra qui n'est pas 2D » (ancien O1, D2) et « un HUD au-dessus d'un fondu passe par `UIView` » (R1, ancien écart d'« Équivalent moderne »). La règle devient : les couches d'écran d'une vue sont triées par un **ordre explicite**, entier, modifiable.
- **Gardé** : la place de la phase (option A, dans la composition de la vue, après la scène, après le tonemap pour un pipeline à phase de scène, R3) ; la vue active seulement (O3) ; le chemin 2D d'aujourd'hui pour le cas par défaut (O2) ; la correction d'`AboveUI` mesurée (O5, écart mesuré en T0.1) ; la démo nouvelle (O6).
- **Ajouté** : un ordre par couche d'écran et ses valeurs par défaut, le passage de la file de `Renderer2DComponent` dans cette phase, une clé optionnelle d'ordre sur l'action d'écran UI `fade_screen`, les tests, la migration (aucune : contenu existant inchangé), la doc, le texte de l'ADR-0391.
- **Cutscenes** : aucune clé n'est ajoutée à `FadeScreenFrames` (action comptée en images). L'action en secondes `FadeScreen` n'a pas de clé `layer` aujourd'hui (`FadeScreenCutsceneActionData.cs`). L'ordre du voile dans une cutscene est donc renvoyé au plan `chantier/cutscene-seconds` (O8). Usage compté en images : l'état `wipe` de la démo de T0.1 et le test du volet de T0.2 appelaient `ScreenEffectService.StartFadeFrames` à 0 image, seule API de volet sur la base `0dbbce38d`. Le `main` intégré a une surcharge de volet en secondes de `StartFade` et marque `StartFadeFrames` `[Obsolete]` (P1) : T0.3 a remplacé ces deux usages, et ce chantier ne dépend plus d'aucune API comptée en images (attendu par `chantier/cutscene-seconds`).

Réserves de PV2, appliquées le 2026-12-23 telles qu'écrites (rapport du vérificateur, approbation du coordinateur) :

- **P1** : la base `0dbbce38d` est dépassée par l'intégration d'`origin` (lu sur `origin/main` `2a872be57`, numéros d'ADR d'`origin`) : voile masqué dans `ScreenEffectComponent` (`SubmitMaskedOverlay`, ADR-0343), surcharge de volet **en secondes** de `StartFade` (`ScreenEffectService.cs:263`), `StartFadeFrames` en `[Obsolete]` (`:386-402`, ADR-0341), vues en deux résolutions `LayeredIntegerFit` (ADR-0333, caméra en perspective obligatoire, pipeline `Legacy` forcé, `RenderPipeline.cs:785-793`), `fade_screen` changé dans `GameManager`. Tâche T0.3 ajoutée (fusion avant tout code) ; contrat de T1.3 étendu au masque ; les deux usages de `StartFadeFrames` (état `wipe` de la démo, test du volet de T0.2) passent à la surcharge en secondes.
- **P2** : la règle d'O7 vaut pour toute couche d'écran de la vue active, interface comprise, pas seulement pour la couche 2D.
- **P3** : la couche 2D est inscrite sur chaque vue et vidée par la première qui la compose ; un service de composition fourni par l'hôte qui n'appelle pas la phase ne laisse pas la file grossir (garde-fou).
- **P4** : l'éditeur hérite de `Renderer2DComponent` par `HostedEditorGameAdapter` : comportement écrit.
- **P5** : un `fade_screen` sans `sort_order` pose `SortOrder` à null.
- **P6** : le changement d'image d'`AboveUI` en `LinearHdr` (O5) et celui du voile `BelowUI` sous caméra en perspective sont des exceptions nommées, montrées à la recette.
- **P7** : renvois de tâches corrigés après la renumérotation.
- **P8** : ordre égal entre deux couches d'écran : non garanti, avertissement, ordres distincts à utiliser.

Réserves appliquées (première vérification, SCREEN-EFFECT-BELOWUI-PV) :

- **R1** : `Renderer2DComponent` est une couche 2D en espace écran (`SpriteBatch.Begin` sans matrice, `Renderer2DComponent.cs:142-147`), citée par 18 fichiers de démos et par `NavigationDebugDraw2D`. Sous une caméra qui n'est pas 2D, l'option A voile ce que sa **file** contient (`DrawSprite`, `DrawText`, `DrawLine`, vidés dans le pipeline) ; l'écart est écrit dans « Équivalent moderne », dans O1 et dans l'ADR-0391 : un HUD qui doit rester au-dessus d'un fondu passe par `UIView`. T0.1 et T1.5 (ancien T1.3, renvoi corrigé, P7) ont un repère « trace `Renderer2DComponent` en haut à gauche ». **Remplacé par la décision de l'auteur du 2026-12-23** (ordre explicite des couches d'écran, section plus haut) : la file n'est plus voilée par défaut et « un HUD passe par `UIView` » n'est plus la règle ; le repère reste (T0.1, T1.5).
  - **Précision de l'exécutant, 2026-12-23, lue dans le code** : seuls `ColorPipelineDemo.cs:546` (`DrawText`) et `NavigationDebugDraw2D` passent par la file. Les 17 autres fichiers de démos, dont `CutsceneManualClockDemo.cs:243-262`, `CutsceneCameraShotDemo.cs:192-213` et `AnimationBlendDemo.Hud.cs:20-98`, dessinent leur trace avec `Renderer2DComponent.SpriteBatch` dans `Demo.PostDraw`, appelé par `DemosGame.AfterRenderPipeline` (`CasaEngine.Demos/DemosGame.cs:641-649`), lui-même appelé après `RenderPipeline.Render` (`CasaEngine/Framework/Application/CasaEngineGame.cs:879-884`), donc après l'interface : ces traces ne sont voilées ni aujourd'hui ni après ce chantier. La démo de T0.1 porte les deux repères (trace en file, trace en `PostDraw`) pour le mesurer.
- **R2** : `FrozenFrameDemo` dessine son voile en `AboveUI` (`FrozenFrameDemo.cs:205-206`) : il ne prouve pas l'identité du chemin 2D `BelowUI`. Référence 2D `BelowUI` : `TileMapDemo` et l'état `ortho2d` ; `FrozenFrameDemo` reste une non-régression d'`AboveUI` et de l'image figée.
- **R3** : « après le tonemap » ne vaut que pour un pipeline `IScenePhaseViewPipeline` avec `SupportsScenePhase` (`RenderPipeline.cs:1135-1136`). `OverlayViewPipeline` (éditeur) ne l'implémente pas : en `LinearHdr` son `Compose` tourne dans la cible HDR, le voile y est tonemappé comme l'interface et doit garder `LinearColorActive` ; il passe aussi au-dessus de la grille et des gizmos. Limites écrites dans T1.3, l'ADR et la doc (renvoi corrigé, P7).
- **R4** : effet de couleur intermédiaire `tint` (128, 64, 192), alpha 255, `AlphaBlend`, en `BelowUI` et en `AboveUI`, en `Legacy` et en `LinearHdr`, et un flash avec bloom actif, pour mesurer la courbe et le bloom (0 et 1 sont invariants par `pow(c, 2.2)`).
- **R5** : l'allocation se mesure par un test sans périphérique (inscription, `Compose`, `SubmitOverlay` avec une texture explicite, patron de `ScreenEffectComponentViewSizeTests`) et dans la démo (`GC.GetAllocatedBytesForCurrentThread` autour de N images avec le voile actif).
- **R6** : en `split`, critère écrit : la vue non active n'est pas voilée (repère dans cette vue).
- **R7** : « fondu du son couplé au voile » ajouté au hors périmètre.

**Dépendance.** La branche `chantier/screen-fade-game-clock` attend ce chantier : ses tâches T1.5 (démo du flash sous un directeur à horloge du jeu, caméra en perspective) et T1.6 (recette sur captures) sont ⚠️ bloquées par son point O11 jusqu'à la fusion de ce plan-ci. Ordre de fusion : voir « Ordre de fusion » en fin de plan.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer :

- une **caractérisation** du comportement d'aujourd'hui, sur captures prises par le moteur lui-même (aucune entrée synthétique) dans une démo dédiée : caméra en perspective à plusieurs poses, caméra 2D, pipeline `Legacy` et `LinearHdr`, avec une mesure chiffrée de la part de la vue couverte et de ce qui passe au-dessus du voile ;
- sous une vue dont la caméra n'est pas une `Camera2dComponent`, le voile `BelowUI` **dessiné en espace écran**, dans un repère qui couvre le rectangle de la vue, à son ordre dans la phase des couches d'écran de la vue (amendement du 2026-12-23 : après la scène, les particules, les lignes 3D et les reflets d'objectif ; par défaut sous la couche 2D de `Renderer2DComponent` et sous l'interface), en couleurs d'affichage dans le pipeline HDR ;
- un **ordre explicite et modifiable** des couches d'écran (voile, couche 2D de `Renderer2DComponent`, interface), avec des valeurs par défaut qui gardent l'aspect d'aujourd'hui, et une clé optionnelle d'ordre sur l'action d'écran UI `fade_screen` ;
- la **zone d'un volet** (`Coverage`, `WipeEdge`, `GetCoveredArea`) et une **image** (`SetOverlayPicture`) calculées sur le rectangle de la vue, en pixels de sa cible ;
- sous une caméra 2D, un rendu **identique au pixel** à celui d'aujourd'hui (chemin inchangé, O2), prouvé par captures avant et après ;
- **aucune allocation** par image une fois l'effet actif, prouvée par test ;
- les **tests**, la **démo**, la correction de la documentation (`docs/engine/screen-effects.md:272` et §3), l'**ADR-0391**, la **recette de l'auteur sur captures** et une **vérification indépendante**.

Les actions de cutscene, la couche `AboveUI` (sauf O5) et le chemin 2D par défaut ne changent pas ; `ScreenEffectService` gagne seulement `SortOrder` et l'action UI `fade_screen` une clé optionnelle (amendement du 2026-12-23, D7). Le reste est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-23, `main` local `0dbbce38d`)

Lu dans le worktree `D:/development/repo/CasaEngineMonogame-belowui-coverage`, branche `chantier/screen-effect-belowui-coverage`, créée depuis `0dbbce38d` (égal à `main` local). Aucune modification préexistante dans l'arbre de travail. Les sous-modules `MGUI` et `NvgSharp` du worktree ne sont pas initialisés (à faire en T0.1, aux commits pointés, avant le premier build).

### Le voile `BelowUI` aujourd'hui

- `ScreenEffectComponent.Update` (`CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs:100-130`) avance le service, puis, en `BelowUI`, met en file **un** quad dans le `SpriteRendererComponent` partagé : caméra lue sur `ViewManager.ActiveView.Camera as Camera2dComponent` (`:108`), centre `ResolveOverlayCentre` (`:239-249`), taille `TryGetCameraViewSize` (`Viewport / Zoom`, `:251-263`) ou, à défaut, `ScreenSizeWidth`/`ScreenSizeHeight` (`:113-122`), ciseau `ResolveOverlayScissor` (`:124-125`, `:271-272`).
- `SubmitOverlay` (`:312-354`) soumet le quad à la passe `RenderPass2D.ScreenEffects` = 750 (`CasaEngine/Framework/Rendering/Depth/RenderPass2D.cs`), entre `Effects` = 500 et `UI` = 1000, avec `ignoresDepth: true` (ADR-0034). La zone d'un volet est `GetCoveredArea` en unités de la taille passée.
- **Caméra 2D** : le quad couvre la vue (zone d'un volet à part), dessiné par le `Flush` du renderer de sprites avec le cadre de la vue.
- **Caméra qui n'est pas 2D** (`PerspectiveCameraComponent`) : `camera` vaut null, le centre est l'origine du monde et la taille celle de l'écran en pixels prise pour des unités du monde. Le quad est un rectangle du plan z = 0, projeté par la caméra : sa couverture dépend de la pose (lu dans le code, non mesuré ; la mesure est l'objet de T0.1). `docs/engine/screen-effects.md:272` dit « covers only a part of the screen under a perspective camera ». Le plan [screen-effect-perspective-camera-tasks.md](screen-effect-perspective-camera-tasks.md) a mesuré, pour `AboveUI` avant sa correction, une fenêtre 960 × 672 couverte seulement sur x 275-668, y 230-425 ; il laisse `BelowUI` en O1.
- **Une seule soumission par image**, consommée par le premier `Flush` du renderer de sprites : `RenderPipeline.Render` rend d'abord les vues à cible propre, puis celles du back buffer (`CasaEngine/Framework/Rendering/RenderPipeline.cs:384-387`), et `SpriteRendererComponent.Flush` vide sa file (`SpriteRendererComponent.cs:230-260`). Avec plusieurs vues, le voile `BelowUI` irait donc à la première vue rendue, pas forcément à la vue active (lu, **à mesurer** en T0.1).

### Ordre de dessin d'une vue

- Liste des renderers (`CasaEngine/Framework/Application/CasaEngineGame.cs:555-565`) : `ViewBackgroundRendererComponent`, `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent`, `SpriteRendererComponent` (voile `BelowUI` à la passe 750), `ParticleRendererComponent`, `Line3dRendererComponent`, `LensFlareRendererComponent`, `Renderer2DComponent`.
- **`Legacy`** : `DefaultViewPipeline.RenderView` fait `World.Draw`, vide les renderers dans cet ordre (la file des maillages transparents après le dernier renderer de maillages, `DefaultViewPipeline.cs:104-230`), puis `IUICompositionService.Compose`.
- **`LinearHdr`** (`RenderPipeline.RenderHdrView`, `:1123-1233`) : la scène va dans une cible HDR, `IPostTonemapRenderer` exclus (reflets d'objectif et `Renderer2DComponent`) ; puis SSAO, bloom, tonemap (ou tonemap puis FXAA), puis `FlushPostTonemapRenderers` (`:1267-1281`) sur la destination en couleurs d'affichage, puis `Compose`. Le voile `BelowUI` d'aujourd'hui est donc **dans la cible HDR** : il passe par le bloom et la courbe de tonemap (lu, effet sur la couleur **à mesurer** en T0.1).
- `DefaultUICompositionService.Compose` (`CasaEngine/Framework/Rendering/DefaultUICompositionService.cs:13-22`) : `view.UIView?.Draw()`, puis les `IPostUIOverlay` de la vue dans l'ordre (`RenderView.RegisterPostUIOverlay`, liste préallouée de capacité 4, insertion stable par ordre, `RenderView.cs:168-227` ; `PostUIOverlayOrder.FrozenFrame` = -100, `Default` = 0). Les trois pipelines de vue passent par ce `Compose` (ADR-0033 ; `OverlayViewPipeline.RenderUIOverlay`, `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:154-162`, après la grille, les gizmos et les surcouches de l'éditeur).
- Après la vue : passe plein écran à historique (ADR-0288, ADR-0289 ; « after the interface, the overlays and the veil »), copie vers le back buffer, présentateur (ADR-0294 pour la portée `Window`).

### Le voile `AboveUI` (référence du repère d'écran)

- En `AboveUI`, le composant s'inscrit comme `IPostUIOverlay` sur la vue active tant que l'effet est actif (`UpdateAboveUIRegistration`, `:147-163`) ; `Draw` (`:175-210`) soumet le quad puis vide le renderer de sprites tout de suite. Sans caméra 2D, il le vide avec `ResolveScreenSpaceFrame` (`:219-229`) : projection orthographique de la taille passée, vue depuis `Camera2dComponent.DefaultDistance` devant l'origine ; viewport, environnement, éclairage, ombres, IBL et profondeur de scène du cadre gardés. Test : `ScreenEffectComponentViewSizeTests.ResolveScreenSpaceFrame_MapsTheOverlayQuadToTheWholeViewport` (`CasaEngine.Tests/Rendering/ScreenEffects/ScreenEffectComponentViewSizeTests.cs:40`).
- Deux points lus, **à mesurer** en T0.1 (O5) : sans caméra 2D, la taille passée est `ScreenSizeWidth`/`ScreenSizeHeight` (`:186-192`), pas le rectangle de la vue (une vue partagée ou à cible de résolution virtuelle a un autre rectangle) ; et le cadre garde `Environment.LinearColorActive`, que `SpriteRendererComponent.Flush` lit (`:251`, `PoseColorPipeline`, `:270`) alors que le voile est dessiné après le tonemap, sur une destination en couleurs d'affichage.

### Sur le `main` intégré (`977287a20`, lu en T0.3)

- **Voile masqué** (ADR-0343 d'`origin`) : `ScreenEffectService.Mask` (`ScreenTransitionMask`, texture et source), `MaskSoftness`, `MaskInvert`, posés par la surcharge masquée de `StartFade` ; `Coverage` est alors l'avance du masque. `ScreenEffectComponent.SubmitOverlay` passe par `SubmitMaskedOverlay` quand `Mask` n'est pas null : la source du masque étirée sur **toute la vue** (taille passée), placée comme le voile plein, par `SpriteRendererComponent.DrawScreenTransitionMask`, à la passe 750, même ciseau. Le voile en espace écran de T1.3 appelle `SubmitOverlay` avec la taille de la vue : le masque suit sans code propre.
- **Volet en secondes** : `StartFade(…, durationSeconds, blend, edge, fromCoverage, toCoverage)` (ADR-0340 d'`origin`) ; `StartFadeFrames` est `[Obsolete]` (ADR-0341 d'`origin`). La démo et le test de T0.2 passent à la surcharge en secondes (durée 0).
- **Vue en deux résolutions** (`LayeredIntegerFit`, ADR-0333 d'`origin`) : un **quatrième** pipeline de vue, `LayeredViewPipeline` (`CasaEngine/Framework/Rendering/LayeredViewPipeline.cs`). Caméra en perspective obligatoire (`VirtualResolutionRuntime.ThrowIfLayeredCameraIsNotPerspective`), pipeline de couleur `Legacy` forcé (`RenderPipeline.cs:789-797`). Ordre : passe 2D dans une cible à la taille virtuelle (fond et sprites qui écrivent la profondeur), composition dans la cible native, passe 3D native par `DefaultViewPipeline.FlushRenderers` sur tous les renderers sauf le fond (donc `Renderer2DComponent` en dernier, et les entrées `IgnoresDepth` du renderer de sprites, dont le voile d'aujourd'hui), puis `Compose` dans la cible native avec le cadre natif. La phase des couches d'écran tombe donc dans la cible native, au rectangle natif de la vue, après la passe 3D : même place que pour `DefaultViewPipeline`, la couche 2D garde son ordre, et le voile couvre la vue native. Aucune limite propre à ce mode.
- **`GameManager.StartScreenFade`** (`GameManager.cs:501-508`) : pose `Layer`, puis `StartFade` en secondes ; aucun masque n'est passé par `fade_screen`. T1.4 y ajoute `SortOrder` avant `Layer` (P5).
- Les pipelines de vue qui passent par `Compose` sont donc quatre : `DefaultViewPipeline`, le chemin HDR de `RenderPipeline`, `OverlayViewPipeline` (éditeur) et `LayeredViewPipeline`.

### Démos et captures

- Capture par le moteur lui-même : `CASAENGINE_START_DEMO` (titre), `CASAENGINE_CAPTURE_SCREENSHOT_PATH` et `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS` (`docs/engine/demos-main-menu.md:142-146`) ; `CASAENGINE_DEMO_COLOR_PIPELINE=LinearHdr` met n'importe quelle démo en HDR (`docs/engine/color-pipeline.md:127`). Patron de relevé de pixels : `FrozenFrameDemo` lit le back buffer et écrit un rapport et des PNG sous `CASAENGINE_DEMO_PIXELS_PATH` (`CasaEngine.Demos/Demos/FrozenFrameDemo.cs:428-447`).
- Démo 2D qui montre un voile `BelowUI` : `TileMapDemo` (`CASAENGINE_TILEMAP_FADE_SMOKE_LAYER=BelowUI`, `CasaEngine.Demos/Demos/TileMapDemo.cs:270-290`). `FrozenFrameDemo` dessine son voile soustractif en `AboveUI` (`:205-206`) : c'est une non-régression d'`AboveUI` et de l'image figée, pas du chemin 2D `BelowUI` (R2).
- `Renderer2DComponent` est une couche 2D en espace écran (`SpriteBatch.Begin` sans matrice de transformation, `Renderer2DComponent.cs:142-147`), utilisée comme trace ou HUD par 18 démos (par exemple `CutsceneCameraShotDemo.cs:194-213`, `AnimationBlendDemo.Hud.cs:22-98`, `CutsceneManualClockDemo`) et par `NavigationDebugDraw2D` (R1). Aucune démo ne montre un voile `BelowUI` sous une caméra en perspective ; l'aperçu des cutscenes de l'éditeur dessine son propre voile (`CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs`), pas celui-ci.

## Équivalent moderne

Les trois moteurs dessinent un fondu de caméra comme une **passe d'écran** de la vue, indépendante de la pose de la caméra, après la scène et sous l'interface :

- **Unity (URP).** Un *Full Screen Pass Renderer Feature* dessine un matériau plein écran sur la caméra, à un point d'injection fixe, par défaut après le post-traitement (https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/renderer-features/renderer-feature-full-screen-pass.html) ; ou un `Canvas` en *Screen Space - Overlay*, posé sur la scène et dimensionné à l'écran (https://docs.unity3d.com/kr/2018.3/Manual/UICanvas.html), trié sous le canvas du HUD.
- **Unreal.** `APlayerCameraManager::SetManualCameraFade` (https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/APlayerCameraManager/SetManualCameraFade) pose une quantité de fondu, une couleur et un fondu du son par caméra de joueur, sans rampe propre, jusqu'à `StopCameraFade` ; le fondu s'applique à l'image de la caméra, et les widgets UMG sont dessinés par-dessus (énoncé du besoin, non relu dans la documentation d'Epic).
- **Godot.** Un `ColorRect` plein écran dans un `CanvasLayer` : la scène 2D par défaut est à l'indice 0, une couche positive est dessinée au-dessus, et les HUD utilisent en général des couches positives (https://docs.godotengine.org/en/latest/classes/class_canvaslayer.html). Un voile sur une couche inférieure à celle du HUD est donc en espace écran, sur la scène et sous le HUD, quelle que soit la caméra.

Ce que le moteur fait donc : le voile `BelowUI` d'une vue sans caméra 2D est une **surcouche d'écran de la vue**, dessinée dans un repère qui couvre le rectangle de la vue, à une place fixe du rendu de la vue (après la scène, avant l'interface). On ne reproduit ni une primitive de la plateforme d'origine ni un rectangle du monde. Aucun contournement n'est demandé au jeu : il garde `ScreenEffectService` et `ScreenEffectLayer.BelowUI` tels quels.

**Écart assumé (O2)** : sous une caméra 2D, le voile garde son chemin d'aujourd'hui (quad du monde à la passe 750, dans la file des sprites) pour rester identique au pixel ; il y est donc sous les particules, les lignes 3D, les reflets d'objectif et `Renderer2DComponent`, et dans la cible HDR en `LinearHdr`. L'unification des deux chemins est un chantier à part, à décider sur les captures de T0.1.

~~Écart assumé (O1, R1)~~ **remplacé par la décision de l'auteur du 2026-12-23** : les couches d'écran d'une vue (le voile, la couche 2D en espace écran de `Renderer2DComponent`, l'interface) portent chacune un **ordre explicite**, comme `CanvasLayer.layer` (Godot) ou `Canvas.sortingOrder` (Unity) ; la plus haute est dessinée au-dessus. Par défaut le voile est au-dessus de la scène et sous l'interface, la couche 2D au-dessus du voile (l'aspect d'aujourd'hui, mesuré en T0.1) ; un jeu qui veut sa couche 2D sous le voile lui donne un ordre plus bas, sans contournement. Ce qu'un jeu dessine après le pipeline (par exemple `Demo.PostDraw` des démos) n'est pas une couche de la vue et n'est voilé dans aucun cas.

**Limite (R3)** : la place « après le tonemap » ne vaut que pour un pipeline de vue qui sépare la scène de l'interface (`IScenePhaseViewPipeline`, `SupportsScenePhase`, `RenderPipeline.cs:1135-1136`). Les vues de l'éditeur (`OverlayViewPipeline`, qui ne l'implémente pas) composent leur interface dans la cible HDR en `LinearHdr` : le voile y est tonemappé comme leur interface, et il passe au-dessus de la grille et des gizmos (`OverlayViewPipeline.RenderUIOverlay`, `:154-162`), comme le voile `AboveUI` aujourd'hui.

**Exceptions nommées à « les démos existantes gardent leur aspect » (P6)**, voulues, montrées à la recette T2.1 et soumises à l'accord de l'auteur sur chaque différence :

1. **Voile `AboveUI` en `LinearHdr`, caméra 2D comprise (O5)** : la couleur aujourd'hui décodée deux fois devient la couleur demandée ; `tintabove` passe de (56, 12, 136) à (128, 64, 192) (mesure de T0.1).
2. **Voile `BelowUI` sous une caméra qui n'est pas 2D** : il couvre toute la vue (au lieu d'une part qui dépend de la pose), passe au-dessus des particules et des lignes 3D, et en `LinearHdr` sort de la cible HDR : `tint` passe de (154, 60, 208) à (128, 64, 192), sans courbe ni bloom.

## Options

### A. Une phase « avant l'interface » dans la composition de la vue (recommandée)

`DefaultUICompositionService.Compose` dessine, avant `view.UIView?.Draw()`, des surcouches inscrites sur la vue pour cette phase, comme il dessine déjà les `IPostUIOverlay` après. `ScreenEffectComponent` s'y inscrit sur la vue active en `BelowUI` quand sa caméra n'est pas 2D, et y dessine son quad dans le repère d'écran de la vue. Ce point est atteint par les trois pipelines (ADR-0033), après tous les renderers, et après le tonemap en HDR (`RenderHdrView`, `:1210-1215`) : le voile est en couleurs d'affichage, sans bloom ni courbe. La vue est connue (caméra, rectangle, ciseau). Coût : une liste préallouée de plus sur `RenderView`, une boucle dans `Compose`, une API additive.

### B. Un renderer d'écran dans la liste des renderers, avant `Renderer2DComponent`

Un `IViewFlushableRenderer` et `IPostTonemapRenderer` placé entre `LensFlareRendererComponent` et `Renderer2DComponent`. Le voile resterait sous `Renderer2DComponent`, comme dans le chemin 2D. Mais `Flush(in RenderFrame, RenderStats)` ne reçoit pas la vue : il faudrait retrouver la vue active et sa caméra par `frame.Camera`, et la liste des renderers est construite par le jeu (`CasaEngineGame.cs:555-565`). Plus de couplage, sans gain sur le besoin (« avant l'interface »). Écartée : la décision de l'auteur du 2026-12-23 (ordre explicite des couches d'écran) garde la place de l'option A et règle par l'ordre ce que B réglait par sa position (P7).

### C. Un rectangle du monde placé devant la caméra en perspective

Calculer un quad du monde collé au plan proche de la caméra. Il dépend du plan proche, du champ de vision, de la profondeur (test désactivé ou pas), et reste dans la file des sprites, donc sous les particules et dans la cible HDR. C'est un contournement de l'absence de repère d'écran, pas un équivalent moderne. Écartée.

## Contrat proposé (option A)

### Ordre des couches d'écran (amendement du 2026-12-23)

Les sous-sections suivantes d'avant l'amendement (« Quel chemin », « Ordre de dessin », « API ») sont lues avec ces règles, qui les remplacent quand elles divergent.

- **Phase des couches d'écran.** `Compose` de la vue dessine une liste triée de couches d'écran, puis les `IPostUIOverlay` (liste inchangée : image figée -100, voile `AboveUI` 0, toujours au-dessus de toutes les couches d'écran). L'interface (`UIView.Draw()`) est une entrée de cette liste, à l'ordre de la vue. Ordre croissant = dessiné plus tard = au-dessus. **Ordre égal (P8)** : non garanti. L'insertion reste stable, mais le voile s'inscrit à chaque activation et la couche 2D à chaque changement d'ordre : à ordre égal, le résultat dépend de l'historique. Le moteur écrit un avertissement, une fois par vue et par ordre, quand une couche s'inscrit à un ordre déjà pris sur la vue (interface comprise) ; la doc et l'ADR disent d'utiliser des ordres distincts. Les valeurs par défaut sont distinctes.
- **Ordres nommés** (classe de constantes, nom fixé par l'ADR-0391, proposé `ScreenLayerOrder`) : `Veil` = 100, `Screen2D` = 200, `Interface` = 1000. Entiers signés de 32 bits, sans borne ; des valeurs espacées laissent la place entre deux couches.

| Couche d'écran | Où est porté l'ordre | Valeur par défaut | Modifiable par |
|---|---|---|---|
| Voile d'effet d'écran (`ScreenEffectService`) | `ScreenEffectService.SortOrder` (`int?`), nouveau | null : l'ordre vient de `Layer` (`BelowUI` → `Veil` = 100 ; `AboveUI` → chemin `IPostUIOverlay` d'aujourd'hui, inchangé) | code ; clé `sort_order` de l'action UI `fade_screen` (T1.4) ; cutscene : O8 |
| Couche 2D en espace écran (`Renderer2DComponent`, sa file `DrawSprite`, `DrawText`, `DrawLine`) | `Renderer2DComponent.ScreenLayerOrder` (`int`), nouveau | `Screen2D` = 200 (au-dessus du voile, comme aujourd'hui) | code (composant du jeu, ni sérialisé ni montré par l'éditeur aujourd'hui, O9) |
| Interface (`UIView.Draw()`) | `RenderView.InterfaceOrder` (`int`), nouveau | `Interface` = 1000 | code (une vue est construite par le code, O9) |

- **Voile, ordre explicite.** `SortOrder` non null : le voile est une couche d'écran à cet ordre, sous toute caméra (2D comprise) et quelle que soit `Layer` (l'ordre explicite l'emporte, écrit dans l'ADR). `Clear` laisse `SortOrder` tel quel, comme il laisse `Layer` (réglage de rendu, pas état du fondu).
- **Voile, ordre par défaut** (`SortOrder` null, `Layer` = `BelowUI`) : sous une caméra qui n'est pas 2D, couche d'écran à l'ordre 100. Sous une `Camera2dComponent`, chemin d'aujourd'hui (quad du monde à la passe 750, identité au pixel, O2) **tant que toutes les couches d'écran de la vue active, interface comprise (`InterfaceOrder`), ont un ordre supérieur à 100** ; si la plus basse a un ordre ≤ 100 (couche 2D, interface ou toute autre couche inscrite), le voile passe lui aussi en couche d'écran à l'ordre 100, pour que l'ordre demandé soit tenu (O7, P2). Le chemin d'aujourd'hui est en effet sous toute couche d'écran. Le voile d'aujourd'hui en 2D passe déjà sous la couche 2D : l'aspect par défaut ne change pas. Décision de l'auteur du 2026-12-23 (O10) : sous une caméra 2D, par défaut rien ne change, le voile reste sous les particules et les lignes 3D ; un jeu qui veut le voile au-dessus de la scène en 2D lui donne un ordre explicite (`SortOrder`), et le voile passe alors en couche d'écran. Sous une caméra 2D, `SortOrder` = 100 n'est donc pas null : l'ordre explicite fait passer le voile au-dessus des particules et des lignes 3D ; et avec `SortOrder` posé, `Layer` = `AboveUI` ne compte plus (le voile passe sous l'image figée et le voile `AboveUI` des surcouches). Les deux points sont écrits dans l'ADR.
- **Couche 2D dans la phase.** La file de `Renderer2DComponent` n'est plus vidée dans la boucle des renderers (`Legacy`) ni par `FlushPostTonemapRenderers` (`LinearHdr`), mais à son ordre dans la phase des couches d'écran. Pour les pipelines du jeu rien ne change à l'image par défaut : elle était déjà le dernier renderer (`CasaEngineGame.cs:555-565`) et `FlushPostTonemapRenderers` tourne juste avant `Compose` (`RenderPipeline.cs:1210-1215`). États gardés : test de profondeur en `Legacy` (même cible, même tampon de profondeur à ce moment, à prouver par l'empreinte de l'état `none` avant et après), aucun après le tonemap (contrat d'`IPostTonemapRenderer`). Une seule file pour le jeu. **Inscription (P3)** : la couche 2D est inscrite sur **chaque vue** et vidée par la **première vue qui la compose** ; les vues sont rendues dans l'ordre d'aujourd'hui (vues à cible propre d'abord, puis celles du back buffer, `RenderPipeline.cs:384-387`), donc la file va comme aujourd'hui à la première vue rendue, pas forcément à la vue active. **Service de composition fourni par l'hôte (P3)** : un `IUICompositionService` passé à `EngineRuntimeContext` (API publique) qui n'appelle pas la phase ne dessine plus la couche 2D ; pour que la file ne grossisse pas, une file que nulle vue n'a vidée pendant l'image est vidée sans dessin en fin d'image (après `RenderPipeline.Render`), avec un avertissement écrit une seule fois ; c'est écrit comme changement pour un tel service dans l'ADR et la doc. **Éditeur (P4)** : `HostedEditorGameAdapter` hérite de `CasaEngineGame` (`CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs:7`), donc de sa liste de renderers, `Renderer2DComponent` compris ; `OverlayViewPipeline` la vide aujourd'hui dans sa boucle (`OverlayViewPipeline.cs:117-118`), avant la grille d'après le monde et les gizmos (`:78-81`). Après T1.2, la phase tourne dans `RenderUIOverlay` (`:93`), après eux : ce qu'un script du jeu dessine par la file dans une vue de l'éditeur passe au-dessus de la grille et des gizmos. Écrit comme limite dans l'ADR et la doc.
- **Service de composition fourni par l'hôte.** `EngineRuntimeContext` accepte un `IUICompositionService` (`EngineRuntimeContext.cs:51`) : la phase des couches d'écran est écrite dans une fonction partagée que `DefaultUICompositionService` appelle, et la doc dit qu'un service fourni doit l'appeler à la place de `UIView.Draw()`.
- **Aucune allocation** : liste préallouée, insertion stable, changement d'ordre par désinscription et réinscription (jamais par image) ; `Compose` en boucle `for`.
- **Contenu existant** : aucun asset ne porte d'ordre aujourd'hui ; sans clé, `SortOrder` vaut null et chaque couche prend sa valeur par défaut, qui reproduit l'ordre mesuré en T0.1 (voile, puis couche 2D, puis interface, puis image figée et voile `AboveUI`). Aucune migration de fichier.

### Quel chemin

| Couche | Caméra de la vue active | Chemin |
|---|---|---|
| `BelowUI` | `Camera2dComponent` | inchangé : quad du monde mis en file dans `Update`, passe 750 (O2) |
| `BelowUI` | toute autre caméra | **nouveau** : surcouche d'écran de la phase avant l'interface, inscrite sur la vue active ; `Update` ne met plus rien en file |
| `AboveUI` | toute caméra | inchangé (sauf O5) |

- La décision se prend dans `Update`, sur la vue active, comme l'inscription d'`AboveUI` : inscrit exactement tant que `Layer == BelowUI`, `Active`, et que la caméra de la vue active n'est pas une `Camera2dComponent` ; désinscrit dès qu'une de ces conditions tombe ou que la vue active change. Au dessin, le composant revérifie la caméra de la vue reçue et ne dessine rien si elle est devenue 2D (pas de double voile).

### Ordre de dessin (vue sans caméra 2D, `BelowUI`)

| Étape | `Legacy` | `LinearHdr` |
|---|---|---|
| fond, maillages opaques, transparents | scène | cible HDR |
| sprites du monde, particules, lignes 3D | scène | cible HDR |
| reflets d'objectif | scène | après le tonemap |
| **phase des couches d'écran** (amendement) : voile 100, couche 2D de `Renderer2DComponent` 200, interface 1000, par défaut | **dans `Compose`** | **dans `Compose`, après le tonemap** |
| `IPostUIOverlay` (image figée -100, voile `AboveUI` 0) | | |
| passe plein écran à historique (ADR-0288) | après | après |

- ~~Le voile couvre `Renderer2DComponent` sous une caméra qui n'est pas 2D (O1).~~ Amendé le 2026-12-23 : la couche 2D est au-dessus du voile par défaut, à l'ordre qu'on lui donne sinon. L'image figée (ADR-0086) reste dessinée après l'interface, au-dessus du voile `BelowUI`, comme aujourd'hui.
- Profondeur : aucun test (`ignoresDepth: true`, comme aujourd'hui) ; en HDR la profondeur de la scène n'est pas dans la destination.
- Couleur : quand la vue passe par la cible HDR **et** que son pipeline sépare la scène de l'interface (`Compose` après le tonemap), la destination est en couleurs d'affichage : le repère d'écran pose `LinearColorActive = false` sur l'environnement du cadre. Quand le pipeline ne sépare pas la scène (`OverlayViewPipeline`, R3), `Compose` tourne dans la cible HDR : le cadre garde `LinearColorActive` tel quel, sinon la couleur serait décodée deux fois. Le composant ne voit pas lui-même quel cas s'applique ; la façon de le savoir (par exemple une information posée sur le cadre par `RenderPipeline`) est fixée en T1.2 (couche 2D, première à en avoir besoin) après lecture, reprise en T1.3 pour le voile, et écrite dans l'ADR (renvoi corrigé, P7). À confirmer par la mesure de T0.1 (protocole R4) ; O5 pour `AboveUI`.

### Repère, zone, ciseau

- Taille : le **rectangle de la vue** (`frame.ViewportRect`, en pixels de sa cible), pas `ScreenSizeWidth`/`ScreenSizeHeight`. Le repère d'écran est `ResolveScreenSpaceFrame` à cette taille : une unité = un pixel de la vue.
- Volet : `GetCoveredArea(largeur, hauteur, …)` sur cette taille ; la bande touche le bord demandé de la vue, arrondie au pixel comme aujourd'hui. Image (`SetOverlayPicture`) : étirée sur la zone couverte, comme aujourd'hui.
- Ciseau : le ciseau du périphérique au moment du dessin, comme `AboveUI` (`Draw`, `:194-196`).
- Vue à cible propre (résolution virtuelle à tampon, ADR-0087) : le voile couvre la cible à la taille virtuelle, le présentateur l'agrandit ; les bandes autour de l'image ne sont pas couvertes (comme la portée `View` d'ADR-0294).
- Plusieurs vues : seule la **vue active** reçoit le voile (O3), comme `AboveUI` et la limite écrite (`screen-effects.md:275-276`) ; une vue non active n'est pas voilée, et le voile ne déborde pas du rectangle de la vue active (R6).

### API (additive, nom définitif fixé par l'ADR-0391, O4)

- Amendé le 2026-12-23 (noms proposés, fixés par l'ADR-0391) : interface de couche d'écran `IScreenLayer` (même signature que `IPostUIOverlay.Draw`), `RenderView.RegisterScreenLayer(layer, order)`, `UnregisterScreenLayer`, `ScreenLayers` (jamais null, tableau vide partagé), même liste préallouée et même insertion stable que les surcouches après l'interface ; `RenderView.InterfaceOrder` ; constantes `ScreenLayerOrder.Veil`, `Screen2D`, `Interface`.
- `DefaultUICompositionService.Compose` : couches d'écran d'ordre inférieur à `InterfaceOrder`, puis `UIView.Draw()`, puis les autres couches d'écran, puis les surcouches après l'interface (inchangées), par une fonction partagée qu'un service de composition fourni peut appeler.
- `ScreenEffectComponent` implémente `IScreenLayer` de façon explicite (les deux interfaces ont la même méthode `Draw`) ; `Renderer2DComponent` l'implémente aussi.
- `ScreenEffectService.SortOrder` (`int?`) ; `Renderer2DComponent.ScreenLayerOrder` (`int`) ; clé optionnelle `sort_order` (entier) de l'action UI `fade_screen` (lue par `UIScreenAsset`, écrite par `EditorAssetJsonSerializer`, contrôlée par `DataDrivenScreen`). Aucune action ni clé de cutscene (O8).

### Allocation

- Inscription et désinscription : ajout ou retrait dans une liste préallouée, une fois par changement d'état, jamais par image. `Compose` et le dessin du voile n'allouent pas (boucle `for`, `RenderFrame` est une `readonly struct`, aucune closure).
- Mesure (R5) : le `Flush` du renderer de sprites demande un `GraphicsDevice`. Les tests sans périphérique mesurent l'inscription, `Compose` avec une surcouche inscrite et `SubmitOverlay` avec une texture explicite (patron de `ScreenEffectComponentViewSizeTests`) ; la démo mesure `GC.GetAllocatedBytesForCurrentThread` autour de N images avec le voile actif, et écrit le résultat dans son rapport.

## Décisions verrouillées

Verrouillées par l'approbation du coordinateur du 2026-12-23 (SCREEN-EFFECT-BELOWUI-PV), réserves R1 à R7 appliquées, O1 à O6 à leur recommandation. D1, D2, D4 et D7 sont amendés par la décision de l'auteur du 2026-12-23 et attendent la vérification du plan amendé.

| Réf | Décision |
|---|---|
| D1 | ~~Option A : une phase de surcouches d'écran avant l'interface ; interface `IPreUIOverlay` et liste à part (O4).~~ **Amendé le 2026-12-23 (décision de l'auteur)** : option A, une **phase des couches d'écran triées par un ordre explicite** dans la composition de la vue, atteinte par les trois pipelines de vue ; l'interface y est une entrée à `RenderView.InterfaceOrder` ; les `IPostUIOverlay` restent après, inchangés. Interface de couche d'écran et liste à part (O4, nom fixé par l'ADR-0391 ; `IPreUIOverlay` n'est plus le nom proposé). |
| D2 | ~~La file de `Renderer2DComponent` passe sous le voile (O1, R1).~~ **Amendé le 2026-12-23** : sous une caméra qui n'est pas 2D, ou avec un ordre explicite, le voile est une couche d'écran à son ordre (100 par défaut), en espace écran, sur le rectangle de la vue active seulement (O3), après le tonemap pour un pipeline à phase de scène (R3) ; `Update` ne le met plus en file. La couche 2D de `Renderer2DComponent` est dessinée à son ordre (200 par défaut, au-dessus du voile, aspect d'aujourd'hui). |
| D7 | Amendement du 2026-12-23 : ordres par défaut `Veil` = 100, `Screen2D` = 200, `Interface` = 1000 ; `ScreenEffectService.SortOrder` null par défaut (l'ordre vient de `Layer`) ; clé optionnelle `sort_order` de l'action UI `fade_screen`, absente = null ; aucune clé de cutscene dans ce plan (O8) ; aucune migration de fichier. |
| D3 | Sous une caméra 2D, le chemin d'aujourd'hui est gardé tel quel (O2) ; l'identité au pixel est prouvée par `TileMapDemo` et l'état `ortho2d` (R2). |
| D4 | Aucune allocation par image (mesure R5) ; API additive. ~~Aucun format d'asset ni service modifié.~~ Amendé le 2026-12-23 : `ScreenEffectService` gagne `SortOrder`, l'action UI `fade_screen` une clé optionnelle (D7) ; rien d'autre. |
| D5 | `AboveUI` n'est corrigé que si le protocole de R4 mesure un écart (O5) ; il partage alors la fonction de dessin, avec un test par couche. T0.1 a mesuré l'écart : correction en T1.3 (renvoi corrigé, P7), exception nommée d'image (P6). La même fonction dessine le voile plein, le volet et le voile masqué du `main` intégré (P1). |
| D6 | Démo nouvelle sur `main` (O6). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/screen-effect-belowui-coverage`**, créée depuis `main` (`0dbbce38d`). Ne jamais committer sur `main`. Si `main` a bougé au lancement, s'arrêter et demander la base.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`, `OverlayViewPipeline` étant touché par `Compose`) avant ✅ ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Captures** : prises par le moteur (`CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, variables propres à la démo) ou par le pilotage à distance de l'éditeur ; **jamais d'entrée synthétique** (aucun clic ni touche envoyés à une fenêtre). Les captures restent hors du dépôt (dossier de travail cité dans la note de la tâche).
- **Nommage public** : rien dans le code, les docs, les ADR ou les commits ne nomme un jeu ou un projet consommateur ; le besoin est décrit de façon générique.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session. `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié (le `Flush` du renderer de sprites restaure déjà profondeur, rasterizer, échantillonneur 0 et mélange) ; le runtime ne dépend pas de l'éditeur.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe (un échec connu et sans lien, s'il revient, est relancé seul et écrit).
- `bash Tools/check-docs.sh --strict` : 0 erreur.
- Ordre des couches d'écran : avec les valeurs par défaut, les états de T0.1 gardent l'ordre mesuré **entre le voile, la couche 2D et l'interface** (P6 : sous une caméra en perspective, la particule et les lignes 3D passent sous le voile, exception nommée 2 d'« Équivalent moderne ») ; avec un ordre explicite, l'ordre demandé est tenu sous les deux types de caméra.
- Démo `Screen effect coverage demo` : sous chaque pose en perspective, 100 % des points relevés de la vue portent la couleur attendue du voile ; l'étiquette MGUI n'est pas voilée ; en 2D, les pixels sont identiques à ceux d'avant le chantier.

---

## Phase 0 — Caractérisation et décision

### ✅ T0.1 — Démo de couverture et captures d'aujourd'hui

- Objectif : montrer et chiffrer, **avant tout changement du moteur**, ce que couvre le voile `BelowUI` d'aujourd'hui et ce qui passe au-dessus de lui.
- Fichiers : `CasaEngine.Demos/Demos/ScreenEffectCoverageDemo.cs` (nouveau), son inscription dans la liste des démos (fichier lu au lancement de la tâche), `docs/engine/demos-main-menu.md` (variable d'automatisation), le fichier de configuration des entrées des démos si la démo a des touches (`DemoInputConfigurationTests`).
- Étapes :
  1. Initialiser les sous-modules `MGUI` et `NvgSharp` du worktree aux commits pointés ; build des deux solutions.
  2. Scène : un sol et quelques maillages placés de part et d'autre du plan z = 0, un émetteur de particules, quelques lignes 3D (`Line3dRendererComponent`), une trace en haut à gauche par la file de `Renderer2DComponent` (`DrawSprite` ou `DrawText`, R1), une trace dessinée dans `PostDraw` (après le pipeline), une étiquette d'interface dans un coin ; un reflet d'objectif seulement si une démo existante en fournit les assets (sinon l'ordre par rapport aux reflets est prouvé par la lecture et par T1.1, et c'est écrit).
  3. États choisis par `CASAENGINE_SCREEN_EFFECT_COVERAGE=<caméra>:<effet>`, sans touche nécessaire :
     - caméras : `front` (œil (0 ; 2,6 ; 7), cible (0 ; 0,9 ; 0), 45° vertical) ; `turned` (même œil, regard le long de +x : le plan z = 0 vu par la tranche) ; `behind` (œil derrière le plan, regard vers −z) ; `far` (œil à une distance où le rectangle du plan ne remplit plus la vue) ; `ortho2d` (caméra `Camera2dComponent`) ; `split` (deux vues côte à côte, la vue active à gauche, en perspective) ; `buffered` (vue à cible propre de résolution virtuelle, ADR-0087, si une démo peut la poser par le code ; sinon le cas est couvert par T1.3 seulement, et c'est écrit ; renvoi corrigé, P7) ;
     - effets : `none` ; `fade` (noir, alpha 128, `AlphaBlend`) ; `flash` (blanc, `Additive`) ; `wipe` (noir opaque, bord gauche, couverture 0,5) ; `tint` (128, 64, 192, alpha 255, `AlphaBlend`, R4) en `BelowUI` ; `tintabove` (le même en `AboveUI`, R4) ; tous posés par `SetOverlay` ou `StartFadeFrames` à 0 image (aucune rampe en cours au moment de la capture). `wipe` passe par `StartFadeFrames` à 0 image parce que c'était, sur la base `0dbbce38d`, la seule API du service qui pose une couverture partielle ; le `main` intégré a une surcharge de volet en secondes de `StartFade` et marque `StartFadeFrames` `[Obsolete]` : T0.3 a remplacé cet usage (P1). Ce n'est ni une action ni une clé de cutscene. Cet usage est signalé au coordinateur, suite à la décision de l'auteur du 2026-12-23 (les cutscenes passent en secondes).
     - bloom : `CASAENGINE_SCREEN_EFFECT_COVERAGE_BLOOM=1` active le bloom de l'environnement du monde (en `LinearHdr`), pour mesurer l'effet du bloom sur `flash` (R4).
  4. Relevé de pixels sur le modèle de `FrozenFrameDemo` (`CASAENGINE_DEMO_PIXELS_PATH`) : lecture du back buffer à l'image de capture ; rapport avec la part de la vue (grille de points, par exemple 16 × 12) qui porte la couleur attendue du voile, la valeur lue sur des repères nommés (coins, centre, particule, ligne 3D, trace en file de `Renderer2DComponent` en haut à gauche, trace de `PostDraw`, étiquette d'interface, et en `split` un repère dans la vue non active, R6), une empreinte SHA-256 des pixels bruts de la vue (pour l'identité de T1.2 et T1.5, renvoi corrigé, P7), et les octets alloués par le thread de jeu sur N images avec le voile actif (`GC.GetAllocatedBytesForCurrentThread`, R5) ; PNG de la vue.
  5. Captures sur cette branche, moteur inchangé, pour chaque état, en `Legacy` et en `LinearHdr` (`CASAENGINE_DEMO_COLOR_PIPELINE`) pour `front`, `ortho2d` et `split` (et `tint`, `tintabove` sous `front` et `ortho2d` dans les deux pipelines, `flash` avec bloom sous `front`). Captures de référence : `TileMapDemo` avec `CASAENGINE_TILEMAP_FADE_SMOKE_LAYER=BelowUI` après la fin de la rampe (référence 2D `BelowUI`, R2) ; `FrozenFrameDemo` (rapport et PNG, non-régression d'`AboveUI` et de l'image figée seulement).
  6. Écrire dans ce plan, sous « Mesures de T0.1 » : la couverture par pose ; ce qui passe au-dessus du voile (particules, lignes, reflets, trace en file, trace de `PostDraw`, interface) ; la vue qui reçoit le voile en `split` ; la couleur de `tint` en `LinearHdr` contre `Legacy`, en `BelowUI` (dans la cible HDR) et en `AboveUI` sans caméra 2D (O5) ; l'effet du bloom sur `flash` ; la taille passée à `AboveUI` en `split`.
- Validation : build des deux solutions ; la démo démarre par `CASAENGINE_START_DEMO="Screen effect coverage demo"` et s'arrête seule après la capture ; rapports et PNG écrits ; aucune entrée synthétique.
- Commit : `feat(demos): add a screen effect coverage demo and measure the below-UI veil`
- Fait le 2026-12-23. Démo `ScreenEffectCoverageDemo` (`CasaEngine.Demos/Demos/ScreenEffectCoverageDemo.cs`, écran `ScreenEffectCoverageHudScreen` et `Content/Screens/screen-effect-coverage-hud.xaml`), inscrite dans `DemosGame` (thème validation du moteur), variable documentée dans `docs/engine/demos-main-menu.md`. Aucune touche : tout état vient de la variable. Écarts au plan, écrits ici : le bloom passe par la variable existante `CASAENGINE_DEMO_BLOOM=1` (pas de variable propre) ; aucun reflet d'objectif dans la scène (l'ordre par rapport aux reflets est prouvé par la lecture : `LensFlareRendererComponent` est vidé avant `Renderer2DComponent` et avant `Compose`, `CasaEngineGame.cs:555-565`, `RenderPipeline.cs:1208-1215`) ; la particule de repère utilise la texture de repli du renderer (damier vert et noir), le repère lit donc « au-dessus du voile ou non » (`is_overlay`), pas sa couleur exacte ; la rampe de `TileMapDemo` dépend du temps : ses captures (300, 600 et 900 ms) sont une référence visuelle, pas une empreinte (l'identité au pixel du chemin 2D `BelowUI` est prouvée par l'état `ortho2d`).
- Validation : build de `CasaEngine.MonoGame.sln` 0 erreur ; build de `CasaEngine.Editor.MonoGame.sln` 0 erreur (un premier lancement a donné 36 erreurs passagères, non relevées, au moment où le disque D: de la machine était plein, cause probable non prouvée ; le second, sans changement, 0 erreur) ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` 14207 réussis, 0 échec ; contrôle des liens de la doc par le portage Python de `check-docs` (0 violation) ; 62 états de la démo lancés par `CASAENGINE_START_DEMO` sous le verrou machine, tous fermés seuls avec le code 0 ; `FrozenFrameDemo` `result=PASS` ; aucune entrée synthétique. Rapports, PNG et scripts : `D:/development/r7-runs/screen-effect-belowui-20261223/before/` et `tools/`.

### Mesures de T0.1 (moteur `0dbbce38d`, fenêtre 1024 × 768)

Grille 16 × 12 de la vue active, part des points qui portent la couleur du voile opaque `tint` (128, 64, 192) ; « dessus » = le repère garde sa couleur, donc il est dessiné au-dessus du voile.

| État (`Legacy`) | `tint` `BelowUI` | `tintabove` |
|---|---|---|
| `front` | 98,4 % (manquent les cases de la particule et des lignes) | 100 % |
| `turned` | 49,5 % | 100 % |
| `behind` | 0 % | 100 % |
| `far` | 12,5 % | 100 % |
| `ortho2d` | 99,0 % (cases de la particule et des lignes) | 100 % |
| `split` (vue active) | 96,9 % | 100 % |
| `buffered` | 97,9 % | 100 % |

- **Couverture sous une caméra en perspective** : elle dépend de la pose, comme lu dans le code : presque toute la vue de face, la moitié de côté, rien derrière le plan z = 0, un huitième de loin. `wipe` : 49 % de la vue de face (moitié gauche), 0 % de côté et derrière, 6,3 % de loin.
- **Au-dessus du voile `BelowUI` aujourd'hui**, sous toute caméra (perspective et 2D) : la particule, les lignes 3D, la trace en file de `Renderer2DComponent`, la trace de `PostDraw` et l'interface. Sous `AboveUI` : seule la trace de `PostDraw` reste au-dessus (dessinée après le pipeline).
- **`split`** : le voile `BelowUI` va à la vue active (à gauche, la première ajoutée et la première rendue), la vue de droite n'est pas voilée (centre et bord gauche gardent leur couleur) ; même chose en `AboveUI`.
- **`LinearHdr`, `BelowUI`** : le voile est dans la cible HDR et passe par la courbe : `tint` lu (154, 60, 208) au lieu de (128, 64, 192), sous `front` comme sous `ortho2d` et `split` ; `flash` additif blanc lu (233, 235, 233) au lieu de (255, 255, 255), (235, 238, 235) avec bloom ; `wipe` noir reste noir (0 est invariant).
- **`LinearHdr`, `AboveUI`** : `tintabove` lu (56, 12, 136) au lieu de (128, 64, 192), sous `front` **et** sous `ortho2d` : c'est (128, 64, 192) décodé par `pow(c, 2.2)` (128 → 56, 64 → 12, 192 → 136), effet de `LinearColorActive` gardé dans le cadre d'un dessin fait après le tonemap. **Écart d'O5 mesuré** ; il touche aussi le voile `AboveUI` d'une caméra 2D (même `Draw`, même cadre).
- **Taille d'`AboveUI` en `split`** : lue dans le code, non visible avec un voile plein (le repère d'écran étire le quad sur la vue) ; un volet `AboveUI` y prendrait la moitié de 1024 pixels, soit toute la vue de 512 (non capturé : l'état n'existe pas dans la démo).
- **Allocation** (thread du jeu, 120 images) : 3384 octets par image sous `front`, avec ou sans voile (`none` comme `tint`) ; 2568 sous `ortho2d`, 5104 sous `split`, 2160 sous `turned` et `behind`. Le voile n'ajoute rien à ce que la démo et le moteur allouent déjà.
- Empreintes de `ortho2d` (`Legacy`) pour T1.3 : `none` `A0A4942C2A80…`, `fade` `1136621A84AC…`, `flash` `7460283D0F69…`, `wipe` `31B6E54BE934…`, `tint` `F53F30B84575…` (rapports complets dans `before/`).

### ✅ T0.2 — Tests de caractérisation

- Objectif : figer en tests ce qui ne doit pas changer et ce qui va changer.
- Fichiers : `CasaEngine.Tests/Rendering/ScreenEffects/` (fichiers existants `ScreenEffectComponentViewSizeTests.cs` et voisins, ou un fichier nouveau).
- Étapes :
  1. Chemin 2D : sous une `Camera2dComponent`, `Update` en `BelowUI` met en file un quad à la passe 750, au centre et à la taille d'aujourd'hui, pour chaque bord de volet (valeurs relevées sur le code actuel ; ces tests ne changeront pas).
  2. Chemin sans caméra 2D, aujourd'hui : le quad est mis en file au centre (0, 0, 0) et à la taille de l'écran ; test marqué comme le comportement qui change en T1.3 (il est réécrit là, pas supprimé en silence ; renvoi corrigé, P7).
  3. Ordre de `Compose` : un faux `UIView` et un faux `IPostUIOverlay` enregistrent l'ordre des appels (UI, puis surcouches).
- Validation : tests filtrés verts ; suite complète.
- Commit : `test(screen-effects): characterize the below-UI overlay under 2D and perspective cameras`
- Fait le 2026-12-23. Fichier nouveau `CasaEngine.Tests/Rendering/ScreenEffects/ScreenEffectComponentBelowUICoverageTests.cs`, sept tests sans périphérique : (1) sous une `Camera2dComponent` de 320 × 240 centrée sur (100, 50), le quad est mis en file à ce centre, à cette taille, à la passe 750, sans test de profondeur ; volet de couverture 0,5 sur chacun des quatre bords (gauche (20, 50) 160 × 240, droite (180, 50) 160 × 240, haut (100, 110) 320 × 120, bas (100, −10) 320 × 120) ; (2) sous une `PerspectiveCameraComponent`, le quad est mis en file à l'origine, à la taille de l'écran (960 × 672) prise pour des unités du monde, marqué dans le code comme le test que T1.2 réécrit (numérotation d'avant l'amendement : c'est T1.3 qui le réécrit ; le commentaire du code est corrigé en T0.3, P7) ; (3) `Compose` appelle `UIView.Draw()` puis les `IPostUIOverlay`.
- Validation : tests filtrés 7 réussis ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` 14214 réussis, 0 échec ; build de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` 0 erreur.

### ✅ T0.3 — Fusion du `main` intégré (P1)

- Débloquée le 2026-12-23 par le coordinateur : `main` intégré `977287a2016cbc12f2b5771bda183821c2bd06fb` (`MGUI` `b40f4ceb9`), ADR-0391.
- Objectif : poser ce chantier, avant tout code du moteur, sur la base qui contient l'intégration d'`origin` (lue sur `origin/main` `2a872be57`) : voile masqué de `ScreenEffectComponent` (`SubmitMaskedOverlay`, ADR-0343 d'`origin`), surcharge de volet en secondes de `StartFade`, `StartFadeFrames` en `[Obsolete]` (ADR-0341 d'`origin`), vues en deux résolutions `LayeredIntegerFit` (ADR-0333 d'`origin`), `fade_screen` changé dans `GameManager` ; sinon l'identité de T1.2 et T1.5 comparerait deux moteurs différents.
- Fichiers : la fusion ; `CasaEngine.Demos/Demos/ScreenEffectCoverageDemo.cs` (état `wipe`, `:354`) ; `CasaEngine.Tests/Rendering/ScreenEffects/ScreenEffectComponentBelowUICoverageTests.cs` (test du volet, `:67`) ; `docs/engine/demos-main-menu.md` si la démo gagne un état ; ce plan (« État vérifié », « Mesures de T0.1 »).
- Étapes :
  1. Fusionner le `main` intégré dans `chantier/screen-effect-belowui-coverage` par un commit de fusion ; conflits résolus sans changement de comportement, listés dans la note.
  2. Remplacer les deux appels de `StartFadeFrames` par la surcharge de volet de `StartFade` en secondes, durée 0 (`StartFade(…, 0f, blend, edge, couverture, couverture)`) : plus aucun usage compté en images dans ce chantier (attendu par la T5.2 de `chantier/cutscene-seconds`). Mettre à jour en conséquence le point 3 de T0.1 et la puce « Cutscenes » de l'en-tête.
  3. Lire sur cette base et écrire dans « État vérifié » : le chemin du voile masqué et ce qu'il demande au repère d'écran (taille, zone, image du masque) ; le cas d'une vue `LayeredIntegerFit` (caméra en perspective obligatoire, `VirtualResolutionRuntime.ThrowIfLayeredCameraIsNotPerspective` ; pipeline `Legacy` forcé ; couches 2D dans des cibles à la taille virtuelle) : dans quelle cible et à quelle taille `Compose` tourne, donc où tombent le voile et la couche 2D ; si le code ne permet pas de le fixer, c'est écrit comme limite de T1.3 et de l'ADR ; `GameManager.StartScreenFade` tel que changé.
  4. Si un masque de transition peut être posé par le code d'une démo sur cette base, ajouter à la démo un effet `mask` (voile `BelowUI` masqué), capturé sous `front` et `ortho2d` ; sinon le voile masqué est couvert par les tests de T1.3, et c'est écrit.
  5. Rejouer toutes les captures de T0.1 sur la base fusionnée dans `before-merged/` (les rapports de `0dbbce38d` restent dans `before/`) ; rejouer une seconde fois les états `none` de `front`, `ortho2d` et `split` dans les deux pipelines pour prouver que l'empreinte est stable ; mettre à jour « Mesures de T0.1 » si une valeur change (sinon c'est écrit). Ces rapports sont la référence de T1.2 et de T1.5.
- Validation : build des deux solutions ; suite complète des tests ; captures prises par le moteur, aucune entrée synthétique.
- Commits : le commit de fusion, puis `refactor(demos): use the seconds wipe in the coverage demo and its test` avec la mise à jour de ce plan (une fusion est son propre commit).
- Fait le 2026-12-23. Commit de fusion `9f1a23707` (`977287a20` dans la branche) ; seul conflit : le tableau de `docs/tasks/README.md`, résolu en gardant la ligne de ce plan au-dessus des lignes intégrées ; sous-modules du worktree posés sur `MGUI` `b40f4ceb9` et `NvgSharp` `9c0da031d`. Les deux appels de `StartFadeFrames` (état `wipe` de la démo, test du volet de T0.2) passent à la surcharge de volet de `StartFade` en secondes, durée 0 ; le commentaire du test renvoie à T1.3 (P7). Faits lus sur la base fusionnée : « Sur le `main` intégré » dans « État vérifié » ; le cas `LayeredIntegerFit` n'a pas de limite propre. Effet `mask` ajouté à la démo (rampe de gris horizontale de 64 pixels, sombre à gauche, avance 0,5, teinte `tint`), documenté dans `docs/engine/demos-main-menu.md`.
- Validation : build de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` 15052 réussis, 0 échec ; captures rejouées sur la base fusionnée sous le verrou machine, toutes fermées seules (aucun dépassement de délai, aucun code de sortie non nul) : `D:/development/r7-runs/screen-effect-belowui-20261223/before-merged/` (72 états, `FrozenFrameDemo` `result=PASS`, `TileMapDemo` à 300, 600 et 900 ms) ; les **62 empreintes de T0.1 sont identiques** sur la base fusionnée ; second passage des états `none` de `front`, `ortho2d` et `split` dans les deux pipelines (`before-merged-repeat/`) : empreintes stables ; aucune entrée synthétique.
- Mesures de l'effet `mask` (base fusionnée, part de la grille à la couleur de `tint`) : `ortho2d` 49,5 % (moitié gauche) ; `front` 55,2 %, `split` 55,7 %, `buffered` 54,7 %, `far` 6,3 %, `turned` et `behind` 0 % (rectangle du monde, comme le voile plein) ; en `LinearHdr`, 0 % dans la grille parce que le voile passe par la courbe (centre lu (154, 60, 208) sous `front`, comme `tint`). Référence de T1.2 et de T1.5 : `before-merged/`.

### ✅ T0.4 — ADR-0391

- Débloquée le 2026-12-23 (T0.3 faite, ADR-0391 donnée par le coordinateur). Le plan amendé est vérifié (SCREEN-EFFECT-BELOWUI-PV2) et approuvé avec P1 à P8.
- Objectif : enregistrer D1 à D7, P1 à P8 et les réponses aux points ouverts.
- Fichiers : `docs/decisions/0391-screen-space-layers-of-a-view-have-an-explicit-order.md` (titre définitif à l'écriture), `docs/decisions/README.md`.
- Étapes : skill `adr` ; contexte (faits de « État vérifié », mesures de T0.1, décision de l'auteur du 2026-12-23 citée) ; décision : phase des couches d'écran de la vue triée par un ordre explicite (Godot `CanvasLayer.layer`, Unity `Canvas.sortingOrder`, URL citées) ; ordres nommés et valeurs par défaut (voile 100, couche 2D 200, interface 1000) ; `SortOrder` du voile, null = ordre venu de `Layer`, explicite l'emporte ; règle du chemin 2D (O2, O7) ; couche 2D de `Renderer2DComponent` dessinée à son ordre ; repère et zone sur le rectangle de la vue ; vue active seulement ; couleurs d'affichage pour un pipeline à phase de scène ; `IPostUIOverlay` toujours après les couches d'écran ; clé `sort_order` de `fade_screen`. Conséquences : contenu existant inchangé, aucune migration ; sous une caméra 2D le voile par défaut reste sous les particules et les lignes 3D (O10) ; ce qui est dessiné après le pipeline n'est pas une couche ; vues de l'éditeur (R3, et la couche 2D au-dessus de la grille et des gizmos) ; un service de composition fourni par l'hôte doit appeler la phase ; ordre du voile dans une cutscene renvoyé au plan des cutscenes en secondes (O8) ; écart d'`AboveUI` corrigé (O5). Points ajoutés par PV2 : ordre égal non garanti, avertissement, ordres distincts (P8) ; règle d'O7 sur toute couche, interface comprise (P2) ; couche 2D sur chaque vue, vidée par la première qui la compose, garde-fou de fin d'image pour un service de composition qui n'appelle pas la phase (P3) ; éditeur : la couche 2D d'un script du jeu passe au-dessus de la grille et des gizmos (P4) ; `fade_screen` sans `sort_order` pose null (P5) ; exceptions d'image nommées (P6) ; sous une caméra 2D, `SortOrder` = 100 n'est pas null (le voile passe au-dessus des particules) et, avec `SortOrder` posé, `Layer` = `AboveUI` ne compte plus ; voile masqué dessiné par la même fonction (P1) ; cas `LayeredIntegerFit` lu en T0.3 ou limite. « See also » ADR-0033, ADR-0034, ADR-0107, ADR-0172, ADR-0288, et les ADR du voile masqué, des API comptées en images et de `LayeredIntegerFit` (ADR-0343, ADR-0341 et ADR-0333 d'`origin`, numéros gardés par l'intégration). Statut `Proposed`.
- Validation : `bash Tools/check-docs.sh --strict` (ou son portage Python, écrit dans la note).
- Commit : `docs(decisions): record the explicit order of a view's screen-space layers (ADR-0391)`
- Fait le 2026-12-23. `docs/decisions/0391-a-views-screen-space-layers-are-drawn-in-an-explicit-order.md` (statut `Proposed`), ligne ajoutée à `docs/decisions/README.md` après ADR-0387 (0388 à 0390 sont tenues par d'autres branches). Noms d'API retenus : `IScreenLayer`, `ScreenLayerOrder` (`Veil`, `Screen2D`, `Interface`), `RenderView.RegisterScreenLayer`, `UnregisterScreenLayer`, `ScreenLayers`, `InterfaceOrder`, `DefaultUICompositionService.ComposeScreen`, `ScreenEffectService.SortOrder`, `Renderer2DComponent.ScreenLayerOrder`, clé `sort_order`.
- Validation : contrôle des liens par le portage Python de `check-docs` (le script bash dépasse son délai sur cette machine) : 0 violation.

## Phase 1 — Couches d'écran ordonnées et voile en espace écran

### ✅ T1.1 — Phase des couches d'écran ordonnées

- Objectif : interface de couche d'écran, inscription ordonnée sur `RenderView`, `InterfaceOrder`, constantes d'ordre, phase dans `Compose`.
- Fichiers : `CasaEngine/Framework/Rendering/IScreenLayer.cs` et `ScreenLayerOrder.cs` (nouveaux, noms selon l'ADR-0391), `CasaEngine/Framework/Rendering/RenderView.cs`, `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs`, tests.
- Étapes :
  1. Liste et ordres préalloués (capacité 4), insertion stable, double inscription ignorée, retrait sans effet si absent ; `ScreenLayers` jamais null ; `InterfaceOrder` = `ScreenLayerOrder.Interface` par défaut.
  2. `Compose` (fonction partagée) : couches d'ordre inférieur à `InterfaceOrder`, puis `UIView.Draw()`, puis les autres couches, puis les `IPostUIOverlay` (inchangé).
  3. Tests : sans couche inscrite, `Compose` appelle comme aujourd'hui `UIView.Draw()` puis les surcouches (le test de T0.2 reste vert) ; ordre des appels pour des couches à 100, 200, 1500 et une surcouche ; avertissement unique quand une couche s'inscrit à un ordre déjà pris, interface comprise (P8) ; `InterfaceOrder` changé place l'interface ailleurs ; aucune allocation d'un `Compose` avec des couches inscrites (`GC.GetAllocatedBytesForCurrentThread`).
- Validation : build des deux solutions ; tests filtrés puis suite complète.
- Commit : `feat(rendering): compose a view's screen-space layers in an explicit order`
- Fait le 2026-12-23. `IScreenLayer` et `ScreenLayerOrder` (nouveaux) ; sur `RenderView` : `InterfaceOrder`, `RegisterScreenLayer`, `UnregisterScreenLayer`, `ScreenLayers`, `GetScreenLayerOrder`, `TryGetScreenLayerOrder`, `LowestScreenLayerOrder` (pour la règle d'O7, P2) et l'avertissement unique par ordre partagé, interface comprise (P8) ; `DefaultUICompositionService.ComposeScreen` (fonction partagée), appelée par `Compose`. Une couche d'ordre égal à `InterfaceOrder` est dessinée après l'interface dans l'implémentation, sans garantie écrite (P8). Tests : `CasaEngine.Tests/Rendering/ScreenLayerCompositionTests.cs` (six tests ; fenêtre d'allocation ouverte par `AllocationWindow.Start`, règle de `AllocationWindowGuardTests`).
- Validation : build de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` 0 erreur ; tests filtrés 13 réussis ; suite complète 15058 réussis, 0 échec (un premier passage : 2 échecs, la fenêtre d'allocation ouverte par une lecture directe, corrigée, et `OpenAlCallbackDeviceLossTests`, sans lien, vert seul puis dans le second passage complet).

### ⏳ T1.2 — Couche 2D de `Renderer2DComponent` à son ordre

- Objectif : la file de `Renderer2DComponent` est dessinée dans la phase des couches d'écran, à `ScreenLayerOrder` (200 par défaut), avec l'image d'aujourd'hui par défaut.
- Fichiers : `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs`, l'endroit où chaque vue reçoit la couche 2D (règle fixée par P3 : inscrite sur chaque vue, vidée par la première qui la compose ; le point d'accroche exact, `ViewManager` à l'ajout de la vue ou `RenderPipeline` au rendu, est lu au lancement et écrit dans la note), le point de fin d'image du garde-fou (`CasaEngineGame`, après `RenderPipeline.Render`), `CasaEngine/Framework/Rendering/IPostTonemapRenderer.cs` et `DefaultViewPipeline.cs` si la couche cesse d'être un renderer de la boucle, tests.
- Étapes :
  1. Lire comment le pipeline sait que `Compose` tourne après le tonemap (le même fait que R3 pour le voile) et s'en servir pour les états de la couche : test de profondeur en `Legacy`, aucun après le tonemap.
  2. `Renderer2DComponent` cesse d'être vidé dans la boucle des renderers et par `FlushPostTonemapRenderers` ; il implémente l'interface de couche d'écran ; inscrite sur chaque vue, sa file est vidée par la première vue qui la compose, comme aujourd'hui la première vue rendue ; garde-fou de fin d'image : une file que nulle vue n'a vidée est vidée sans dessin, avertissement unique (P3) ; `ScreenLayerOrder` modifiable par le code, un changement réinscrit la couche (jamais par image).
  3. Tests : la couche est inscrite à 200 par défaut et à l'ordre posé sinon, sur chaque vue ; deux vues : seule la première qui compose dessine ; elle n'est plus appelée dans la boucle des renderers (jeu et `OverlayViewPipeline`, P4) ; un service de composition qui n'appelle pas la phase : file vidée en fin d'image, listes de taille stable sur N images, un seul avertissement (P3) ; ses états de profondeur dans les deux cas ; aucune allocation.
  4. Captures : états `none` de T0.1 sous `front`, `ortho2d` et `split`, en `Legacy` et en `LinearHdr` : empreintes identiques à celles de la base fusionnée (`before-merged/`, T0.3) (un écart arrête la tâche en ⚠️) ; `ColorPipelineDemo` (seule démo qui passe par la file, `ColorPipelineDemo.cs:546`) capturée avant et après, comparée à l'œil.
- Validation : build des deux solutions ; tests filtrés puis suite complète ; empreintes.
- Commit : `refactor(rendering): draw the screen-space 2D layer at its order among a view's screen layers`

### ⏳ T1.3 — Voile en espace écran à son ordre

- Objectif : le contrat de « Ordre des couches d'écran », « Quel chemin » et « Repère, zone, ciseau » ; correction d'`AboveUI` (O5, écart mesuré en T0.1).
- Fichiers : `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs` (`SortOrder`), `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`, tests de `CasaEngine.Tests/Rendering/ScreenEffects/`.
- Étapes :
  1. `SortOrder` (`int?`, null par défaut, laissé par `Clear`).
  2. `Update` : choix du chemin. Couche d'écran à `SortOrder ?? ScreenLayerOrder.Veil` quand `SortOrder` est posé, ou quand `Layer` = `BelowUI` et que la caméra de la vue active n'est pas une `Camera2dComponent`, ou quand elle l'est mais que la plus basse des couches d'écran de la vue active, interface comprise, a un ordre inférieur ou égal à l'ordre du voile (O7, P2) ; sinon, en `BelowUI`, chemin 2D d'aujourd'hui ; en `AboveUI` sans `SortOrder`, chemin `IPostUIOverlay` d'aujourd'hui. Inscription et désinscription comme `UpdateAboveUIRegistration` (changement de couche, d'ordre, d'état, de caméra ou de vue, et `Dispose`).
  3. Dessin : taille = rectangle de la vue ; une seule fonction de dessin pour le voile plein, le volet et le **voile masqué** du `main` intégré (`SubmitMaskedOverlay`, P1), tous dans le repère d'écran de la vue ; quad soumis par `SubmitOverlay` ou `SubmitMaskedOverlay`, renderer de sprites vidé tout de suite avec `ResolveScreenSpaceFrame` à cette taille, `LinearColorActive` faux quand `Compose` tourne après le tonemap et gardé sinon (R3) ; ciseau du périphérique ; rien si le chemin a changé depuis `Update` (pas de double voile). La même fonction sert `AboveUI` (O5 : rectangle de la vue au lieu de `ScreenSizeWidth`/`ScreenSizeHeight`, `LinearColorActive` selon R3), sous caméra 2D comme sans.
  4. Tests sans périphérique (R5) : choix du chemin pour chaque combinaison (couche, `SortOrder`, caméra, ordre de la couche 2D, `InterfaceOrder` ≤ 100, une autre couche inscrite à un ordre ≤ 100 : P2), sur la vue active seulement ; voile masqué en espace écran sous caméra en perspective : quad du masque sur le rectangle de la vue (P1) ; vue `LayeredIntegerFit` selon ce que T0.3 a lu (sinon limite écrite) ; ordre d'inscription égal à `SortOrder` ; volet de chaque bord sur une vue 960 × 672 et sur un rectangle de vue partagée ; image étirée sur la zone ; `LinearColorActive` du cadre dans les deux cas de R3, par couche ; aucune allocation ; test de T0.2 (2) réécrit pour le nouveau contrat ; tests de T0.2 (1) inchangés et verts.
- Validation : build des deux solutions ; tests filtrés puis suite complète.
- Commit : `fix(screen-effects): draw the veil in screen space at its layer order under any camera`

### ⏳ T1.4 — Clé `sort_order` de l'action UI `fade_screen`

- Objectif : un écran de données peut poser l'ordre du voile qu'il lance.
- Fichiers : `CasaEngine/Framework/UI/MGUI/UIScreenCommandData.cs` (champ `SortOrder`, `int?`), `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs` (lecture), `CasaEngine/Framework/UI/DataDrivenScreen.cs` (contrôle : entier si présent), `CasaEngine/Framework/Application/GameManager.cs` (passage au service, `:490`), `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (écriture, clé omise si null), la ligne d'éditeur si l'éditeur d'écrans UI montre la clé `layer` de `fade_screen` (lu au lancement : aucune ligne trouvée en lisant `CasaEngine.Editor` et `CasaEngine.EditorServices` ; sinon c'est écrit), `docs/` du format d'écran UI (fichier lu au lancement), tests de `CasaEngine.Tests/UI/UIScreenAssetSerializationTests.cs`.
- Étapes :
  1. Clé optionnelle `sort_order` ; absente = null = ordre venu de `layer` (contenu existant inchangé) ; valeur non entière refusée avec un message qui nomme la commande, comme les autres champs de `fade_screen`.
  2. `GameManager.StartScreenFade` (changé par le `main` intégré, P1 : relu après T0.3) pose **toujours** `SortOrder` avant `Layer` : la valeur de la clé, ou null quand la clé est absente (P5), parce que `SortOrder` survit à `Clear` et qu'un ordre d'un fondu précédent ne doit pas s'appliquer en silence (même règle que l'O22 de `chantier/cutscene-seconds`).
  3. Tests : fichier sans la clé lu et réécrit à l'identique ; un fondu avec `sort_order` suivi d'un fondu sans la clé : le second pose `SortOrder` à null (P5) ; aller-retour avec la clé ; refus d'une valeur non entière ; `SortOrder` posé sur le service au lancement.
- Validation : build des deux solutions ; tests filtrés puis suite complète.
- Commit : `feat(ui): let a fade_screen action set the veil's layer order`

### ⏳ T1.5 — Captures après, identité 2D

- Objectif : prouver la couverture, l'ordre et l'identité au pixel du chemin 2D par défaut.
- Fichiers : `CasaEngine.Demos/Demos/ScreenEffectCoverageDemo.cs` (effet `tintover2d` : voile `tint` d'ordre 300, au-dessus de la couche 2D ; effet `tint2dbelow` : couche 2D à l'ordre 50, sous le voile par défaut ; noms définitifs à l'écriture), `docs/engine/demos-main-menu.md`, ce plan (« Mesures de T1.5 »).
- Étapes :
  1. Rejouer toutes les captures de T0.1 sur le moteur de T1.4, plus les deux effets nouveaux sous `front` et `ortho2d`.
  2. Sous chaque pose en perspective (`front`, `turned`, `behind`, `far`, `split` vue active) : 100 % des points de la grille portent la couleur attendue (hors cases des repères au-dessus du voile) ; particules et lignes 3D sous le voile ; trace en file de `Renderer2DComponent`, trace de `PostDraw` et étiquette d'interface au-dessus par défaut ; avec `tintover2d` et `tint2dbelow`, la trace en file sous le voile, sous les deux caméras ; volet sur la moitié gauche exacte de la vue ; en `split`, la vue non active n'est pas voilée et le voile ne déborde pas sur elle (R6) ; en `LinearHdr`, couleur de `tint` et de `tintabove` égale à celle de `Legacy` (tolérance écrite, R4, O5) ; `flash` avec bloom : pas de halo du voile ; octets alloués par image égaux à ceux de l'état `none` (R5).
  3. `ortho2d` (`Legacy` et `LinearHdr`, effets `BelowUI` par défaut) : empreintes et rapports **identiques** à ceux de la base fusionnée (`before-merged/`, T0.3 ; R2). Les écarts attendus sont seulement les exceptions nommées (P6) : `tintabove` en `LinearHdr`, et les états `BelowUI` sous caméra en perspective ; chacun est listé avec ses valeurs avant et après. Un écart arrête la tâche en ⚠️. `TileMapDemo` (`BelowUI`) : mêmes délais de capture qu'en T0.1, comparés à l'œil. `FrozenFrameDemo` : rapport `PASS` ; un écart de PNG n'est admis que s'il vient de O5 et est écrit.
- Validation : build des deux solutions ; rapports et empreintes comparés, résultat écrit ; aucune entrée synthétique.
- Commit : `test(screen-effects): measure veil coverage and screen layer order after the change`

### ⏳ T1.6 — Documentation

- Objectif : la doc dit ce que le code fait.
- Fichiers : `docs/engine/screen-effects.md` (en-tête `Verified against`, §1, §3 « le cran de rendu », §6 : remplacer la ligne 272 par le contrat des chemins et de l'ordre, préciser la limite de la vue active `:275-276`), la doc du pipeline de rendu qui décrit la composition de la vue et `Renderer2DComponent` (fichier lu au lancement), la doc du format d'écran UI (clé `sort_order`, si T1.4 ne l'a pas fait), `docs/engine/demos-main-menu.md`, [screen-effect-perspective-camera-tasks.md](screen-effect-perspective-camera-tasks.md) (O1 : renvoi vers ce plan), `docs/tasks/README.md`.
- Validation : `bash Tools/check-docs.sh --strict` (ou son portage Python, écrit dans la note).
- Commit : `docs(rendering): document the ordered screen-space layers and the screen-space veil`

## Phase 2 — Recette et vérification

### ⏳ T2.1 — Recette de l'auteur sur captures

- Objectif : faire valider l'image par l'auteur : captures avant et après de chaque pose, de `split`, du HDR et des démos 2D, avec les rapports. Les exceptions nommées (P6) sont montrées une à une, avant et après : `tintabove` en `LinearHdr` sous `front` et `ortho2d` ((56, 12, 136) → (128, 64, 192)) ; `tint`, `flash` et `wipe` `BelowUI` sous caméra en perspective, en `Legacy` et en `LinearHdr` ; l'accord de l'auteur porte sur chacune.
- Validation : accord écrit de l'auteur, cité dans la note ; sans accord, la tâche reste 🧪.
- Commit : `docs(tasks): record the below-UI coverage recipe`

### ⏳ T2.2 — Vérification indépendante

- Objectif : une relecture indépendante (agent `verifier`, modèle opus) du diff complet contre ce plan, l'ADR-0391 et les règles moteur (allocation, état GPU, API additive, séparation runtime et éditeur), plus un relancement des captures.
- Validation : verdict écrit dans la note ; chaque réserve appliquée ou remontée.
- Commit : `docs(tasks): record the independent verification of the below-UI coverage`

---

## Points ouverts

O1 à O6 sont retenus à leur recommandation par l'approbation du coordinateur du 2026-12-23 (SCREEN-EFFECT-BELOWUI-PV), O1 avec le fait corrigé de R1 et sa précision, O5 seulement si le protocole de R4 mesure un écart (il en a mesuré un en T0.1 : O5 s'applique). O1 et O4 sont amendés par la décision de l'auteur du 2026-12-23. O7 à O10, ouverts par l'amendement, sont répondus le 2026-12-23 : O10 par l'auteur, O7, O8 et O9 par le coordinateur (réponses citées dans chaque ligne). O9 reste un point ouvert pour plus tard (réglage de projet ou ligne d'éditeur). Le plan amendé passe par une courte revérification avant T0.3.

| Réf | Sujet | Recommandation (retenue) | Tâche concernée |
|---|---|---|---|
| O1 | **Amendé le 2026-12-23 par la décision de l'auteur** (ordre explicite des couches d'écran ; la place de la phase, option A, est gardée ; « file de `Renderer2DComponent` voilée » et « HUD par `UIView` » ne sont plus la règle). Texte d'avant : point d'insertion : avant l'interface dans `Compose` (option A, le voile couvre `Renderer2DComponent`) ou renderer d'écran avant `Renderer2DComponent` (option B, le voile reste sous le texte 2D, comme dans le chemin 2D). | **A.** Le besoin est « après la scène, avant l'interface » ; A connaît la vue, couvre les trois pipelines par construction et tombe après le tonemap pour un pipeline à phase de scène (R3). La file de `Renderer2DComponent` est utilisée par `ColorPipelineDemo.cs:546` et `NavigationDebugDraw2D` ; les traces des autres démos sont dessinées après le pipeline (précision de R1) ; l'écart est écrit dans l'ADR : un HUD au-dessus d'un fondu passe par `UIView`. B se rejette sur sa complexité (accroche par type de renderer dans deux boucles de vidage). | T0.4, T1.1, T1.2 |
| O2 | Chemin 2D : le garder tel quel (identité au pixel exigée) ou le passer lui aussi en espace écran (un seul chemin, mais le voile passerait au-dessus des particules, des lignes, du texte 2D et des sprites de la passe `UI` = 1000, et sortirait de la cible HDR). | **Le garder** dans ce chantier, identité prouvée par `TileMapDemo` et `ortho2d` (R2) ; décider de l'unification dans un chantier à part, sur les captures de T0.1, avec l'accord de l'auteur sur chaque différence d'image. | T1.3, T1.5 |
| O3 | Vues multiples : voile sur la vue active seulement, ou sur chaque vue. | **Vue active seulement**, comme `AboveUI` et la limite écrite ; un voile par vue (comme `SetManualCameraFade` par caméra de joueur) demanderait un état par vue dans le service, hors périmètre. | T1.3 |
| O4 | **Amendé le 2026-12-23** : interface et liste à part, mais pour des couches d'écran ordonnées où l'interface est une entrée (`IScreenLayer`, nom proposé), plus `IPreUIOverlay`. Texte d'avant : forme de l'API : interface `IPreUIOverlay` et liste à part, ou paramètre de phase sur l'inscription existante. | **Interface et liste à part**, symétriques de `IPostUIOverlay` : additif, aucun appelant existant touché ; nom définitif dans l'ADR-0391. | T0.4, T1.1 |
| O5 | `AboveUI` sans caméra 2D : il prend la taille de l'écran et non celle de la vue, et garde `LinearColorActive` en HDR (lu, à mesurer en T0.1). Le corriger ici ? | **Oui si T0.1 mesure un écart** avec le protocole de R4 (teinte intermédiaire) : même fonction de dessin, même repère, un test par couche ; sinon ne rien changer. Un écart mesuré est corrigé dans T1.3 et écrit dans l'ADR ; T0.1 l'a mesuré, exception nommée d'image (P6). | T0.1, T1.3, T2.1 |
| O6 | Démo : nouvelle démo dédiée ou état ajouté à la démo du directeur à horloge du jeu (branche `chantier/screen-fade-game-clock`, pas encore dans `main`). | **Nouvelle démo** sur `main` : elle ne dépend pas de l'autre branche, et la démo de l'autre branche (T1.5) en profitera après fusion. | T0.1 |
| O7 | Sous une caméra 2D, le voile par défaut garde son chemin d'aujourd'hui (passe 750, sous la couche 2D). Si une couche d'écran de la vue active, interface comprise, a un ordre inférieur ou égal à celui du voile, ce chemin ne peut pas tenir l'ordre (P2 : toute couche, pas seulement la couche 2D). | **Retenu par le coordinateur le 2026-12-23** (« O7 accepted as you recommend (pixel identity required only for the defaults) »). **Le voile passe alors en couche d'écran** à son ordre, sous la caméra 2D aussi : l'ordre demandé est tenu ; l'identité au pixel n'est exigée que pour les valeurs par défaut (contenu existant). Autre choix possible : refuser l'ordre (contrôle) ; écarté, car il demanderait au jeu de contourner. | T1.3, T1.5 |
| O8 | Ordre du voile dans une cutscene. La clé `layer` n'existe que sur `FadeScreenFrames`, action comptée en images que l'auteur retire (2026-12-23) ; `FadeScreen` (en secondes) n'a pas de clé `layer`. | **Aucune clé de cutscene dans ce plan.** Le plan `chantier/cutscene-seconds`, qui définit la forme en secondes du fondu à couche, porte `layer` et `sort_order` ensemble ; ce plan-ci lui fournit `ScreenEffectService.SortOrder`. **Confirmé par le coordinateur le 2026-12-23** : « the cutscene-seconds plan carries the layer and sort_order keys of the seconds FadeScreen action, not this plan ». | T0.4, T1.3 |
| O9 | « Editable order » pour la couche 2D et pour l'interface : `Renderer2DComponent` est un composant du jeu, ni sérialisé ni montré par l'éditeur ; une vue (`RenderView`) est construite par le code. | **Retenu par le coordinateur le 2026-12-23** (« code only for now, no project setting or editor row; write it as an open point »). **Propriétés modifiables par le code** (`Renderer2DComponent.ScreenLayerOrder`, `RenderView.InterfaceOrder`), comme `Canvas.sortingOrder` est une propriété de script ; un réglage de projet ou une ligne d'éditeur serait un changement de format, hors périmètre sauf demande. **Reste ouvert** : un ordre réglable dans un réglage de projet ou une ligne d'éditeur pour la couche 2D et l'interface, à décider plus tard par l'auteur. Le voile, lui, est réglable dans un asset (`fade_screen`, T1.4). | T1.1, T1.2 |
| O10 | « By default the veil sits above the scene » et « the existing demos keep their current look » se contredisent sous une caméra 2D : le voile d'aujourd'hui y est sous les particules et les lignes 3D (mesuré en T0.1, `ortho2d`), et O2 garde ce chemin. | **Décidé par l'auteur le 2026-12-23** : « today's look wins under a 2D camera: by default nothing changes in 2D (the veil stays under particles and 3D lines); a game may change the order if it wants ». **L'aspect d'aujourd'hui l'emporte sous une caméra 2D** (identité au pixel, O2) ; « au-dessus de la scène » vaut sous toute autre caméra et pour tout ordre explicite. L'unification reste un chantier à part (O2). | T0.4, T1.3 |

## Ordre de fusion

1. **Ce chantier d'abord** : `chantier/screen-effect-belowui-coverage` dans `main`, après T2.1 et T2.2.
2. Puis `main` fusionné dans `chantier/screen-fade-game-clock` (commit de fusion) ; ses tâches T1.5 (démo du flash `BelowUI` sous caméra en perspective) et T1.6 (recette) sont débloquées (son O11) et faites sur cette base ; puis cette branche dans `main`.
- Recouvrement attendu, textuel seulement : `docs/engine/screen-effects.md`, `docs/decisions/README.md` (ADR-0388 de l'autre branche, ex-0361, et ADR-0391 de celle-ci), `docs/tasks/README.md`. Le code ne se recoupait pas avant l'amendement : l'autre branche touche `ScreenEffectService`, le directeur et la fabrique de coroutines ; celle-ci `ScreenEffectComponent`, `RenderView` et `DefaultUICompositionService`. Depuis l'amendement du 2026-12-23, celle-ci ajoute aussi `SortOrder` à `ScreenEffectService` (T1.3) : recouvrement de code attendu dans ce fichier, propriété additive, résolu à la fusion.
- L'ordre inverse est possible mais laisserait les T1.5 et T1.6 de l'autre branche bloquées dans `main` : non recommandé.
- Conséquence pour T1.5 de l'autre branche : sa trace est dessinée dans `PostDraw` (`CutsceneManualClockDemo.cs:235-262`), après le pipeline : elle reste au-dessus du voile (précision de R1). Une trace passée par la file de `Renderer2DComponent` reste elle aussi au-dessus du voile par défaut (amendement du 2026-12-23), sauf si la démo lui donne un ordre plus bas.

## Hors périmètre

- Un voile par vue, ou sur toutes les vues d'un écran partagé (O3).
- L'unification des chemins 2D et en perspective (O2).
- Les bandes d'une vue à résolution virtuelle (portée `Window` d'ADR-0294) pour ce voile.
- Une pile d'effets d'écran ; un volet en diagonale, au milieu ou par masque (ADR-0172, limites écrites).
- L'aperçu des cutscenes de l'éditeur, qui dessine son propre voile.
- Le fondu au pas d'une horloge du jeu (branche `chantier/screen-fade-game-clock`, ADR-0388, ex-0361).
- Le fondu du son couplé au voile (option des fondus de caméra d'Unreal) : aucune des deux branches n'y touche (R7).
- L'ordre du voile posé par une cutscene (O8, plan `chantier/cutscene-seconds`).
- Un ordre sérialisé ou montré par l'éditeur pour la couche 2D et pour l'interface (O9).
- L'ordre des surcouches après l'interface (image figée, voile `AboveUI` sans ordre explicite) par rapport aux couches d'écran : elles restent au-dessus de toutes.
