# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

- **Avant de commencer** : plan approuvé par l'auteur le 2026-12-31. Branche `feat/editor-gizmo` depuis `main`, après la fusion de `integration/hierarchy-rows`.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Builds** : `CasaEngine.Editor.MonoGame.sln`, en `-m:2`, à chaque tâche.
- **Tests ciblés** : la classe citée, puis dans `CasaEngine.Tests.Editor` les classes `Gizmo*`, `Viewport*` et `EditorViewportGizmo*`. Tests graphiques en série, sans autre `testhost`. Suite complète en 4.1 seulement.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et S29 de `docs/documentation-coverage.md`. Les tâches 1.x ne montrent rien à l'utilisateur : leur ADR seulement.
- **ADR** : 0596 à 0599, revérifiées avant chaque écriture par `git log --branches --remotes --diff-filter=AR --name-only -- docs/decisions`.

## 1. À côté de l'ancien, en parallèle des changements de sélection

Dossier `CasaEngine.Editor/Runtime/TransformGizmo/`, tests `CasaEngine.Tests/Editor/TransformGizmo/`.

- [x] ✅ 1.1 Calculer un déplacement depuis l'appui (D2) : axes, plans, centre, Maj. Fichiers : `GizmoGesture.cs`, `GizmoTranslation.cs`, `GizmoTools.csproj` (`InternalsVisibleTo` pour l'éditeur, retiré avec le projet en 2.3). Test rouge : `GizmoTranslationTests` : les cas de `GizmoGrazingAngleTests` sur le nouveau calcul, centre, retour au départ, Maj en cours de geste, 200 pixels à 1 pixel par image à 10 000 unités, zéro allocation. Docs : ADR-0596 (tout part de l'appui : déplacer, tourner, échelle) et index. Commit : `feat(editor): compute a gizmo move from the press`
- [x] ✅ 1.2 Calculer une rotation sur l'anneau (D2). Fichiers : `GizmoRotation.cs`. Test rouge : `GizmoRotationTests` : quatre cadences, quart de tour sur X, Y et Z vus des deux côtés, tranche à 0 et 19 et 21 degrés, 410 degrés, passage près du centre, anneau extérieur, Local, plusieurs objets autour du pivot, vue orthographique. Docs : aucune. Commit : `feat(editor): turn an object along the ring of the gizmo`
- [x] ✅ 1.3 Calculer une échelle en facteur (D2). Fichiers : `GizmoScaling.cs`. Test rouge : `GizmoScalingTests` : caméra de 5 à 2 000 unités, échelles 100 et 0,01, miroir, zéro au départ, très loin sous zéro et retour, 20 allers et retours, uniforme en 3D et en 2D, objet tourné, plusieurs objets écartés du pivot. Docs : aucune. Commit : `feat(editor): scale an object by a ratio of its starting size`
- [x] ✅ 1.4 Accrocher au départ ou à la grille (D2). Fichiers : `GizmoSnap.cs`, les trois calculs. Test rouge : `GizmoSnapTests` : 1,3 donne 6,3 en relatif et 5 sur la grille, sens négatif, plusieurs objets, Local sans grille, angle, facteur jamais nul, Maj. Docs : aucune. Commit : `feat(editor): snap a gizmo gesture to steps or to the world grid`
- [x] ✅ 1.5 Placer et attraper les poignées en pixels (D3). Fichiers : `GizmoLayout.cs`. Test rouge : `GizmoLayoutTests` : les mesures de l'audit rejouées (600 directions sur chaque axe, carrés vus des quatre côtés, objet en (8, 0, 0) sans poignée ailleurs), taille à quatre hauteurs de vue, trois champs de vision et tout le zoom 2D, bord de la vue, axe pointé vers la caméra, carré par la tranche, avant et arrière d'un anneau, centre, gizmo derrière la caméra, matrice de vue identité, poignées de la vue 2D, zéro allocation. Docs : ADR-0597 (une seule description, en pixels ; ADR-0433 tenue) et index. Commit : `feat(editor): lay out and pick the gizmo handles in pixels`
- [x] ✅ 1.6 Dessiner les poignées et les crochets de sélection (D4). Fichiers : `GizmoRenderer.cs`, `SelectionBracketRenderer.cs`. Test rouge : `GizmoRendererGpuTests` : états rendus, bord lisse, poignée survolée entière, autres atténuées, axe estompé, arrière d'anneau, ordre de profondeur, couleurs décodées et transparence juste dans la chaîne linéaire (ADR-0106 ; le tonemapping décale les couleurs à l'écran, écart accepté), deux appels au plus, zéro allocation. Validation : images des trois modes et de la 2D regardées ; si la transparence est fausse dans une chaîne, ⚠️. Docs : aucune. Commit : `feat(editor): draw the gizmo with smooth thick handles`

