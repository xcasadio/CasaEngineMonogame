# Plan agent IA — Caméras visibles dans la vue de l'éditeur : icône, frustum, aperçu en incrustation, « voir à travers »

Plan d'exécution d'une demande de l'auteur du 2026-12-01 : une caméra du monde n'a aucun visuel dans la vue de l'éditeur, on ne sait pas où elle regarde.
Les décisions D1 → D3 ci-dessous ont été arbitrées avec l'auteur le 2026-12-01 : **ce plan les applique, il ne les rediscute pas**. Les points P1 → P8 sont des arbitrages proposés par l'agent, à valider avec le plan.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Dans la vue de l'éditeur, en mode édition :

1. **Icône.** Chaque caméra du monde est marquée par une icône de caméra à taille d'écran constante ; un clic sur l'icône sélectionne son entité (les icônes de lumière gagnent le même clic).
2. **Frustum.** La caméra sélectionnée montre son frustum en fil de fer : plan proche, plan lointain et arêtes, d'après sa propre projection (champ de vision, rapport d'aspect, profondeur, décalage de l'image).
3. **Aperçu en incrustation.** Quand une caméra est sélectionnée, un coin de la vue montre ce qu'elle voit, comme dans le jeu.
4. **« Voir à travers ».** Un bouton fait regarder la vue par la caméra sélectionnée ; la navigation de la vue déplace alors cette caméra, avec annuler et rétablir.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-01)

Sous-module sur `main` à `32760651` (contient le walk mesh, les entités cachées, l'axe haut, le vol et la grille à l'échelle). Non suivis préexistants de l'auteur : `Projects/PixelUiSample/.casaeditor/`, `Projects/SpriteCutsceneSample/.casaeditor/` (ne jamais les indexer). Dernier ADR : 0172.

**Overlays existants (lumières).**

