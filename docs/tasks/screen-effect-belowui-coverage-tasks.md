# Plan agent IA — Voile d'écran `BelowUI` en espace écran sous toute caméra

« **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

Plan d'un chantier moteur (rendu) : un effet d'écran de la couche `ScreenEffectLayer.BelowUI` (fondu de couleur, flash additif, volet) couvre **toute la vue sous toute caméra**, 2D ou en perspective, quelle que soit sa pose, dessiné en **espace écran** après toute la scène 3D, particules comprises, et avant l'interface. ADR réservée : **ADR-0364**.

Besoin, décrit de façon générique d'après la demande du coordinateur du 2026-12-23 : un jeu à caméra en perspective joue un flash ou un fondu sous l'interface ; aujourd'hui ce voile est un rectangle du monde, projeté par la caméra, et ne couvre la vue que pour certaines poses (note « Couverture de `BelowUI` aujourd'hui » du plan `screen-fade-game-clock-tasks.md`, branche `chantier/screen-fade-game-clock`, et point O1 de [screen-effect-perspective-camera-tasks.md](screen-effect-perspective-camera-tasks.md)).

**État : approuvé par le coordinateur en l'absence de l'auteur, 2026-12-23, sur SCREEN-EFFECT-BELOWUI-PV.** La vérification indépendante du plan (SCREEN-EFFECT-BELOWUI-PV, commit du plan `7918b5717`) a rendu « APPROVE avec réserves » ; les réserves R1 à R7 sont appliquées dans ce fichier telles qu'écrites ; O1 à O6 sont pris à leur recommandation (O1 en A avec le fait corrigé de R1, O5 seulement si le protocole de R4 mesure un écart). Le lancement est donné par la même approbation ; exécution dans l'ordre du plan.

Réserves appliquées :

- **R1** : `Renderer2DComponent` est une couche 2D en espace écran (`SpriteBatch.Begin` sans matrice, `Renderer2DComponent.cs:142-147`), citée par 18 fichiers de démos et par `NavigationDebugDraw2D`. Sous une caméra qui n'est pas 2D, l'option A voile ce que sa **file** contient (`DrawSprite`, `DrawText`, `DrawLine`, vidés dans le pipeline) ; l'écart est écrit dans « Équivalent moderne », dans O1 et dans l'ADR-0364 : un HUD qui doit rester au-dessus d'un fondu passe par `UIView`. T0.1 et T1.3 ont un repère « trace `Renderer2DComponent` en haut à gauche ».
  - **Précision de l'exécutant, 2026-12-23, lue dans le code** : seuls `ColorPipelineDemo.cs:546` (`DrawText`) et `NavigationDebugDraw2D` passent par la file. Les 17 autres fichiers de démos, dont `CutsceneManualClockDemo.cs:243-262`, `CutsceneCameraShotDemo.cs:192-213` et `AnimationBlendDemo.Hud.cs:20-98`, dessinent leur trace avec `Renderer2DComponent.SpriteBatch` dans `Demo.PostDraw`, appelé par `DemosGame.AfterRenderPipeline` (`CasaEngine.Demos/DemosGame.cs:641-649`), lui-même appelé après `RenderPipeline.Render` (`CasaEngine/Framework/Application/CasaEngineGame.cs:879-884`), donc après l'interface : ces traces ne sont voilées ni aujourd'hui ni après ce chantier. La démo de T0.1 porte les deux repères (trace en file, trace en `PostDraw`) pour le mesurer.