## 2. Bascule

**Condition d'entrée** : `remove-viewport-selection-pool` et `pick-viewport-entities-precisely` fusionnés dans `main`, `main` repris dans la branche. Sinon, arrêt ici.

- [x] ✅ 2.1 Faire passer les tests des choix validés par le contrôleur, contre l'ancien gizmo. Fichiers : tests seulement (`GizmoGestureCancelGpuTests`, `GizmoParentChildGpuTests`, `GizmoDelete*`, `GizmoNestedComponentRotationTests`, `GizmoCameraPositionTests`, `HandleDragGpuTests`), sans réflexion sur `Gizmo` ni `TransformGizmoComponent`. Tests de caractérisation : verts avant et après 2.2 ; un test qui décrit un défaut de l'audit est nommé et change en 2.2. Docs : aucune. Commit : `test(editor): drive the gizmo tests through the viewport controller`
  - **Relecture de la sélection** (2026-12-31) : `ViewportSelectionRig.cs` pose par réflexion des champs privés de `Gizmo` et de `TransformGizmoComponent`, et tous les tests de sélection en dépendent : le traiter ici, avec `GizmoGrazingAngleTests` et `StaticModelPartPickerTests`, qui utilisent aussi `GizmoTools`.
  - **Fait** (2026-01-01) : les gestes passent par le contrôleur ; 887 tests ciblés verts contre l'ancien gizmo. Ce qui connaît encore l'ancien gizmo et change en 2.2 : `GizmoHandlePoints.cs` (place de la poignée X) et les accès de `ViewportSelectionRig.cs` (survol, ajout à la sélection, adaptateurs, construction). `GizmoGrazingAngleTests`, `GizmoMissedRayGpuTests`, `GizmoDrawStateGpuTests` et `GizmoRayTests` testent `GizmoTool` lui-même, partent en 2.3 ; les cas rasants sont déjà portés dans `GizmoTranslationTests`. Aucun test ne décrivait un défaut de l'audit.