- Item `readonly record struct EditorLightOverlayItem` (`CasaEngine.Editor/Runtime/Overlays/EditorLightOverlayItem.cs:7-16`) ; collecteur à liste réutilisée, `Collect(World, Entity selectedEntity, EntityComponent selectedComponent)` qui saute `ToBeRemoved || !IsEnabled || !IsVisible` (`EditorLightOverlayCollector.cs:15-38`), parcourt racine, enfants, composants d'entité et entités enfants sans énumérateur (`:36-130`).
- Billboard : 26 px constants, `viewport.Project(...)`, rejet hors [0,1] et hors viewport, `SpriteBatch` possédé sans test de profondeur, `GraphicsStateGuard` (`EditorLightBillboardOverlayRenderer.cs:12-114`). Fil de fer : tampon fixe de 4096 sommets, `DebugPrimitiveColor`, `DepthStencilState.None` (`EditorLightWireOverlayRenderer.cs:14-168`).
- Branchement : `EnsureEditorOverlays` (si `ShowEditorOverlays`, vrai par défaut, faux dans les aperçus de cutscene et d'animation 2D) pose `RenderEditorVectorOverlay` et `RenderEditorUiOverlay` (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:2273-2354`) ; ordre des passes d'`OverlayViewPipeline` : vecteurs en passe 6, UI en passe 8 (`CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:63-92`). Aucun filtre Play dans ces overlays.
- Aucun clic sur une icône : le pool de picking ne contient que les racines d'entités, testées par rayon contre `entity.BoundingBox` (`EditorViewportGizmoController.cs:686-716`, `GizmoTool/Gizmo.cs:1005-1040`).
- `EditorIcons.Camera` (24×24, `icons/png-white/camera`) existe et n'est dessinée nulle part (`CasaEngine.Editor/EditorIcons.cs:77`, `:155`).

**Caméras.**

- `CameraComponent` (abstraite) : `ViewMatrix`, `ProjectionMatrix`, `Viewport` (largeur et hauteur = écran du jeu à `InitializeWithWorld`), `NearPlane`/`FarPlane` = profondeurs du viewport, défauts 1 et 1000 (`CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs:12-160`, ADR-0153). Bornes : cube [-1, 1] transformé (`:157-160`) ; `DrawsContent` faux (ADR-0171).
- `PerspectiveCameraComponent` : `FieldOfView` vertical, `PictureOffset`, vue = inverse de `WorldMatrixNoScale`, regarde −Z local, +Y haut local ; projection `CreatePerspectiveFieldOfView` ou `CreatePerspectiveOffCenter` avec le décalage (`PerspectiveCameraComponent.cs:10-155`). Deux sous-classes de `CameraComponent` : perspective et 2D.
- Les caméras de l'éditeur ont un plan lointain infini (ADR-0121, `EditorCameraFactory.cs:21-28`) ; une projection à plan lointain infini donne des coins lointains non finis (ADR-0121).
- `OrbitCameraComponent` possède la pose de la caméra de son entité ; `SetCamera(position, target)` déduit distance, yaw et pitch, axe Y ou Z (ADR-0148, ADR-0170). `CameraTrackComponent` possède la pose seulement pendant sa lecture (`Play`), qu'aucun chemin de l'édition ne lance (`CameraTrackComponent.cs:1-40`, `:151-175`).

**Vues, Play, historique.**

- La World Viewport a une seule `RenderView`, créée par `ViewManager.CreateView` avec une `RenderTargetSurface` du pool (`WorldViewportPanel.cs:1482-1533`) ; l'image est un `MGImage` non cliquable (`:422-446`). `RenderView` : `Camera`, `Surface`, `UpdateMode`, `ResolutionScale`, `Enabled`, `IsVisible`, `Pipeline` (`CasaEngine/Framework/Rendering/RenderView.cs`). Plusieurs vues peuvent montrer le même monde : `CasaEngine.Demos/Demos/RenderToTextureDemo.cs` rend un monde dans une cible de 256×256 avec une seconde caméra. `MaterialPreviewViewport`, `ParticlePreviewViewport` et `ModelPreviewViewport` créent leur propre vue (`MguiPreviewViewHost`).
- MGUI a `MGOverlayPanel` (enfants empilés, ancrage `ResponsiveAnchor`) (`MGUI/MGUI.Core/UI/Containers/MGOverlayPanel.cs`), jamais utilisé dans `CasaEngine.Editor`.
- Play : `BindPlayWorldCamera` met `_renderView.Camera = gameCamera` et lui donne la taille de la vue ; `ExitPlayMode` remet la caméra de l'éditeur et l'état capturé (`WorldViewportPanel.cs:509-590`). `ActiveCamera` (`:2138`) sert au gizmo, au picking et aux restaurations.
- Historique d'une transformation : le gizmo capture des instantanés au début du geste et pose un seul `EditorDelegateCommand` au relâchement, dans le contexte `World` / `panel_world_viewport` (`EditorViewportGizmoController.cs:503-553`) ; historique suspendu pendant Play.
- Sélection connue du panneau : `_selectedEntity`, `_selectedComponent` (`WorldViewportPanel.cs:197-198`, `:765-773`). Barre de la vue : `BuildGizmoToolbar`, boutons à bascule `CreateGizmoToggleButton`, modèle des boutons « Hidden entities » et « Grid » avec préférence (`ViewportPreferences`, `EditorPreferencesSerializer.cs`).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Une caméra du monde a un visuel dans la vue de l'éditeur : icône, et frustum quand elle est sélectionnée. |
| D2 | Un aperçu en incrustation de la caméra sélectionnée. |
| D3 | « Voir à travers » la caméra sélectionnée, la navigation de la vue la déplaçant. |

## Points à valider (proposés par l'agent)

| Réf | Proposition |
|---|---|
| P1 | **Icône.** Un collecteur `EditorCameraOverlayCollector` sur le modèle de celui des lumières (mêmes filtres, liste réutilisée) retient les `CameraComponent` du monde, perspective et 2D. Un renderer billboard dessine `EditorIcons.Camera` à 26 px, sans test de profondeur, en passe UI. Seulement en mode édition (pas en Play, où la vue montre la caméra du jeu) et seulement dans les vues où `ShowEditorOverlays` est vrai. |
| P2 | **Clic sur une icône.** Au clic de sélection dans la vue, une icône touchée (pixel du clic à moins de 13 px du centre projeté, devant la caméra) gagne sur le test par bornes ; entre plusieurs icônes, la plus proche de la caméra de la vue. Vaut pour les icônes de caméra et de lumière, avec les mêmes règles de visibilité que leur dessin. Une fonction pure fait le test. |
| P3 | **Frustum.** Pour la caméra perspective sélectionnée (l'entité sélectionnée, ou le composant sélectionné), les 8 coins viennent de l'inverse de `ViewMatrix × ProjectionMatrix` de la caméra elle-même, appliqué aux coins du cube de NDC (profondeur 0 et 1), donc avec son aspect, sa profondeur et son `PictureOffset`, sans rien modifier sur la caméra. Si `FarPlane` n'est pas fini, ou si le viewport de la caméra a une largeur ou une hauteur nulle, on dessine seulement les 4 arêtes depuis le plan proche sur une longueur de 1000 unités, sans plan lointain, avec l'aspect 1 dans le second cas. Fil de fer en passe vecteurs, tampon fixe, sans allocation par image. La caméra 2D garde seulement l'icône. |
| P4 | **Aperçu en incrustation.** Quand la vue principale (`ShowGizmoToolbar`) est en mode édition et qu'une caméra perspective est sélectionnée, une seconde `RenderView` rend le monde édité depuis cette caméra dans une `RenderTargetSurface` du pool, avec le pipeline par défaut du runtime (pas d'overlay ni de grille, entités cachées non dessinées : l'aperçu montre ce que montre le jeu). Largeur = 25 % de celle de la vue, bornée à [160 ; 480] px, hauteur = largeur ÷ aspect du viewport de la caméra ; pas d'aperçu si cet aspect n'est pas défini. Affichée en bas à droite (marge 8 px) par un `MGOverlayPanel` qui enveloppe l'image de la vue, non cliquable, avec le nom de l'entité. La caméra n'est jamais redimensionnée (`OnScreenResized` jamais appelé sur elle). La vue d'aperçu ne reçoit jamais le pointeur : son hôte est un `IViewHost` et `IViewScreenBoundsHost` dont `ScreenBounds` vaut `Rectangle.Empty` (`ViewManager.ScreenToView` ne la retient donc jamais) ; un pointeur sur le coin d'aperçu va à la vue principale, dont les bornes le couvrent. La vue d'aperçu est désactivée (`Enabled` faux) dès qu'aucune caméra n'est sélectionnée, en Play, ou quand le bouton est coupé, et retirée à la fermeture du panneau. Bouton à bascule « Camera preview » (icône `EditorIcons.Camera`), actif par défaut, préférence `viewport.show_camera_preview`. |
| P5 | **« Voir à travers », règles.** Bouton à bascule « Pilot » dans la barre de la vue principale. Il démarre le pilotage seulement si la vue est en 3D (pas en vue 2D) et que la sélection a une caméra perspective qui est la racine d'une entité sans parent, activée, sans `OrbitCameraComponent` (qui possède la pose). Une fonction pure dit si la caméra est éligible et pourquoi (infobulle). Le pilotage vise l'entité capturée à l'entrée : un changement de sélection ne l'arrête pas, et le bouton reste actif et coché tant qu'il dure. Il s'arrête par le même bouton, par Échap, au lancement du Play, au changement de monde, au passage en vue 2D, à la suppression de l'entité, et dès que la caméra cesse d'être éligible (parent ajouté, `OrbitCameraComponent` ajouté, composant retiré ou désactivé), vérifié à chaque image. Un arrêt pendant un geste clôt d'abord ce geste avec sa seule entrée d'historique. Au lancement du Play, `GameEditor.OnPlaySessionStarted` arrête le pilotage **avant** de suspendre l'historique (`_editorHistory.IsSuspended = true`), pour que cette entrée soit bien posée. |

| P6 | **« Voir à travers », mécanique.** (a) **Entrée** : l'état du contrôleur de la vue est capturé ; le contrôleur prend la pose de la caméra pilotée (`SetCamera(position, position + avant × distance)`, distance courante du contrôleur, dans l'axe haut du monde) ; **rien n'est écrit sur la caméra pilotée**. La vue rend par la caméra pilotée (`_renderView.Camera`), avec sa propre projection, sans jamais la redimensionner. (b) **Aspect** : pendant le pilotage, la surface de la vue est redimensionnée au plus grand rectangle de l'aspect du viewport de la caméra qui tient dans la vue (fonction pure `FitToAspect`), et l'image de la vue passe en `Stretch.Uniform` (bandes) ; un changement de taille du panneau pendant le pilotage recalcule la cible `FitToAspect` depuis la nouvelle taille ; à la sortie, la surface reprend la taille **courante** du panneau (`_rtWidth` × `_rtHeight`), pas celle de l'entrée, et l'image repasse en `Stretch.Fill`. La caméra pilotée n'est jamais redimensionnée sur ces chemins. (c) **Écriture** : la caméra pilotée n'est écrite que pendant un geste souris de la navigation (`IsGestureActive` : regard, vol avec le clic droit, panoramique, orbite, glisser), et seulement aux images où la navigation rend `CameraChanged` : sa position et son orientation locales reçoivent celles de la caméra de l'éditeur. Son champ de vision n'est pas touché. Un geste = une entrée d'historique (instantanés de position et d'orientation au début et à la fin du geste, contexte `World` / `panel_world_viewport`, comme le gizmo). (d) **Molette et cadrage coupés** pendant le pilotage : un cran de molette sans clic droit, la touche F, `FocusEntity` et `FocusBounds` (double-clic dans la hiérarchie compris) ne changent ni le contrôleur ni la caméra (la molette avec le clic droit garde son rôle de vitesse de vol). (e) **Contrôleur repris depuis la caméra** : au début de chaque geste, et au début de chaque image où la pose locale de la caméra pilotée diffère de la dernière pose écrite par le pilotage (annuler, rétablir, inspecteur, pilotage à distance), le contrôleur est repris depuis la caméra (même calcul qu'à l'entrée, axe haut courant), sans rien écrire. Tout changement du contrôleur fait hors de la navigation (axe haut) est donc sans effet sur la caméra. (f) Le roulis et un tangage au-delà de ±(π/2 − 0,01) ne sont pas représentables par l'orbite : ils sont perdus au premier geste seulement, et l'annulation de ce geste les rend. (g) **Porteur** : un type sans GPU, `EditorCameraPilotSession` (`CasaEngine.Editor/Runtime/EditorCameraPilotSession.cs`), possède la session : éligibilité, filtrage des écritures (geste et `CameraChanged`), instantanés et commande d'historique, reprise du contrôleur, coupure de la molette et du cadrage, taille cible de la surface (`FitToAspect`) et taille à restaurer ; `WorldViewportPanel` ne fait que le brancher (vue, surface, image, barre). (h) Pendant le pilotage, le gizmo et le picking sont coupés ; l'icône et le frustum de la caméra pilotée ne sont pas dessinés. À la sortie, la caméra de l'éditeur reprend son état capturé. |

| P7 | **Hors historique.** L'icône, le frustum, l'aperçu et le bouton de pilotage ne changent pas le monde. Seuls les gestes du pilotage écrivent dans le monde, et ils sont annulables. |
| P8 | **ADR.** ADR-0173 « The editor viewport shows the cameras of the world, previews and pilots the selected one », `Proposed`, liée à ADR-0018, ADR-0089, ADR-0121, ADR-0148, ADR-0153, ADR-0170 et ADR-0172. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/editor-camera-gizmo`**, créée depuis `main` (`32760651`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois**, ⏳ → 🚧 → ✅/🧪/⚠️ avec une note de validation sous la tâche, **un commit par tâche** qui inclut ce fichier, message anglais `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build** des deux solutions et **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` avant ✅.
- L'agent ne lance pas l'éditeur : le regard dans l'éditeur revient à l'auteur (🧪).
- **Ne jamais laisser une tâche en 🚧.** **Ne jamais indexer** les modifications préexistantes de l'auteur.
- **Langue** : plan en français ; code, commits, docs et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (collecte, dessin des overlays, recopie de pose) ; restaurer l'état GPU ; le runtime ne dépend pas de l'éditeur ; aucun format modifié.
- Nommage : aucun plan, ADR, commit ou fichier ne nomme un jeu tiers ni un projet client, ni ne recopie un motif de recherche de noms.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- Builds des deux solutions : 0 erreur, aucun avertissement nouveau sur les fichiers touchés.
- Tests : tous verts, aucun test existant modifié (flaky connus rejoués seuls : `ShowHideSpriteCutsceneActionsTests.AnEntityWithoutASpriteRoot_FailsThePlayNamingIt`, `OpenAlCallbackDeviceLossTests.*`, `ExternalMoveTests.ExternalMoveSteps_AllocateNothing`).
- Samples `WalkMeshSample`, `RPGDemo` et `VideoCameraTrackSample` par le Launcher : code 0.
- Regard de l'auteur dans l'éditeur (🧪) : icônes des caméras, clic sur une icône, frustum de la caméra sélectionnée, aperçu en coin, pilotage avec annuler.

---

## Phase 0 — Préparation

### ✅ T0.1 — Branche et plan

- Objectif : branche créée depuis `main`, plan indexé dans `ai-agent/README.md`.
- Étapes : créer la branche ; relire les faits de « État vérifié » ; un écart qui touche P1 à P8 arrête en ⚠️.
- Validation : `git log --oneline -1` à `32760651` avant la branche ; faits relus.
- Note de validation (2026-12-01) : `git log --oneline -1` valait `32760651` avant `git switch -c chantier/editor-camera-gizmo`. Faits relus dans le code, sans écart touchant P1 à P8 : dossier `CasaEngine.Editor/Runtime/Overlays/` (collecteur, item, renderers billboard et fil de fer des lumières présents), `EditorIcons.Camera` (`EditorIcons.cs:77`, `:155`), `EnsureEditorOverlays` / `RenderEditorVectorOverlay` / `RenderEditorUiOverlay` / `BindPlayWorldCamera` / `ActiveCamera` dans `WorldViewportPanel.cs`, `PerspectiveCameraComponent` (`FieldOfView`, `PictureOffset`), `CameraComponent` (`ViewMatrix`, `NearPlane`, `FarPlane`, défauts 1 et 1000), dernier ADR 0172. Les numéros de ligne cités n'ont pas été tous revérifiés : chaque tâche relit les fichiers qu'elle touche avant de coder.
- Commit : `docs(tasks): plan the cameras of the world in the editor viewport`

## Phase 1 — Icône, clic, frustum

### 🧪 T1.1 — Icône des caméras

- Objectif : P1.
- Fichiers : `CasaEngine.Editor/Runtime/Overlays/` (collecteur, item, renderer billboard), `WorldViewportPanel.cs` (`EnsureEditorOverlays`, `RenderEditorUiOverlay`, garde Play), tests.
- Validation : tests du collecteur (caméras perspective et 2D retenues, filtres `ToBeRemoved`/`IsEnabled`/`IsVisible`, enfants et composants d'entité, liste réutilisée, rien en Play par la règle pure) ; build ; tests complets. 🧪 pour le regard.
- Note de validation (2026-12-01) : `EditorCameraOverlayCollector` (même parcours et mêmes filtres que celui des lumières, liste réutilisée, position = translation de `WorldMatrixNoScale`), `EditorCameraOverlayItem`, `EditorCameraBillboardOverlayRenderer` (`EditorIcons.Camera`, 26 px, sans test de profondeur, `GraphicsStateGuard`), règle pure `EditorCameraOverlayRules.ShouldDrawCameraIcons(showEditorOverlays, isPlayModeActive)`, branchés dans `RenderEditorUiOverlay` de `WorldViewportPanel` (ligne de diagnostic « Camera icons »). Choix là où le plan se taisait : l icône est blanche, sans teinte de sélection (comme les lumières) ; la position vient de `WorldMatrixNoScale` (la matrice dont la vue est déduite) et non de `SceneComponent.Position`. 11 cas dans `CasaEngine.Tests/Editor/CameraOverlayTests.cs` (caméras perspective et 2D, position, `ToBeRemoved`, `IsEnabled`, `IsVisible`, enfants, composants enfants et d entité, liste réutilisée, sélection, règle Play, icône chargée et référencée par le pipeline de contenu). Builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement sur les fichiers touchés. `dotnet test` : 9504 réussis, 0 échec. Reste 🧪 : le regard de l auteur dans l éditeur (icône visible à taille constante, absente en Play et dans les aperçus sans overlays). Aucun sample lancé : la tâche n en exige pas.
- Commit : `feat(editor): mark the cameras of the world with an icon in the viewport`

### 🧪 T1.2 — Clic sur une icône

- Objectif : P2.
- Fichiers : fonction pure de test d'icône, `EditorViewportGizmoController.cs` ou `WorldViewportPanel.cs` (chemin du clic de sélection), tests.
- Validation : tests purs (à 12 px du centre : touché ; à 14 px : non ; derrière la caméra : non ; deux icônes : la plus proche ; une icône gagne sur une boîte touchée plus près) ; sélection de l'entité par un clic simulé si le chemin le permet sans GPU, sinon dire pourquoi ; build ; tests complets. 🧪 pour le regard.
- Note de validation (2026-12-01) : fonction pure `EditorOverlayIconPicker` (`CasaEngine.Editor/Runtime/Overlays/`) : `IsHit` reprend les rejets des renderers billboard (profondeur hors [0, 1], centre hors viewport) puis exige une distance au centre projeté strictement inférieure à 13 px ; `Pick` rend le propriétaire de l'icône la plus proche de la vue parmi caméras puis lumières (égalité : la première). `EditorViewportGizmoController.PickSelection` essaie l'icône avant `Gizmo.SelectEntities` (sur les deux chemins de clic, 2D à l'appui et perspective au relâchement), seulement si aucune poignée du gizmo n'est survolée, et sélectionne la composante racine de l'entité : remplacement de la sélection (un seul `SelectedEntityChanged`, avec la nouvelle entité), Ctrl ou Maj ajoute, Alt (2D) retire. `WorldViewportPanel.UpdateGizmoInput` donne au contrôleur les listes des collecteurs de la dernière image dessinée : caméras si `ShouldDrawCameraIcons`, lumières si `ShowEditorOverlays`, sinon null. Choix là où le plan se taisait : zone de touche = disque de 13 px (inférieur strict) et non le carré dessiné, comme écrit dans P2 ; entité `ToBeRemoved` ou sans composante racine depuis la dernière image : l'icône est ignorée et le test par bornes s'applique ; la distance à la vue est mesurée depuis `WorldMatrixNoScale.Translation` de la caméra de la vue ; la présence de la texture de l'icône n'est pas testée au clic (elle l'est au dessin). 11 cas dans `CasaEngine.Tests/Editor/EditorOverlayIconPickerTests.cs` : 12 px touché, 14 px non (axe et diagonale), derrière la vue non, hors viewport non, deux icônes la plus proche, caméra et lumière classées ensemble, lumière touchée comme une caméra, icône touchée rapportée sans consulter les boîtes, listes nulles ou vides, 0 octet alloué sur 1000 appels. Le clic simulé jusqu'à la sélection n'est pas un test : `Gizmo` et `TransformGizmoComponent` exigent un `GraphicsDevice` et ses effets, donc l'ordre « l'icône gagne sur la boîte plus proche » (code de `PickSelection`) relève du regard de l'auteur. Builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement sur les fichiers touchés. `dotnet test` : 9515 réussis, 0 échec (9504 + 11). Aucun sample lancé : la tâche n'en exige pas. Reste 🧪 : clic sur une icône de caméra et de lumière dans l'éditeur (icône gagnant sur une boîte plus proche, Ctrl ajoute, clic ailleurs sans effet de l'icône).
- Commit : `feat(editor): select a camera or a light by clicking its icon`

### 🧪 T1.3 — Frustum de la caméra sélectionnée

- Objectif : P3.
- Fichiers : calcul pur des coins, renderer fil de fer, `WorldViewportPanel.cs` (`RenderEditorVectorOverlay`), tests.
- Validation : tests purs (caméra à l'origine regardant −Z, champ de vision 90°, aspect 1, profondeur 1 à 10 : coins proches à (±1, ±1, −1), lointains à (±10, ±10, −10) ; `PictureOffset` non nul : coins décalés comme la projection ; plan lointain infini : 4 arêtes de 1000 sans plan lointain ; viewport nul : aspect 1 ; caméra non modifiée par le calcul) ; build ; tests complets. 🧪 pour le regard.
- Note de validation (2026-12-01) : calcul pur `EditorCameraFrustum.Compute(PerspectiveCameraComponent, Vector3[8])` (`CasaEngine.Editor/Runtime/Overlays/EditorCameraFrustum.cs`), renderer fil de fer `EditorCameraFrustumOverlayRenderer` (tampon fixe de 512 sommets, effet `DebugPrimitiveColor`, sans test de profondeur, `GraphicsStateGuard`), règle pure `EditorCameraOverlayRules.ShouldDrawSelectedCameraFrustum` (même règle que les icônes : vue avec overlays, jamais en Play), branchés dans `RenderEditorVectorOverlay` après les lumières (lignes de diagnostic « Camera frustums » et « Camera frustum lines »). Les 8 coins d'un frustum complet viennent de l'inverse de `ViewMatrix × ProjectionMatrix` de la caméra, appliqué aux coins du cube de NDC (profondeur 0 et 1), sans rien écrire sur la caméra. Choix là où le plan se taisait : (1) la caméra dont le plan lointain n'est pas fini ou dont le viewport a une largeur ou une hauteur nulle donne un frustum ouvert : le plan proche et 4 arêtes de 1000 unités mesurées le long du rayon de l'œil par chaque coin proche (le plan proche reste dessiné, seul le plan lointain manque) ; les deux cas sont traités de la même façon, comme le texte de P3 le lit ; (2) le frustum ouvert reconstruit sa propre projection (champ de vision, décalage de l'image, aspect du viewport ou 1, plan lointain fini égal à 2 × le plan proche, qui ne sert pas) : la projection de la caméra n'est pas sûre avec un plan lointain infini décalé ; (3) une caméra à profondeurs non valides (`IsValidDepthRange` faux, par exemple jamais entrée dans un monde) ou à champ de vision non fini n'a pas de frustum ; (4) « sélectionnée » = `IsSelected` du collecteur (entité sélectionnée sans composant, ou composant caméra sélectionné), plusieurs caméras sélectionnées dessinent chacune le leur ; (5) couleur jaune chaud, alpha 230 ; (6) le collecteur de caméras est relancé dans la passe vecteurs, comme celui des lumières. 12 cas dans `CasaEngine.Tests/Editor/EditorCameraFrustumTests.cs` : coins proches (±1, ±1, −1) et lointains (±10, ±10, −10) pour 90°, aspect 1, profondeur 1 à 10 ; aspect 2 ; pose déplacée ; `PictureOffset` (chaque coin se projette sur son coin de NDC par la projection de la caméra, profondeur 0 et 1, et le plan proche n'est plus centré) ; plan lointain infini (4 arêtes de 1000, forme `OpenEnded`, arêtes le long du rayon, coins proches égaux à ceux d'une caméra finie avec décalage) ; viewport 0×0 et 100×0 (aspect 1) ; caméra sans profondeur (rien) ; caméra non modifiée (viewport, champ de vision, décalage, pose, vue, projection) ; 0 octet alloué sur 2000 appels ; règle d'affichage. Builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement sur les fichiers touchés. `dotnet test` : 9527 réussis, 0 échec (9515 + 12). Aucun sample lancé : la tâche n'en exige pas. Reste 🧪 : le regard de l'auteur dans l'éditeur (frustum jaune de la caméra sélectionnée, plan lointain absent avec un plan lointain infini, rien en Play).
- Commit : `feat(editor): draw the frustum of the selected camera`

## Phase 2 — Aperçu et pilotage

### ⏳ T2.1 — Aperçu en incrustation

- Objectif : P4.
- Fichiers : `WorldViewportPanel.cs` (seconde vue, `MGOverlayPanel`, bouton), `EditorPreferences.cs`, `EditorPreferencesSerializer.cs`, tests.
- Validation : tests purs (taille : vue de 1280 px et aspect 4/3 → 320 × 240 ; vue de 400 px → 160 de large ; vue de 2400 px → 480 ; aspect non défini → pas d'aperçu ; règle d'affichage : vue principale, édition, caméra perspective sélectionnée, bouton actif) ; routage : avec la vue d'aperçu active, `ViewManager.ScreenToView` sur le point (1, 1) et sur un point du coin d'aperçu ne renvoie jamais la vue d'aperçu et renvoie la vue principale là où elle est (test si les vues se créent sans GPU, sinon 🧪 avec la raison) ; préférence (défaut vrai, clé absente, aller-retour) ; la caméra garde son viewport après création et retrait de la vue (test si la vue se crée sans GPU, sinon dire pourquoi) ; build ; tests complets ; samples. 🧪 pour le regard.
- Commit : `feat(editor): preview the selected camera in a corner of the viewport`

### ⏳ T2.2 — « Voir à travers »

- Objectif : P5, P6, P7.
- Fichiers : `CasaEngine.Editor/Runtime/EditorCameraPilotSession.cs` (nouveau, sans GPU, porteur de la session, P6 g), `EditorViewportCameraController.cs` (reprise depuis une pose, coupure molette et cadrage), `WorldViewportPanel.cs` (branchement : vue, surface, image, barre, Échap), `GameEditor.cs` (arrêt du pilotage avant la suspension de l'historique au lancement du Play), tests dans `CasaEngine.Tests/Editor/` sur `EditorCameraPilotSession`.
- Validation : tests purs (éligibilité : perspective racine sans parent sans orbite → oui ; avec parent, avec `OrbitCameraComponent`, caméra 2D, rien de sélectionné → non avec la raison ; `FitToAspect` : vue 1000 × 500 et aspect 4/3 → 667 × 500, vue 800 × 800 et aspect 16/9 → 800 × 450) ; sortie de la vue 2D : la bascule en 2D pendant le pilotage l'arrête, l'état capturé et la taille de surface sont rendus, la caméra pilotée n'est pas modifiée ; `FocusEntity` sur une autre entité pendant le pilotage puis un geste minime : la caméra ne bouge que du delta du geste, une seule entrée ; Échap pendant un geste qui a déjà déplacé la caméra : une seule entrée d'historique annulable ; parent ou `OrbitCameraComponent` ajouté pendant le pilotage : arrêt, aucune écriture ensuite ; changement de sélection : le pilotage continue sur l'entité capturée ; Play lancé pendant un geste, dans l'ordre réel (arrêt du pilotage puis suspension) : une seule entrée annulable une fois l'historique repris ; entrée avec une vue de 1000 × 500 et une caméra d'aspect 4/3, puis vue à 800 × 800 : cible 800 × 600, et à la sortie taille rendue 800 × 800, viewport de la caméra pilotée inchangé ; entrée sur une caméra avec roulis et sur une caméra au tangage −π/2, puis plusieurs images sans entrée : pose locale identique au bit près et historique vide ; entrée en Y haut et en Z haut puis premier geste minime : position et avant à 1e-4 près ; un geste simulé déplace la caméra pilotée et pose une seule entrée d'historique ; annuler ce geste puis exécuter des images : la caméra garde la pose d'avant le geste ; rétablir puis des images : elle garde la pose rétablie ; un cran de molette sans clic droit et la touche F : aucun mouvement, aucune entrée ; sortie : l'état de la caméra de l'éditeur et la taille de la surface sont restaurés ; tous ces cas sont des tests de `CasaEngine.Tests` sur `EditorCameraPilotSession` ; seuls le rendu par la caméra pilotée, les bandes et le bouton relèvent du regard (🧪) ; build ; tests complets. 🧪 pour le regard.
- Commit : `feat(editor): look through and pilot the selected camera`

## Phase 3 — Clôture

### ⏳ T3.1 — ADR, documentation, vérification

- Objectif : P8, docs (`docs/editor/`, index), contrôle de nommage par commit, vérificateur neuf sur la branche.
- Commit : `docs(adr): record the cameras of the world in the editor viewport`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | ~~P1 à P8 à valider avec le plan.~~ **Tranché** : approuvé par l'auteur le 2026-12-01 (« Oui, lance en AUTO »), P1 à P8 validés. | toutes |

> Relecture (2026-12-01) : première passe REVISE sur le pilotage (écriture à l'entrée, annulation écrasée, molette et cadrage hors geste, aspect) : corrigé par la nouvelle rédaction de P6 et les cas de T2.2.
 Deuxième passe REVISE (vue 2D, cadrage hors touche F, durée de vie de la session, porteur testable) : corrigé par P5, P6 (d, e, g) et les cas de T2.2. Passe de clôture REVISE (Play pendant un geste et historique suspendu, redimensionnement pendant le pilotage, routage du pointeur de la vue d'aperçu) : corrigé par P4, P5, P6 (b) et les cas de T2.1 et T2.2, sans nouvelle relecture, la passe de clôture ne relançant pas la boucle.

## Hors périmètre

- Une commande de pilotage à distance (`casa-editor`) pour ces fonctions.
- Le pilotage d'une caméra 2D, d'une caméra enfant d'une autre entité, ou d'une caméra posée par une orbite.
- Le roulis pendant le pilotage, le champ de vision piloté, l'aperçu cliquable ou déplaçable.
- Les icônes et frustums dans les aperçus d'asset sans overlays (cutscene, animation 2D).