- **R2** : `FrozenFrameDemo` dessine son voile en `AboveUI` (`FrozenFrameDemo.cs:205-206`) : il ne prouve pas l'identité du chemin 2D `BelowUI`. Référence 2D `BelowUI` : `TileMapDemo` et l'état `ortho2d` ; `FrozenFrameDemo` reste une non-régression d'`AboveUI` et de l'image figée.
- **R3** : « après le tonemap » ne vaut que pour un pipeline `IScenePhaseViewPipeline` avec `SupportsScenePhase` (`RenderPipeline.cs:1135-1136`). `OverlayViewPipeline` (éditeur) ne l'implémente pas : en `LinearHdr` son `Compose` tourne dans la cible HDR, le voile y est tonemappé comme l'interface et doit garder `LinearColorActive` ; il passe aussi au-dessus de la grille et des gizmos. Limites écrites dans T1.2, l'ADR et la doc.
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
- sous une vue dont la caméra n'est pas une `Camera2dComponent`, le voile `BelowUI` **dessiné en espace écran**, dans un repère qui couvre le rectangle de la vue, au point d'insertion fixé par O1 (après les particules, les lignes 3D, les reflets d'objectif et `Renderer2DComponent`, avant `UIView.Draw()`), en couleurs d'affichage dans le pipeline HDR ;
- la **zone d'un volet** (`Coverage`, `WipeEdge`, `GetCoveredArea`) et une **image** (`SetOverlayPicture`) calculées sur le rectangle de la vue, en pixels de sa cible ;
- sous une caméra 2D, un rendu **identique au pixel** à celui d'aujourd'hui (chemin inchangé, O2), prouvé par captures avant et après ;
- **aucune allocation** par image une fois l'effet actif, prouvée par test ;
- les **tests**, la **démo**, la correction de la documentation (`docs/engine/screen-effects.md:272` et §3), l'**ADR-0364**, la **recette de l'auteur sur captures** et une **vérification indépendante**.

Le format des assets, `ScreenEffectService`, les actions de cutscene et d'écran UI, la couche `AboveUI` (sauf O5) et le chemin 2D ne changent pas. Le reste est dans « Hors périmètre ».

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

**Écart assumé (O1, R1)** : sous une caméra qui n'est pas 2D, le voile `BelowUI` couvre ce que la file de `Renderer2DComponent` dessine (API 2D immédiate de bas niveau, pas l'interface du moteur), alors que sous une caméra 2D cette file passe au-dessus du voile. `BelowUI` veut dire « sous le système d'interface » (`UIView`) : un HUD qui doit rester au-dessus d'un fondu passe par `UIView`, comme un canvas de HUD trié au-dessus d'un canvas de fondu (Unity) ou un `CanvasLayer` d'indice plus haut (Godot). Ce qu'un jeu dessine après le pipeline (par exemple `Demo.PostDraw` des démos) n'est voilé dans aucun cas.