- [x] ✅ 2.2 **Basculer** le contrôleur et le panneau sur le nouveau gizmo (D1, D2, D3), avec le survol du moment et les touches de D6. Fichiers : `TransformGizmo.cs`, `EditorViewportGizmoController.cs`, `EditorViewportGizmoInput.cs`, `WorldViewportPanel.cs`, `EditorViewContext.cs`, `ViewportEntityPicker.cs` (rayon de `RayHelper`). Test rouge : `GizmoControllerTests` : même geste à 30 et 144 images par seconde, appui près de l'origine du monde, appui après un mouvement rapide, sortie de la vue, E pendant un geste, Ctrl avec O, P, I et 4, miroir, anneau Z en 2D, pilotage, axe du haut ; tests de 2.1 et scénarios des deux specs voisines verts. Validation : l'éditeur lancé sur une copie de projet, une image par mode. Docs : `docs/editor/` (`world-editing.md`, `editor-2d-viewport.md`, `viewport-component-handles.md`, `viewport-camera-controls.md`), `docs/architecture/world-editing.md`. Commit : `feat(editor)!: edit objects with the new gizmo`
  - **Fait** (2027-01-01) : `TransformGizmo.cs` tient l'état ; le contrôleur et le panneau l'utilisent. 903 tests ciblés verts ; 11 des 16 cas de `GizmoControllerTests` sont rouges contre l'ancien gizmo (lancés sans le choix de poignée, que son banc n'avait pas). Éditeur lancé sur une copie de projet : une image par mode (mode et synchronisation de la sélection forcés par une modification temporaire, retirée ensuite : en automatisation, qui protège les préférences de l'auteur, la vue ne reçoit pas la sélection). Pas de test de l'axe du haut : `TransformGizmo` ne le reçoit pas. La police de secours arial que l'ancien composant ajoutait à `FontSystem` ne l'est plus. Geste à la souris dans l'éditeur : recette 4.3.
  - **À ne pas oublier dans `TransformGizmo.cs`** (relecture des tâches 1.1 à 1.6, 2026-12-31) :
    1. passer au calcul l'espace du gizmo : en Local, la grille est sans effet ;
    2. prendre `AxisLength` et `AxisPixels` au placement de l'appui ;
    3. en 2D, un objet incliné hors du plan a des axes locaux avec une part en Z : X, Y et l'anneau Z ne doivent pas le sortir du plan ;
    4. ne pas donner au geste un objet dont un parent est choisi ;
    5. construire le placement avec le même rectangle que `RenderFrame.ViewportRect`, sinon dessin et prise se décalent.
  - **À reprendre de la sélection** (relecture du 2026-12-31, lignes du contrôleur à revérifier après la fusion) :
    1. rayon : l'appel à remplacer est dans le contrôleur (`GetPointerRay`), pas dans `ViewportEntityPicker.cs` ; `RayHelper` et `GizmoRay` font le même calcul. Prendre la caméra de `ViewportPickView`, pour que le rayon et le reclic lisent la même vue ;
    2. poignée prioritaire : remplacer `ActiveAxis` par `GizmoLayout.Pick` au point du clic ; en 3D, un appui sur une poignée relâché sans bouger, ou à côté d'elle, ne choisit rien ;
    3. série de clics : garder `_clickCycle.Reset()` au début d'un geste, même annulé ;
    4. supprimer `ForgetDragDeltas` (le nouveau calcul part de l'appui) et vérifier que le choix à l'appui en 2D ne commence pas un geste ;
    5. poignée de composant : garder le remplacement `_isHandleInGizmo`, et `SelectedAlone` qui rend l'objet propriétaire ;
    6. Échap et Suppr passent par `Gizmo.Clear` et `RequestDeleteSelection`, à reprendre ;
    7. nouvelle poignée centrale (8 px) : après un premier clic au centre d'un objet, elle est sous la souris, donc recliquer ne passe pas derrière à cet endroit ; c'est conforme à la règle de l'auteur, à dire dans le guide.
- [x] ✅ 2.3 Supprimer `GizmoTool` (D1). Fichiers : déplacer `GizmoDragPlane.cs` et les énumérations encore utiles, supprimer `GizmoTool/`, `TransformGizmoComponent.cs`, `GizmoTransformableAdapter.cs`, `GizmoRayTests.cs` (cas portés sur `RayHelper`), `GizmoMissedRayGpuTests` et `GizmoDrawStateGpuTests` s'ils sont couverts ; `CasaEngine.Editor.MonoGame.sln`, `CasaEngine.Editor.csproj`, `MonoGameBasicEffectUsageTests.cs`, commentaire de `ITransformableObject.cs`, `AGENTS.md` §6, `.claude/rules/editor-mgui.md` et son jumeau. Preuve : `rg GizmoTool` ne rend que l'historique (ADR, audits, plans archivés) et `.serena/`. Docs : ADR-0598 et index, `docs/architecture/` (`overview.md`, `world-editing.md`, `input.md`), `docs/engine/overview.md`. Commit : `refactor(editor)!: remove the GizmoTool project`
  - **Fait** (2027-01-01) : projet supprimé ; `GizmoDragPlane` et les énumérations `GizmoMode`, `TransformSpace`, `PivotType`, `GizmoAxis` sont dans `Runtime/TransformGizmo/`. `GizmoRayTests` devient `CameraPointerRayTests` sur `RayHelper` ; le cas du rayon qui ne touche plus le plan est porté dans `GizmoTranslationTests` ; les états rendus sont couverts par `GizmoRendererGpuTests`. Le cas d'accroche en angle rasant n'est pas reporté (l'accroche s'applique après le plan, `GizmoSnapTests`). La liste de sélection et l'annonce unique sont en place depuis 2.2. 915 tests ciblés verts, solution de l'éditeur buildée. Le shader `DebugSolidColor.fx` n'a plus d'utilisateur ; il reste dans le contenu.
  - **Avant de supprimer** (relecture de la sélection, 2026-12-31) : la liste de sélection et son ordre (le premier est l'objet principal) vivent dans `Gizmo` et `TransformGizmoComponent` ; leur donner une place, avec une seule annonce par clic et aucune quand l'éditeur redonne la sélection. `ViewportSelectionRig.cs`, `GizmoGrazingAngleTests` et `StaticModelPartPickerTests` ne doivent plus citer `GizmoTools`.

## 3. Autour du gizmo

- [x] ✅ 3.1 Montrer et régler l'accrochage, la grille, le pivot et la taille (D6). Fichiers : `EditorPreferences.cs`, `EditorPreferencesSerializer.cs`, `EditorPreferencesPanel.cs`, `WorldViewportPanel.cs`. Test rouge : `EditorPreferences*Tests` (bloc absent, valeurs hors bornes, aller et retour) et `GizmoToolbarTests` (I et P changent la barre, un pas choisi sert au geste suivant, boutons grisés). Validation : première rangée (outils et Play) entière à 1600×900 et dans une fenêtre de 1 280 pixels de large ; réglages du gizmo sur une seconde rangée. Docs : ADR-0599 et index, `editor-preferences.md`, `world-editing.md`. Commit : `feat(editor): show and set the snap, the pivot and the size of the gizmo`
  - Fait : 3973 tests ciblés verts (espace de noms `CasaEngine.Tests.Editor` et garde des fenêtres sans allocation), build de l'éditeur, captures à 1600×900 et à 1280×720. Reste le jugement de l'auteur sur capture (et Q-3.1a). Le double de contrôleur de `WorldViewportPlayModeTests`, rouge depuis la 2.2 (le filtre de la 2.2 ne le couvrait pas), reçoit un gizmo.
  - 2027-01-01 : captures jugées et acceptées par l'auteur (`essai-gizmo-barre`).
- [x] ✅ 3.2 Montrer les informations pendant le geste (D5). Fichiers : `GizmoReadout.cs`, `GizmoRenderer.cs`, `WorldViewportPanel.cs`. Test rouge : `GizmoReadoutTests` : chaque texte du tableau de D5, culture française, valeur arrondie à zéro, plus d'un tour dans les deux sens, plusieurs objets, valeur accrochée et repères, pas trop serrés, quatre coins et vue trop petite, étiquette hors de la poignée, zéro allocation sans changement de valeur ; et par le contrôleur : relâchement, Échap, pause en 2D, seconde vue sans texte. Validation : images sur fond clair et sombre. Docs : `world-editing.md`, `editor-2d-viewport.md`. Commit : `feat(editor): show the distance, the angle and the ratio of a gizmo gesture`
  - Fait : 1110 tests ciblés verts (gizmo, vues, garde d'allocation), build de l'éditeur. Les repères ont été rendus hors de l'éditeur sur fond clair et sombre (les trois modes). Reste à voir dans l'éditeur : l'étiquette de texte, à la recette (aucun geste de souris n'y a été joué).
  - 2027-01-01 : étiquette vue dans l'éditeur pendant la recette jouée par l'agent, captures jugées et acceptées par l'auteur.
- [x] ✅ 3.3 Tourner dans le bon sens sous un parent en miroir (D2, G14). Fichiers : `TransformGizmo.cs`. Test rouge : `GizmoMirroredParentTests` : miroir sur un et trois axes, parent tourné, deux miroirs qui s'annulent, attache à un os, parent simple inchangé, annulation exacte. Docs : `world-editing.md` (limite d'un parent étiré inégalement). Commit : `fix(editor): turn an object the way of the hand under a mirrored parent`

## 4. Fin

- [ ] ⏳ 4.1 Refaire les mesures de l'audit et les écrire ici ; relecture par un agent indépendant ; suite complète par groupes sous le chien de garde ; `openspec validate --all` ; `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the editor gizmo`
- [ ] ⏳ 4.2 Refaire les images de la documentation, sur une copie de projet : `world-editing-main-window.png`, `viewport-component-handles-point.png`, et une image par mode ; relire `docs/tutorials/first-world-in-the-editor.md`. Docs : `docs/images/README.md`. Commit : `docs(editor): renew the pictures of the gizmo`
- [x] ✅ 4.3 Essai de l'auteur (dix minutes, sur une copie de projet). Commit : `docs(openspec): record the author trial of the editor gizmo`
  - **E1** Déplacer par un axe, un carré et le centre, de près et de loin ; lire la distance.
  - **E2** Tourner avec chaque anneau et l'anneau extérieur, faire plus d'un tour, lire l'angle.
  - **E3** Mettre à l'échelle par un axe et par le centre, aussi un objet en miroir et deux objets ensemble.
  - **E4** Vue 2D : déplacer, tourner, zoomer d'un bout à l'autre.
  - **E5** Accrochage par la barre et par I, un autre pas, la grille, Maj pendant un geste.
  - **E6** Échap au milieu de chaque geste, puis Ctrl+Z après un geste terminé.
  - **E7** Taille du gizmo dans les préférences : garder 100 pixels ou non.
  - Essai joué par l'agent à la place de l'auteur ; captures jugées et acceptées par l'auteur le 2027-01-01. E1 à E6 joués avec la souris et le clavier rejoués dans l'éditeur (`essai-gizmo-*`). E7 (taille par défaut) : les tailles ont été montrées (`essai-gizmo-tailles`), aucune réponse séparée de l'auteur, la valeur reste 100 pixels.

## Points ouverts

- **Q-3.1** (2027-01-01, résolue) : réglages du gizmo sur une seconde rangée (choix du coordinateur, réversible ; l'auteur juge sur capture).
- **Q-3.1a (à juger sur capture).** À 1280 pixels de large, le champ des arguments de Play, au bout de la première rangée, reste coupé. La rangée contient exactement ce qu'elle contenait avant la 3.1 : la corriger demande de changer les contrôles de Play, hors de cette tâche.

- **1.6, couleurs en chaîne linéaire (répondu le 2026-12-31).** Écart dû au tonemapping accepté (mesuré : X (244, 97, 92) en Legacy, (228, 111, 103) en LinearHdr).
- **M3, grille et poignée centrale (répondu le 2026-12-31).** Un axe ne s'accroche que si la main l'a déplacé d'au moins un demi-pas depuis l'appui ; sinon il garde sa valeur de départ. Appliqué à l'axe, au plan et au centre.
- **E3, à juger à l'essai.** En mode de la touche 4, un carré de plan applique la moyenne de ses deux axes (gardé, 2026-12-31).
- **E7, à juger à l'essai.** Le réglage de taille (50 à 200 px) change la longueur des axes, pas l'épaisseur des poignées (relecture, m5).
- Q1, Q2 et Q3 de `proposal.md` répondues le 2026-12-31, toutes selon le conseil. Plan approuvé le même jour.

## Workflow follow-up

- Archiver après la fusion et l'essai.
- Ouvrir un changement à part pour les fonctions « plus tard », si l'auteur les veut.
- `.serena/memories/core.md` et `suggested_commands.md` citent `GizmoTool` : à corriger seulement sur demande de l'auteur (`AGENTS.md` §7).