**Limite (R3)** : la place « après le tonemap » ne vaut que pour un pipeline de vue qui sépare la scène de l'interface (`IScenePhaseViewPipeline`, `SupportsScenePhase`, `RenderPipeline.cs:1135-1136`). Les vues de l'éditeur (`OverlayViewPipeline`, qui ne l'implémente pas) composent leur interface dans la cible HDR en `LinearHdr` : le voile y est tonemappé comme leur interface, et il passe au-dessus de la grille et des gizmos (`OverlayViewPipeline.RenderUIOverlay`, `:154-162`), comme le voile `AboveUI` aujourd'hui.

## Options

### A. Une phase « avant l'interface » dans la composition de la vue (recommandée)

`DefaultUICompositionService.Compose` dessine, avant `view.UIView?.Draw()`, des surcouches inscrites sur la vue pour cette phase, comme il dessine déjà les `IPostUIOverlay` après. `ScreenEffectComponent` s'y inscrit sur la vue active en `BelowUI` quand sa caméra n'est pas 2D, et y dessine son quad dans le repère d'écran de la vue. Ce point est atteint par les trois pipelines (ADR-0033), après tous les renderers, et après le tonemap en HDR (`RenderHdrView`, `:1210-1215`) : le voile est en couleurs d'affichage, sans bloom ni courbe. La vue est connue (caméra, rectangle, ciseau). Coût : une liste préallouée de plus sur `RenderView`, une boucle dans `Compose`, une API additive.

### B. Un renderer d'écran dans la liste des renderers, avant `Renderer2DComponent`

Un `IViewFlushableRenderer` et `IPostTonemapRenderer` placé entre `LensFlareRendererComponent` et `Renderer2DComponent`. Le voile resterait sous `Renderer2DComponent`, comme dans le chemin 2D. Mais `Flush(in RenderFrame, RenderStats)` ne reçoit pas la vue : il faudrait retrouver la vue active et sa caméra par `frame.Camera`, et la liste des renderers est construite par le jeu (`CasaEngineGame.cs:555-565`). Plus de couplage, sans gain sur le besoin (« avant l'interface »). Écartée sauf réponse contraire à O1.

### C. Un rectangle du monde placé devant la caméra en perspective

Calculer un quad du monde collé au plan proche de la caméra. Il dépend du plan proche, du champ de vision, de la profondeur (test désactivé ou pas), et reste dans la file des sprites, donc sous les particules et dans la cible HDR. C'est un contournement de l'absence de repère d'écran, pas un équivalent moderne. Écartée.

## Contrat proposé (option A)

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
| reflets d'objectif, `Renderer2DComponent` | scène | après le tonemap |
| **voile `BelowUI`** | **avant `UIView.Draw()`** | **avant `UIView.Draw()`, après le tonemap** |
| interface (`UIView.Draw()`) | | |
| `IPostUIOverlay` (image figée -100, voile `AboveUI` 0) | | |
| passe plein écran à historique (ADR-0288) | après | après |

- Le voile couvre `Renderer2DComponent` sous une caméra qui n'est pas 2D (O1). L'image figée (ADR-0086) reste dessinée après l'interface, au-dessus du voile `BelowUI`, comme aujourd'hui.
- Profondeur : aucun test (`ignoresDepth: true`, comme aujourd'hui) ; en HDR la profondeur de la scène n'est pas dans la destination.
- Couleur : quand la vue passe par la cible HDR **et** que son pipeline sépare la scène de l'interface (`Compose` après le tonemap), la destination est en couleurs d'affichage : le repère d'écran pose `LinearColorActive = false` sur l'environnement du cadre. Quand le pipeline ne sépare pas la scène (`OverlayViewPipeline`, R3), `Compose` tourne dans la cible HDR : le cadre garde `LinearColorActive` tel quel, sinon la couleur serait décodée deux fois. Le composant ne voit pas lui-même quel cas s'applique ; la façon de le savoir (par exemple une information posée sur le cadre par `RenderPipeline`) est fixée en T1.2 après lecture et écrite dans l'ADR. À confirmer par la mesure de T0.1 (protocole R4) ; O5 pour `AboveUI`.

### Repère, zone, ciseau

- Taille : le **rectangle de la vue** (`frame.ViewportRect`, en pixels de sa cible), pas `ScreenSizeWidth`/`ScreenSizeHeight`. Le repère d'écran est `ResolveScreenSpaceFrame` à cette taille : une unité = un pixel de la vue.
- Volet : `GetCoveredArea(largeur, hauteur, …)` sur cette taille ; la bande touche le bord demandé de la vue, arrondie au pixel comme aujourd'hui. Image (`SetOverlayPicture`) : étirée sur la zone couverte, comme aujourd'hui.
- Ciseau : le ciseau du périphérique au moment du dessin, comme `AboveUI` (`Draw`, `:194-196`).
- Vue à cible propre (résolution virtuelle à tampon, ADR-0087) : le voile couvre la cible à la taille virtuelle, le présentateur l'agrandit ; les bandes autour de l'image ne sont pas couvertes (comme la portée `View` d'ADR-0294).
- Plusieurs vues : seule la **vue active** reçoit le voile (O3), comme `AboveUI` et la limite écrite (`screen-effects.md:275-276`) ; une vue non active n'est pas voilée, et le voile ne déborde pas du rectangle de la vue active (R6).

### API (additive, nom définitif fixé par l'ADR-0364, O4)

- `IPreUIOverlay` (même signature que `IPostUIOverlay.Draw`), `RenderView.RegisterPreUIOverlay(overlay, order)`, `UnregisterPreUIOverlay`, `PreUIOverlays` (jamais null, tableau vide partagé), même liste préallouée et même insertion stable que les surcouches après l'interface ; `PreUIOverlayOrder.Default` = 0.
- `DefaultUICompositionService.Compose` : surcouches avant l'interface, puis `UIView.Draw()`, puis surcouches après l'interface.
- `ScreenEffectComponent` implémente `IPreUIOverlay` de façon explicite (les deux interfaces ont la même méthode `Draw`).
- Aucun champ sérialisé, aucun changement de `ScreenEffectService`, aucune action de cutscene ou d'écran UI.

### Allocation

- Inscription et désinscription : ajout ou retrait dans une liste préallouée, une fois par changement d'état, jamais par image. `Compose` et le dessin du voile n'allouent pas (boucle `for`, `RenderFrame` est une `readonly struct`, aucune closure).
- Mesure (R5) : le `Flush` du renderer de sprites demande un `GraphicsDevice`. Les tests sans périphérique mesurent l'inscription, `Compose` avec une surcouche inscrite et `SubmitOverlay` avec une texture explicite (patron de `ScreenEffectComponentViewSizeTests`) ; la démo mesure `GC.GetAllocatedBytesForCurrentThread` autour de N images avec le voile actif, et écrit le résultat dans son rapport.

## Décisions verrouillées

Verrouillées par l'approbation du coordinateur du 2026-12-23 (SCREEN-EFFECT-BELOWUI-PV), réserves R1 à R7 appliquées, O1 à O6 à leur recommandation.

| Réf | Décision |
|---|---|
| D1 | Option A : une phase de surcouches d'écran avant l'interface dans `DefaultUICompositionService.Compose`, atteinte par les trois pipelines de vue ; interface `IPreUIOverlay` et liste à part (O4). |
| D2 | Sous une caméra qui n'est pas 2D, le voile `BelowUI` est dessiné dans cette phase, en espace écran, sur le rectangle de la vue active seulement (O3), après le tonemap en HDR pour un pipeline à phase de scène (R3) ; `Update` ne le met plus en file. La file de `Renderer2DComponent` passe sous le voile dans ce cas (O1, R1). |
| D3 | Sous une caméra 2D, le chemin d'aujourd'hui est gardé tel quel (O2) ; l'identité au pixel est prouvée par `TileMapDemo` et l'état `ortho2d` (R2). |
| D4 | Aucune allocation par image (mesure R5) ; API additive ; aucun format d'asset ni service modifié. |
| D5 | `AboveUI` n'est corrigé que si le protocole de R4 mesure un écart (O5) ; il partage alors la fonction de dessin, avec un test par couche. |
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
     - caméras : `front` (œil (0 ; 2,6 ; 7), cible (0 ; 0,9 ; 0), 45° vertical) ; `turned` (même œil, regard le long de +x : le plan z = 0 vu par la tranche) ; `behind` (œil derrière le plan, regard vers −z) ; `far` (œil à une distance où le rectangle du plan ne remplit plus la vue) ; `ortho2d` (caméra `Camera2dComponent`) ; `split` (deux vues côte à côte, la vue active à gauche, en perspective) ; `buffered` (vue à cible propre de résolution virtuelle, ADR-0087, si une démo peut la poser par le code ; sinon le cas est couvert par T1.2 seulement, et c'est écrit) ;
     - effets : `none` ; `fade` (noir, alpha 128, `AlphaBlend`) ; `flash` (blanc, `Additive`) ; `wipe` (noir opaque, bord gauche, couverture 0,5) ; `tint` (128, 64, 192, alpha 255, `AlphaBlend`, R4) en `BelowUI` ; `tintabove` (le même en `AboveUI`, R4) ; tous posés par `SetOverlay` ou `StartFadeFrames` à 0 image (aucune rampe en cours au moment de la capture). `wipe` passe par `StartFadeFrames` à 0 image parce que c'est la seule API du service qui pose une couverture partielle ; aucune forme en secondes n'existe pour le volet. Ce n'est ni une action ni une clé de cutscene. Cet usage est signalé au coordinateur, suite à la décision de l'auteur du 2026-12-23 (les cutscenes passent en secondes).
     - bloom : `CASAENGINE_SCREEN_EFFECT_COVERAGE_BLOOM=1` active le bloom de l'environnement du monde (en `LinearHdr`), pour mesurer l'effet du bloom sur `flash` (R4).
  4. Relevé de pixels sur le modèle de `FrozenFrameDemo` (`CASAENGINE_DEMO_PIXELS_PATH`) : lecture du back buffer à l'image de capture ; rapport avec la part de la vue (grille de points, par exemple 16 × 12) qui porte la couleur attendue du voile, la valeur lue sur des repères nommés (coins, centre, particule, ligne 3D, trace en file de `Renderer2DComponent` en haut à gauche, trace de `PostDraw`, étiquette d'interface, et en `split` un repère dans la vue non active, R6), une empreinte SHA-256 des pixels bruts de la vue (pour l'identité de T1.3), et les octets alloués par le thread de jeu sur N images avec le voile actif (`GC.GetAllocatedBytesForCurrentThread`, R5) ; PNG de la vue.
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
  2. Chemin sans caméra 2D, aujourd'hui : le quad est mis en file au centre (0, 0, 0) et à la taille de l'écran ; test marqué comme le comportement qui change en T1.2 (il est réécrit là, pas supprimé en silence).
  3. Ordre de `Compose` : un faux `UIView` et un faux `IPostUIOverlay` enregistrent l'ordre des appels (UI, puis surcouches).
- Validation : tests filtrés verts ; suite complète.
- Commit : `test(screen-effects): characterize the below-UI overlay under 2D and perspective cameras`
- Fait le 2026-12-23. Fichier nouveau `CasaEngine.Tests/Rendering/ScreenEffects/ScreenEffectComponentBelowUICoverageTests.cs`, sept tests sans périphérique : (1) sous une `Camera2dComponent` de 320 × 240 centrée sur (100, 50), le quad est mis en file à ce centre, à cette taille, à la passe 750, sans test de profondeur ; volet de couverture 0,5 sur chacun des quatre bords (gauche (20, 50) 160 × 240, droite (180, 50) 160 × 240, haut (100, 110) 320 × 120, bas (100, −10) 320 × 120) ; (2) sous une `PerspectiveCameraComponent`, le quad est mis en file à l'origine, à la taille de l'écran (960 × 672) prise pour des unités du monde, marqué dans le code comme le test que T1.2 réécrit ; (3) `Compose` appelle `UIView.Draw()` puis les `IPostUIOverlay`.
- Validation : tests filtrés 7 réussis ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` 14214 réussis, 0 échec ; build de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` 0 erreur.

### ⏳ T0.3 — ADR-0364

- Objectif : enregistrer D1 à D4 et les réponses aux points ouverts.
- Fichiers : `docs/decisions/0364-the-below-ui-screen-veil-draws-in-screen-space.md` (titre définitif à l'écriture), `docs/decisions/README.md`.
- Étapes : skill `adr` ; contexte (faits de « État vérifié » et mesures de T0.1) ; décision (phase avant l'interface, chemin par type de caméra, repère et zone sur le rectangle de la vue, vue active, couleurs d'affichage pour un pipeline à phase de scène) ; conséquences (écart 2D ; file de `Renderer2DComponent` voilée sous une caméra qui n'est pas 2D, un HUD au-dessus d'un fondu passe par `UIView` ; ce qui est dessiné après le pipeline n'est pas voilé ; vues de l'éditeur : voile tonemappé avec leur interface en `LinearHdr` et au-dessus de la grille et des gizmos, R3 ; image figée au-dessus) ; « See also » ADR-0033, ADR-0034, ADR-0172, ADR-0288. Statut `Proposed`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record the screen-space below-UI veil (ADR-0364)`

## Phase 1 — Voile en espace écran

### ⏳ T1.1 — Phase de surcouches avant l'interface

- Objectif : `IPreUIOverlay`, inscription sur `RenderView`, appel dans `DefaultUICompositionService.Compose` avant `UIView.Draw()`.
- Fichiers : `CasaEngine/Framework/Rendering/IPreUIOverlay.cs` et `PreUIOverlayOrder.cs` (nouveaux, noms selon O4), `CasaEngine/Framework/Rendering/RenderView.cs`, `CasaEngine/Framework/Rendering/DefaultUICompositionService.cs`, tests.
- Étapes :
  1. Liste et ordres préalloués (capacité 4), insertion stable, double inscription ignorée, retrait sans effet si absent ; `PreUIOverlays` jamais null.
  2. `Compose` : boucle `for` sur les surcouches avant l'interface, puis `UIView.Draw()`, puis les surcouches après l'interface (inchangé).
  3. Tests : ordre des appels (avant, UI, après) ; ordre entre deux surcouches avant l'interface ; aucune allocation d'un `Compose` avec une surcouche inscrite (`GC.GetAllocatedBytesForCurrentThread`).
- Validation : build des deux solutions ; tests.
- Commit : `feat(rendering): compose screen overlays before a view's interface`

### ⏳ T1.2 — Voile `BelowUI` en espace écran sous une caméra qui n'est pas 2D

- Objectif : le contrat de « Quel chemin » et « Repère, zone, ciseau ».
- Fichiers : `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`, tests de `CasaEngine.Tests/Rendering/ScreenEffects/`.
- Étapes :
  1. `Update` : en `BelowUI`, si la caméra de la vue active est une `Camera2dComponent`, chemin d'aujourd'hui inchangé ; sinon, aucune mise en file, inscription comme surcouche avant l'interface sur la vue active (même logique que `UpdateAboveUIRegistration`, désinscription au changement de couche, d'état, de caméra ou de vue, et dans `Dispose`).
  2. Dessin avant l'interface : taille = rectangle de la vue ; quad soumis par `SubmitOverlay` (centre à l'origine), renderer vidé tout de suite avec `ResolveScreenSpaceFrame` à cette taille, `LinearColorActive` faux quand `Compose` tourne après le tonemap et gardé sinon (R3) ; ciseau du périphérique ; rien si la caméra de la vue est devenue 2D. Si T0.1 mesure un écart d'`AboveUI` (O5), la même fonction de dessin sert les deux couches.
  3. Tests sans périphérique (R5) : inscription exactement quand `BelowUI` ∧ `Active` ∧ caméra non 2D, sur la vue active seulement ; aucune mise en file dans ce cas ; volet de chaque bord : les coins de la zone couverte tombent sur les bords attendus de l'espace de découpe pour une vue 960 × 672 et pour un rectangle de vue partagée ; image étirée sur la zone ; `LinearColorActive` du cadre d'écran dans les deux cas de R3 ; aucune allocation sur l'inscription, `Compose` et `SubmitOverlay` avec une texture explicite ; T0.2 (2) réécrit pour le nouveau contrat ; T0.2 (1) inchangé et vert ; un test par couche si O5 s'applique.
- Validation : build des deux solutions ; tests filtrés puis suite complète.
- Commit : `fix(screen-effects): draw the below-UI veil in screen space under any camera`

### ⏳ T1.3 — Captures après, identité 2D

- Objectif : prouver la couverture et l'identité au pixel du chemin 2D.
- Fichiers : ce plan (« Mesures de T1.3 »).
- Étapes :
  1. Rejouer toutes les captures de T0.1 sur le moteur de T1.2.
  2. Sous chaque pose en perspective (`front`, `turned`, `behind`, `far`, `split` vue active) : 100 % des points de la grille portent la couleur attendue ; particules, lignes 3D et trace en file de `Renderer2DComponent` (en haut à gauche) sous le voile ; trace de `PostDraw` et étiquette d'interface au-dessus ; volet sur la moitié gauche exacte de la vue ; en `split`, la vue non active n'est pas voilée et le voile ne déborde pas sur elle (R6) ; en `LinearHdr`, couleur de `tint` égale à celle de `Legacy` (tolérance écrite, R4) ; `flash` avec bloom : pas de halo du voile ; octets alloués par image : 0 sur la mesure de la démo (R5).
  3. `ortho2d` (Legacy et LinearHdr, effets `BelowUI`) : empreintes de pixels et rapports **identiques** à ceux de T0.1 (R2). Un écart arrête la tâche en ⚠️. `TileMapDemo` (`BelowUI`) : mêmes délais de capture qu'en T0.1, comparés à l'œil (la rampe dépend du temps, voir la note de T0.1). `FrozenFrameDemo` : rapport `PASS` et PNG identiques (non-régression d'`AboveUI` et de l'image figée ; un écart n'est admis que s'il vient de O5 et est écrit).
- Validation : rapports et empreintes comparés, résultat écrit ; aucune entrée synthétique.
- Commit : `test(screen-effects): measure below-UI veil coverage after the fix`

### ⏳ T1.4 — Documentation

- Objectif : la doc dit ce que le code fait.
- Fichiers : `docs/engine/screen-effects.md` (en-tête `Verified against`, §1, §3 « le cran de rendu », §6 : remplacer la ligne 272 par le contrat des deux chemins, préciser la limite de la vue active `:275-276`), `docs/engine/demos-main-menu.md` si T0.1 ne l'a pas fait, [screen-effect-perspective-camera-tasks.md](screen-effect-perspective-camera-tasks.md) (O1 : renvoi vers ce plan), `docs/tasks/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(screen-effects): document the screen-space below-UI veil`

## Phase 2 — Recette et vérification

### ⏳ T2.1 — Recette de l'auteur sur captures

- Objectif : faire valider l'image par l'auteur : captures avant et après de chaque pose, de `split`, du HDR et des démos 2D, avec les rapports.
- Validation : accord écrit de l'auteur, cité dans la note ; sans accord, la tâche reste 🧪.
- Commit : `docs(tasks): record the below-UI coverage recipe`

### ⏳ T2.2 — Vérification indépendante

- Objectif : une relecture indépendante (agent `verifier`, modèle opus) du diff complet contre ce plan, l'ADR-0364 et les règles moteur (allocation, état GPU, API additive, séparation runtime et éditeur), plus un relancement des captures.
- Validation : verdict écrit dans la note ; chaque réserve appliquée ou remontée.
- Commit : `docs(tasks): record the independent verification of the below-UI coverage`

---

## Points ouverts

O1 à O6 sont retenus à leur recommandation par l'approbation du coordinateur du 2026-12-23 (SCREEN-EFFECT-BELOWUI-PV), O1 avec le fait corrigé de R1 et sa précision, O5 seulement si le protocole de R4 mesure un écart.

| Réf | Sujet | Recommandation (retenue) | Tâche concernée |
|---|---|---|---|
| O1 | Point d'insertion : avant l'interface dans `Compose` (option A, le voile couvre `Renderer2DComponent`) ou renderer d'écran avant `Renderer2DComponent` (option B, le voile reste sous le texte 2D, comme dans le chemin 2D). | **A.** Le besoin est « après la scène, avant l'interface » ; A connaît la vue, couvre les trois pipelines par construction et tombe après le tonemap pour un pipeline à phase de scène (R3). La file de `Renderer2DComponent` est utilisée par `ColorPipelineDemo.cs:546` et `NavigationDebugDraw2D` ; les traces des autres démos sont dessinées après le pipeline (précision de R1) ; l'écart est écrit dans l'ADR : un HUD au-dessus d'un fondu passe par `UIView`. B se rejette sur sa complexité (accroche par type de renderer dans deux boucles de vidage). | T0.3, T1.1, T1.2 |
| O2 | Chemin 2D : le garder tel quel (identité au pixel exigée) ou le passer lui aussi en espace écran (un seul chemin, mais le voile passerait au-dessus des particules, des lignes, du texte 2D et des sprites de la passe `UI` = 1000, et sortirait de la cible HDR). | **Le garder** dans ce chantier, identité prouvée par `TileMapDemo` et `ortho2d` (R2) ; décider de l'unification dans un chantier à part, sur les captures de T0.1, avec l'accord de l'auteur sur chaque différence d'image. | T1.2, T1.3 |
| O3 | Vues multiples : voile sur la vue active seulement, ou sur chaque vue. | **Vue active seulement**, comme `AboveUI` et la limite écrite ; un voile par vue (comme `SetManualCameraFade` par caméra de joueur) demanderait un état par vue dans le service, hors périmètre. | T1.2 |
| O4 | Forme de l'API : interface `IPreUIOverlay` et liste à part, ou paramètre de phase sur l'inscription existante. | **Interface et liste à part**, symétriques de `IPostUIOverlay` : additif, aucun appelant existant touché ; nom définitif dans l'ADR-0364. | T0.3, T1.1 |
| O5 | `AboveUI` sans caméra 2D : il prend la taille de l'écran et non celle de la vue, et garde `LinearColorActive` en HDR (lu, à mesurer en T0.1). Le corriger ici ? | **Oui si T0.1 mesure un écart** avec le protocole de R4 (teinte intermédiaire) : même fonction de dessin, même repère, un test par couche ; sinon ne rien changer. Un écart mesuré est corrigé dans T1.2 et écrit dans l'ADR. | T0.1, T1.2 |
| O6 | Démo : nouvelle démo dédiée ou état ajouté à la démo du directeur à horloge du jeu (branche `chantier/screen-fade-game-clock`, pas encore dans `main`). | **Nouvelle démo** sur `main` : elle ne dépend pas de l'autre branche, et la démo de l'autre branche (T1.5) en profitera après fusion. | T0.1 |

## Ordre de fusion

1. **Ce chantier d'abord** : `chantier/screen-effect-belowui-coverage` dans `main`, après T2.1 et T2.2.
2. Puis `main` fusionné dans `chantier/screen-fade-game-clock` (commit de fusion) ; ses tâches T1.5 (démo du flash `BelowUI` sous caméra en perspective) et T1.6 (recette) sont débloquées (son O11) et faites sur cette base ; puis cette branche dans `main`.
- Recouvrement attendu, textuel seulement : `docs/engine/screen-effects.md`, `docs/decisions/README.md` (ADR-0361 et ADR-0364), `docs/tasks/README.md`. Le code ne se recoupe pas : l'autre branche touche `ScreenEffectService`, le directeur et la fabrique de coroutines ; celle-ci `ScreenEffectComponent`, `RenderView` et `DefaultUICompositionService`.
- L'ordre inverse est possible mais laisserait les T1.5 et T1.6 de l'autre branche bloquées dans `main` : non recommandé.
- Conséquence pour T1.5 de l'autre branche : sa trace est dessinée dans `PostDraw` (`CutsceneManualClockDemo.cs:235-262`), après le pipeline : elle reste au-dessus du voile (précision de R1). Une trace passée par la file de `Renderer2DComponent` serait voilée sous sa caméra en perspective ; sa recette doit le prévoir.

## Hors périmètre

- Un voile par vue, ou sur toutes les vues d'un écran partagé (O3).
- L'unification des chemins 2D et en perspective (O2).
- Les bandes d'une vue à résolution virtuelle (portée `Window` d'ADR-0294) pour ce voile.
- Une pile d'effets d'écran ; un volet en diagonale, au milieu ou par masque (ADR-0172, limites écrites).
- L'aperçu des cutscenes de l'éditeur, qui dessine son propre voile.
- Le fondu au pas d'une horloge du jeu (branche `chantier/screen-fade-game-clock`, ADR-0361).
- Le fondu du son couplé au voile (option des fondus de caméra d'Unreal) : aucune des deux branches n'y touche (R7).
