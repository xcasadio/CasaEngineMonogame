# Plan agent IA — Entités cachées et axe haut dans la vue de l'éditeur

Plan d'exécution de deux demandes de l'auteur du 2026-12-01, faites en ouvrant dans l'éditeur un monde dont les entités sont cachées au départ et dont l'axe haut est Z.
Les décisions D1 → D3 ci-dessous ont été arbitrées avec l'auteur le 2026-12-01 : **ce plan les applique, il ne les rediscute pas**. Les points P1 → P8 ont été proposés par l'agent et validés avec le plan par l'auteur le 2026-12-01 (« Oui, lance en AUTO »).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

1. **Entités cachées éditables.** Dans la vue « World Viewport », en mode édition, une entité dont `is_visible` vaut `false` est dessinée et sélectionnable, marquée comme cachée, sans que son état change : le Play, le Launcher et tout le runtime gardent `is_visible` tel quel. Un bouton de la barre de la vue masque ou montre ces entités. L'Inspector permet de modifier `is_visible`, avec annuler et rétablir.
2. **Axe haut du monde.** La caméra de la vue (orbite, vol, panoramique) et la grille 3D suivent l'axe haut **de l'espace de rendu** du monde ouvert, déduit de sa politique d'espace (`space_policy`) : Z pour `identity_3d_z_up`, Y pour toutes les autres (`Identity3d`, `Planar2d`, `TopDownElevation`, nom vide). Un monde Y-haut garde exactement le comportement d'aujourd'hui. Le gizmo ne change pas : ses poignées travaillent déjà sur les axes du monde.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-01)

Branche courante du sous-module : `chantier/walk-mesh` à `9c9c5a76` ; `main` à `26254030` (`git log --oneline -1 main`). Non suivis préexistants de l'auteur : `Projects/PixelUiSample/.casaeditor/`, `Projects/SpriteCutsceneSample/.casaeditor/` (ne jamais les indexer).

**Visibilité.**

- `Entity.IsVisible` : `public bool IsVisible { get; set; } = true;` (`CasaEngine/Framework/Scene/Entities/Entity.cs:130`), lu du JSON `is_visible` (`Entity.cs:626-634`), écrit par l'éditeur seulement quand il vaut `false` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:93-96`). ADR-0129 l'a introduit (« gates drawing »).
- Seul point de contrôle du dessin : `Entity.Draw(float)` sort si `!IsVisible` avant de dessiner la racine et les enfants (`Entity.cs:554-575`). `World.Draw(in RenderFrame frame)` appelle `entityBase.Draw(0f)` pour chaque entité trouvée dans le frustum (`World.cs:1023-1049`). `RenderFrame` porte des propriétés `init` (`CasaEngine/Framework/Rendering/RenderFrame.cs:14`).
- Autres lecteurs : `WorldLightCollector.CollectFromEntity` (`CasaEngine/Framework/Rendering/WorldLightCollector.cs:34`), `VideoSpriteComponent.TrySubmitBackground` (`VideoSpriteComponent.cs:161`), et les overlays de lumière et de particules de l'éditeur (`CasaEngine.Editor/Runtime/Overlays/EditorLightOverlayCollector.cs:38`, `EditorParticleOverlayCollector.cs:38`). `VideoSpriteComponent` cache son entité à `InitializeWithWorld` quoi que dise `is_visible` (`VideoSpriteComponent.cs:141`, ADR-0130).
- La vue de l'éditeur dessine le monde par le même chemin que le runtime : `OverlayViewPipeline.RenderOpaque` appelle `view.World.Draw(in frame)` (`CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs:100-105`), puis ajoute ses overlays (`:26-77`). Option existante de la vue : `WorldViewportPanel.ShowEditorOverlays` (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:59`, `:1416`) ; état Play : `_isPlayModeActive` (`:203`, `IsPlayModeActive` `:381`).
- Picking : le pool est fait de toutes les entités, sans filtre de visibilité (`CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs:649-677`), testé par `ray.Intersects(entity.BoundingBox)` (`GizmoTool/Gizmo.cs:1008-1048`). Aujourd'hui, un clic peut donc sélectionner une entité cachée qu'on ne voit pas.
- La hiérarchie sélectionne une entité cachée sans contrôle (`EntitiesPanel.cs:258-280`, `WorldViewportPanel.SetSelectedEntity` `:647-652`). Aucun contrôle d'`IsVisible` dans `EntityDetailsPanel.cs` ni `EntitiesPanel.cs` : le drapeau ne s'édite que dans le JSON.
- Le Play travaille sur une copie sérialisée ; le monde édité n'est jamais touché (`CasaEngine.EditorServices/PlayMode/EditorWorldPlaySnapshot.cs:5-26`, `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:34-84`, ADR-0018).
- Défaut probable, non prouvé : `EditorWorldEditingService.AddEntity` appelle `entity.ReActivate()` (`EditorWorldEditingService.cs:20`, `:53`), qui remet `IsVisible` à `true` (`Entity.cs:438`). Le reparentage sauve et restaure le drapeau pour cette raison (`EditorWorldOperations.cs:186-192`, commentaire « as Delete and its Undo do »). Le chemin d'annulation d'une suppression et la duplication n'ont pas été tracés.
- Le debug draw physique (walk mesh, solides, segments) est dessiné au niveau du monde, sans filtre de visibilité (`PhysicsDebugViewRendererComponent.cs:30-76`).

**Axe haut.**

- La politique d'espace d'un monde : `World.SpacePolicyName` (`World.cs:83`), lu de `space_policy` (`World.cs:1156`), réécrit par l'éditeur (`EditorEntityJsonSerializer.cs:50`) ; résolue par `SimulationSpacePolicy.CreateByName` (`CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:85-108`). `Up` vaut `Vector3.Up` pour la base (`:34`), `Vector3.UnitZ` pour `TopDownElevation` (`:160`) et `identity_3d_z_up` (`:195`). `Identity3dZUp` rend les poses telles quelles (`:198-207`).
- `CasaEngine.Editor` ne lit nulle part la politique d'espace (`rg "SimulationSpacePolicy|SpacePolicy|space_policy" CasaEngine.Editor` : aucun résultat).
- Navigation partagée runtime/éditeur, codée Y-haut (ADR-0089) : `ViewportCameraNavigation.ComputeForward` met le pitch sur Y (`CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs:276-280`), `ComputeRight` reste dans le plan XZ (`:283-286`), `MinPitch`/`MaxPitch` (`:134-135`), marche horizontale (`:480`), panoramique (`:520-523`), touches de vol « haut du monde » sur `Vector3.Up` (`:564-569`, `:300-301`).
- `OrbitCameraComponent.ComputeOrientation` = rotation autour de `Vector3.Up` puis de `Vector3.Right` (`CasaEngine/Framework/Scene/Entities/Components/OrbitCameraComponent.cs:136-139`), demi-tour autour de `Vector3.Up` (`:157`), `SetCamera` déduit yaw et pitch sur Y (`:118-120`). `EditorViewportCameraController` écrit dans ce composant (`CasaEngine.Editor/Runtime/EditorViewportCameraController.cs:58-61`, `:121-127`, `:142`).
- Grille 3D dans le plan XZ à Y = 0 (`CasaEngine.Editor/Runtime/DebugTools/GridComponent.cs`, lignes construites en `new Vector3(x, 0, ±Size)`), appelée par `WorldViewportPanel.RenderEditorGrid` (`:2112-2128`) ; grille 2D dans le plan XY (`DrawForView2d`).
- Gizmo : la poignée XY coupe le plan de normale Z et déplace de (X, Y, 0) (`GizmoTool/Gizmo.cs:452-468`) ; la poignée ZX coupe le plan de normale Y et déplace de (X, 0, Z) (`:501-514`). Chaque poignée désigne un plan d'axes du monde, sans notion de haut : en Z haut, la poignée XY est déjà la poignée du sol. Rien à changer.
- `ViewportCameraState` (struct, `ViewportCameraNavigation.cs:41-75`) calcule `Forward` par la méthode statique `ComputeForward(Yaw, Pitch)` et `Eye => Pivot - Forward * Distance` (`:56-58`) ; la navigation lit `state.Eye` (`:481`, `:494`). `From(OrbitCameraComponent)` et `ApplyTo` copient pivot, distance, yaw et pitch. Utilisateurs : `ScriptArcBallCamera.cs:138`, `EditorViewportCameraController`, `WorldViewportPanel`, tests `ViewportCameraNavigationTests`, `ScriptArcBallCameraOrbitTests`.
- `OrbitCameraComponent` : constructeur de copie (`OrbitCameraComponent.cs:79-85`), `Load` lit `target`, `distance`, `yaw`, `pitch` (`:126-134`).
- `main` (`26254030`) n'a ni `identity_3d_z_up` (seul `TopDownElevation` y a `Up => UnitZ`), ni `Projects/WalkMeshSample` (`git show main:…SimulationSpacePolicy.cs`, `git ls-tree main Projects/`).
- La caméra de jeu n'a pas besoin de l'axe haut : sa vue est l'inverse de sa transformation (`PerspectiveCameraComponent.cs:81-90`, ADR-0147). Mesure sur un monde Z-haut existant : la caméra d'un monde de l'auteur a les axes droite (0,993 ; −0,121 ; 0), haut (0,013 ; 0,105 ; 0,994), avant (0,120 ; 0,987 ; −0,106), calculés depuis son quaternion : repère direct, Z vers le haut de l'image, aucun miroir. Le monde y paraît couché seulement parce que la caméra de l'éditeur suppose Y haut.
- Cadrer la sélection existe déjà : touche F et double-clic dans la hiérarchie (`ViewportCameraNavigation.cs:312-319`, `WorldViewportPanel.cs:612-619`, `:815-858`, `GameEditor.cs:4395-4398`) ; le cadrage garde yaw et pitch.
- Sample Z-haut existant : `Projects/WalkMeshSample` (`WalkMeshWorld.world`, `space_policy` `identity_3d_z_up`).
- Dernier ADR : 0168 ; prochain libre : ADR-0169. `origin/main` s'arrête à 0159 : les numéros 0160 et suivants peuvent être renumérotés à la fusion.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Comme dans les moteurs modernes, un monde s'édite même quand ses entités sont cachées au départ. Les données ne changent pas pour ça : `is_visible` reste l'état de départ du jeu. |
| D2 | La vue de l'éditeur suit l'axe haut du monde ouvert ; aucun axe propre à un jeu dans le moteur. |
| D3 | Un plan moteur, sur une branche dédiée, approuvé avant tout code (« Oui, écris le plan », 2026-12-01). |

## Points validés (proposés par l'agent, validés par l'auteur le 2026-12-01)

| Réf | Proposition |
|---|---|
| P1 | **Mécanisme.** Une surcharge additive `World.Draw(in RenderFrame frame, bool drawHiddenEntities)` ; `World.Draw(in RenderFrame frame)` l'appelle avec `false`. Elle appelle une surcharge `Entity.Draw(float elapsedTime, bool drawHidden)` ; `Entity.Draw(float)` appelle la surcharge avec `false`. `RenderFrame` et `RenderPipeline` ne changent pas. `IsVisible` n'est jamais modifié. Côté éditeur, une propriété `DrawsHiddenEntities` (`false` par défaut) de l'instance d'`OverlayViewPipeline` est passée par `RenderOpaque` à la nouvelle surcharge ; elle vaut `true` seulement si `AllowsHiddenEntities && !HasWorldOverride && !IsPlayModeActive && bouton actif`. `AllowsHiddenEntities` est une nouvelle propriété de `WorldViewportPanel`, `false` par défaut, mise à `true` en un seul endroit : la création de la vue principale (`GameEditor.cs:1564`, à côté de `ShowGizmoToolbar = true`). Les autres instances de `WorldViewportPanel` (aperçu de cutscene `CutsceneAssetInspectorPanel.cs:1097`, animation 2D `Animation2dAssetInspectorPanel.cs:261`, asset d'entité `EntityAssetEditorPanel.cs:82`, matériaux `GameEditor.cs:4054`) la laissent à `false`. Les aperçus (cutscene, animation 2D, particules, asset), le Play et le Launcher restent à `false`. |
| P2 | **Marque.** Une entité cachée dessinée reçoit une boîte filaire de couleur dédiée (overlay de l'éditeur, par ses bornes), pour la distinguer d'une entité visible ; pas de teinte par entité dans les renderers (aucun renderer ne prend de teinte par entité aujourd'hui). Dans la hiérarchie, son nom est grisé. |
| P3 | **Bouton.** Un bouton à bascule « Hidden entities » dans la barre de la vue, actif par défaut. Quand il est coupé, les entités cachées ne sont ni dessinées ni sélectionnables par clic dans la vue (la hiérarchie les sélectionne toujours). Quand il est actif, le picking les prend, comme aujourd'hui. Le choix est gardé dans les préférences de l'éditeur (ADR-0091). |
| P4 | **Ce qui reste fidèle au jeu.** Les lumières cachées n'éclairent pas, le fond vidéo d'une entité cachée n'est pas soumis, les overlays de lumière et de particules d'une entité cachée restent absents : `WorldLightCollector`, `VideoSpriteComponent.TrySubmitBackground` et les deux collecteurs d'overlay ne changent pas. |
| P5 | **Inspector.** Une case « Visible in game » dans la section de l'entité, qui écrit `is_visible`, avec annuler et rétablir par l'historique existant. Si le défaut d'`AddEntity` est prouvé par un test (annuler une suppression, dupliquer), il est corrigé dans la même tâche : une opération de l'éditeur ne change pas `is_visible`. |
| P6 | **Axe haut, porteur et base.** Un enum public `ViewportUpAxis { Y = 0, Z = 1 }` (défaut Y, valeur zéro). Il est porté par un champ `UpAxis` de `ViewportCameraState` (repris par `From`, écrit par `ApplyTo`) et par une propriété `UpAxis` d'`OrbitCameraComponent` (**non sérialisée**, aucun format modifié ; copiée par le constructeur de copie). La base Z est la base Y tournée de +90° autour de X : B(x, y, z) = (x, −z, y). Donc à yaw 0 et pitch 0, l'avant vaut −Z en Y haut et +Y en Z haut ; la droite vaut +X dans les deux ; base directe (droite = avant × haut) ; un yaw croissant tourne l'avant vers la droite dans les deux cas. Concrètement : `ComputeForward(yaw, pitch, upAxis)` = B(`ComputeForward(yaw, pitch)`) pour Z, `ComputeRight(yaw, upAxis)` idem, l'orientation de l'orbite = B × orientation Y, `SetCamera` applique B⁻¹ au vecteur cible→position avant la formule existante. Le demi-tour du cas distance négative garde son expression actuelle `orientation * CreateFromAxisAngle(Vector3.Up, π)`, appliquée à l'orientation déjà tournée par B : c'est une rotation autour du haut local de la caméra, pas de l'axe du monde. Seules les touches de vol « haut du monde » prennent l'axe du monde. Les surcharges sans axe gardent leur code tel quel : pour Y, tout est identique au bit près. `EditorViewportCameraController` est le seul endroit de l'éditeur qui fixe l'axe, et il le donne à la fois à l'état de navigation et à l'orbite. |
| P7 | **Source de l'axe dans l'éditeur.** À l'ouverture et au rechargement d'un monde, la World Viewport résout la politique par `SimulationSpacePolicy.CreateByName(world.SpacePolicyName, …)` (politique du projet si le nom est vide, comme `PhysicsSystemComponent.ResolveSpacePolicy`), sans dépendre de la création du monde physique, puis prend l'axe haut **de rendu** : d = `DeriveRenderPosition(Up)` − `DeriveRenderPosition(0)`, normalisé ; +Z donne `Z`, +Y donne `Y`, tout autre résultat donne `Y` avec un message dans les Logs. Cela donne Z pour `identity_3d_z_up`, Y pour `Identity3d`, `Planar2d` et `TopDownElevation` (dont le rendu replie l'élévation vers +Y). La grille 3D passe dans le plan XY à Z = 0 pour Z ; la vue 2D ne change pas. La pose de départ de la caméra garde ses angles, exprimés dans la base de l'axe. |
| P8 | **ADR.** ADR-0169 « The editor viewport draws hidden entities without changing them » et ADR-0170 « The editor viewport follows the up axis of the world's space policy », `Proposed`. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/editor-hidden-entities-up-axis`**, créée depuis la base choisie par l'auteur (O1). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque. L'agent ne lance pas l'éditeur : le regard dans l'éditeur revient à l'auteur.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (`World.Draw`, `Entity.Draw`, navigation, grille, overlays) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive, aucun format d'asset modifié.
- Nommage : aucun plan, ADR, commit ou fichier de ce chantier ne nomme un jeu tiers ni un projet client.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau sur les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, aucun test existant modifié (hors tests flaky connus `ShowHideSpriteCutsceneActionsTests.AnEntityWithoutASpriteRoot_FailsThePlayNamingIt` et `OpenAlCallbackDeviceLossTests.*`, rejoués isolément).
- Samples relancés par le Launcher, fermés avec le code 0 : `Projects/WalkMeshSample` (Z haut), `Projects/RPGDemo` (Y haut) ; aucune différence d'image attendue (le runtime ne dessine jamais les cachées).
- Regard de l'auteur dans l'éditeur (🧪) : un monde Z-haut ouvert debout, grille horizontale ; un monde Y-haut inchangé ; entités cachées dessinées, marquées, sélectionnables, bouton de bascule, case « Visible in game » avec annuler ; Play qui garde l'état réel.

---

## Phase 0 — Préparation

### ✅ T0.1 — Branche et plan

- Objectif : branche créée depuis la base choisie (O1), plan indexé.
- Fichiers : `ai-agent/tasks/editor-hidden-entities-up-axis-tasks.md`, `ai-agent/README.md`.
- Étapes :
  1. Créer `chantier/editor-hidden-entities-up-axis` depuis la base de O1.
  2. Vérifier que les faits de « État vérifié » tiennent à cette base (fichiers et lignes cités). Un écart qui touche une décision (P1 à P8) arrête la tâche en ⚠️ Blocked ; un simple décalage de ligne est noté ici.
  3. Si la base est `main`, appliquer la variante de O1 (phase 2 en ⚠️ Blocked, références et numéros d'ADR ajustés) avant tout code.
- Validation : `git log --oneline -1` sur la base attendue ; `rg identity_3d_z_up CasaEngine` et `Projects/WalkMeshSample` présents si la base est `chantier/walk-mesh` ; faits relus.
- Commit : `docs(tasks): plan hidden entities and the world up axis in the editor viewport`
- Note de validation (2026-12-01) : branche `chantier/editor-hidden-entities-up-axis` créée depuis `chantier/walk-mesh` `9c9c5a76` (base O1). `rg identity_3d_z_up CasaEngine` : `SimulationSpacePolicy.cs:12` ; `Projects/WalkMeshSample` présent ; ADR-0164 à 0168 dans `docs/decisions/`. Faits de « État vérifié » relus : tous tiennent (`Entity.IsVisible` `:130`, `Entity.Draw` `:554-575`, `World.Draw` `:1023-1049`, `OverlayViewPipeline.RenderOpaque` `:100-105`, `WorldViewportPanel` `ShowEditorOverlays` `:59`, `HasWorldOverride` `:706`, `GameEditor.cs:1564-1565`, quatre autres `new WorldViewportPanel` aux emplacements cités, `ViewportCameraState`/`ComputeForward`/`ComputeRight`/`MinPitch`, `OrbitCameraComponent`, `CreateByName` `:85-108`, `Up` `:34`/`:160`/`:195`, `EditorWorldEditingService.cs:20` et `:53`, `Entity.cs:438`, aucun usage de la politique d'espace dans `CasaEngine.Editor`). Écarts sans effet sur P1-P8 : la grille écrit `0.0f` et non `0` ; `SimulationSpacePolicy.CreateByName` prend le seul nom (`string name`) ; `DeriveRenderPosition` existe aux lignes 64, 163, 198.

## Phase 1 — Entités cachées

### ✅ T1.1 — Dessiner les cachées sur demande d'une image

- Objectif : P1 dans le runtime, sans effet par défaut.
- Fichiers : `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, tests dans `CasaEngine.Tests`.
- Étapes :
  1. Ajouter `World.Draw(in RenderFrame, bool drawHiddenEntities)` ; l'ancienne surcharge l'appelle avec `false`.
  2. Ajouter `Entity.Draw(float, bool drawHidden)` ; l'ancienne l'appelle avec `false`. Le sous-arbre d'un parent caché suit la même règle.
  3. Vérifier par `rg` qu'aucun appelant du runtime n'utilise la nouvelle surcharge.
- Validation : tests unitaires (entité cachée non dessinée par défaut, dessinée avec le réglage, `IsVisible` inchangé après l'image, enfant d'un parent caché) ; build des deux solutions ; tests complets.
- Commit : `feat(scene): let a world draw its hidden entities on request`
- Note de validation (2026-12-01) : `World.Draw(in RenderFrame, bool drawHiddenEntities)` et `Entity.Draw(float, bool drawHidden)` ajoutées ; les anciennes surcharges les appellent avec `false`, le drapeau est transmis aux enfants. `IsVisible` n'est jamais écrit. `rg` : seul `World.Draw` appelle la nouvelle surcharge d'`Entity` ; aucun appelant du runtime n'utilise `World.Draw(in frame, bool)`. Tests `CasaEngine.Tests/Scene/DrawHiddenEntitiesTests.cs` : 9 verts (cachée non dessinée par défaut, dessinée avec le réglage, `IsVisible` inchangé, parent caché et enfant, enfant caché, monde). Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés. `dotnet test` complet : 9347 verts sur 9348 ; l'échec `OpenAlCallbackDeviceLossTests` (flaky connu) est vert rejoué isolément.

### 🧪 T1.2 — La World Viewport dessine, marque et choisit les cachées

- Objectif : P2 et P3 dans l'éditeur ; P4 respecté.
- Fichiers : `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs` (propriété `DrawsHiddenEntities` passée par `RenderOpaque`, P1), `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Controls/EntitiesPanel.cs`, préférences de l'éditeur (`EditorPreferences`), tests.
- Étapes :
  1. Réglage de la vue par une fonction pure de (`AllowsHiddenEntities`, `HasWorldOverride`, `IsPlayModeActive`, bouton) selon P1 ; `AllowsHiddenEntities = true` posé seulement dans `GameEditor.GetOrCreateWorldViewportContent` (`GameEditor.cs:1564`). Le filtre de picking (étape 3) et la marque (étape 2) suivent le même réglage.
  2. Overlay : boîte filaire de couleur dédiée autour des entités cachées dessinées, par les renderers d'overlay existants, sans allocation par image.
  3. Picking : quand le bouton est coupé, le pool exclut les entités cachées (et celles dont un parent est caché).
  4. Hiérarchie : nom grisé pour une entité cachée.
  5. Bouton dans la barre de la vue, gardé dans les préférences.
- Validation : tests de la logique pure (le réglage vaut `true` seulement pour `AllowsHiddenEntities` vrai, sans monde substitué, hors Play, bouton actif ; il vaut `false` pour une instance d'aperçu — `AllowsHiddenEntities` faux ou monde substitué — même avec le bouton actif et hors Play ; filtre du pool de picking ; préférence lue et écrite) ; `rg "AllowsHiddenEntities = true"` ne trouve que `GameEditor.cs` ; build ; tests complets. 🧪 pour le regard dans l'éditeur.
- Commit : `feat(editor): draw, mark and pick hidden entities in the world viewport`
- Note de validation (2026-12-01) : réglage pur `HiddenEntitiesViewRules.ShouldDrawHiddenEntities(allows, hasWorldOverride, isPlayModeActive, bouton)` ; `OverlayViewPipeline.DrawsHiddenEntities` (faux par défaut) passé par `RenderOpaque` à `World.Draw(in frame, true)` ; `WorldViewportPanel.AllowsHiddenEntities` (faux par défaut), posé à `true` seulement dans `GameEditor.GetOrCreateWorldViewportContent` (`rg "AllowsHiddenEntities = true"` : un seul résultat, `GameEditor.cs`). Marque : `EditorHiddenEntityOverlayCollector` (liste réutilisée) et `EditorHiddenEntityWireOverlayRenderer` (boîte filaire orange, état GPU restauré par `GraphicsStateGuard`), tirés dans la passe d'overlay vectoriel ; une entité cachée ou sous une entité cachée est marquée. Picking : `EditorViewportGizmoController.PicksHiddenEntities` reconstruit le pool sans les cachées (et leur sous-arbre) ; choix là où le plan se taisait : une vue qui n'autorise pas les cachées (`AllowsHiddenEntities` faux) garde son picking tel quel (`PicksHiddenEntities = !AllowsHiddenEntities || réglage`), pour ne rien changer aux aperçus. Hiérarchie : nom à 50 % d'opacité pour une entité cachée ou sous une cachée (affichage rafraîchi à la reconstruction de l'arbre : T1.3 le rafraîchira après un changement d'`is_visible`). Bouton à bascule (icône `EyeOff`, infobulle « Hidden entities »), ajouté seulement si `AllowsHiddenEntities`, actif par défaut ; préférence `viewport.show_hidden_entities` (nouveau bloc additif de `editor.preferences.json`, `true` par défaut, lecture tolérante). Tests `CasaEngine.Tests/Editor/HiddenEntitiesViewTests.cs` : 18 verts (table du réglage, une seule combinaison vraie sur 16, pool de picking, collecteur, préférence lue, écrite, clamp). Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés. `dotnet test` complet : 9366 verts sur 9366. Reste à voir par l'auteur dans l'éditeur (non lancé) : entités cachées dessinées et marquées, bouton, clic, nom grisé.

### 🧪 T1.3 — Case « Visible in game » et opérations qui gardent l'état

- Objectif : P5.
- Fichiers : `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` (ou l'éditeur de section d'entité), `CasaEngine.Editor/…/EditorWorldEditingService.cs`, `EditorWorldOperations.cs` si besoin, tests.
- Étapes :
  1. Écrire d'abord les tests : supprimer puis annuler, dupliquer, reparenter une entité `is_visible: false`, puis sauver et relire le monde. Constater l'état actuel.
  2. Si un test échoue, corriger pour que l'opération garde `IsVisible`.
  3. Ajouter la case, branchée sur l'historique existant (annuler et rétablir), et l'astérisque de modification du monde.
- Validation : les tests de l'étape 1 passent ; test de la commande d'historique ; build ; tests complets. 🧪 pour le regard.
- Commit : `feat(editor): edit whether an entity is visible in game and keep it through editing`
- Note de validation (2026-12-01) : défaut prouvé par les tests écrits d'abord (6 échecs sur 7 avant correction) : `AttachEntity` appelle `ReActivate`, qui remet `IsVisible` à `true`, et `DetachEntity` passe par `Destroy`, qui le met à `false` ; ajouter une entité cachée, annuler une suppression, dupliquer une cachée la rendaient visible (le reparentage gardait déjà l'état, mais le test partait d'un ajout qui la perdait). Correction : surcharge `EditorWorldEditingService.AttachEntity(world, entity, parent, bool wasVisible)` qui recache l'entité quand `wasVisible` est faux ; `EditorWorldOperations.AddEntity`, `DuplicateEntity` et `DeleteEntity` lisent `IsVisible` avant le premier détachement ; `WorldViewportPanel.DeleteEntities` garde `WasVisible` dans `EntityDeletion`. Choix là où le plan se taisait : on ne force que le cas caché (`wasVisible` vrai garde le comportement d'avant, pour ne pas défaire le masquage fait par `VideoSpriteComponent.InitializeWithWorld`, ADR-0130) ; le drop d'asset (entités neuves, visibles) est inchangé. Commande d'historique `EditorWorldOperations.SetEntityVisibleInGame(context, entity, isVisible, afterApply)` (« Change Entity Visibility », aucune entrée si la valeur ne change pas, `afterApply` appelé à l'exécution, l'annulation et le rétablissement) ; case « Visible in game » en première ligne de la grille de l'entité dans `EntityDetailsPanel`, qui lève l'événement `EntityVisibilityChanged` ; `GameEditor` le branche sur `EntitiesPanel.Refresh()` pour regriser le nom dans la hiérarchie. L'astérisque de modification vient de la révision de l'historique du contexte monde (test : la révision change). Tests `CasaEngine.Tests/Editor/HiddenEntityEditingTests.cs` : 10 verts (ajout, suppression racine et enfant, entité visible, duplication, reparentage, sauvegarde `is_visible` false seulement pour la cachée puis relecture, commande d'historique, même valeur, révision). Builds des deux solutions : 0 erreur, aucun avertissement nouveau (461 avant et après sur la solution éditeur, 0 sur le projet de tests). `dotnet test` complet : 9376 verts sur 9376. Hors tâche, constaté : `ReActivate` et `Destroy` touchent aussi `IsEnabled`, une entité désactivée revient donc activée après annulation d'une suppression ; non corrigé (le plan ne vise que `is_visible`). La case apparaît aussi dans l'inspecteur de l'éditeur d'asset d'entité (même `EntityDetailsPanel`). Reste à voir par l'auteur dans l'éditeur (non lancé) : la case, l'annulation et le rétablissement, le nom grisé qui suit, l'astérisque.

## Phase 2 — Axe haut

### ✅ T2.1 — Navigation et orbite autour d'un axe haut

- Objectif : P6.
- Fichiers : `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs` (`ViewportUpAxis`, `ViewportCameraState`, `ViewportCameraNavigation`), `CasaEngine/Framework/Scene/Entities/Components/OrbitCameraComponent.cs`, tests (`CasaEngine.Tests/Scene/ViewportCameraNavigationTests.cs` et nouveau fichier de tests Z haut).
- Étapes :
  1. Ajouter `ViewportUpAxis`, le champ `UpAxis` de `ViewportCameraState` (`Forward` et `Eye` l'utilisent ; `From` et `ApplyTo` le copient) et la propriété `UpAxis` d'`OrbitCameraComponent` (copiée par le constructeur de copie, non lue ni écrite par `Load`).
  2. Ajouter les surcharges avec axe de `ComputeForward` et `ComputeRight` ; la navigation (marche, rotation sur place, orbite, panoramique, vol) les appelle avec `state.UpAxis`. Les surcharges sans axe ne changent pas.
  3. `OrbitCameraComponent` : orientation et `SetCamera` dans la base de l'axe ; demi-tour inchangé dans son expression, appliqué à l'orientation tournée (P6).
- Validation :
  - Tests existants inchangés et verts ; un test compare, pour Y, l'ancienne formule et la nouvelle sur une grille de yaw et pitch : égalité au bit près.
  - Tests Z haut : à yaw 0 et pitch 0, avant = +Y et droite = +X ; pitch positif lève l'avant vers +Z ; l'œil reste fixe sous la rotation sur place (Look) et ne monte pas sous la marche horizontale (MoveAndTurn) ; après `ApplyTo`, `state.Eye` égale la position locale posée par l'orbite ; un glissé vers la droite tourne la vue vers la droite (même sens écran qu'en Y) ; `SetCamera` puis lecture de la pose redonne la même position ; touches de vol « haut du monde » sur Z ; le clone garde `UpAxis` ; à distance négative et pitch non nul en Z, l'avant de la caméra (`Vector3.Transform(Vector3.Forward, camera.LocalOrientation)`) égale −Direction et son haut a une composante Z positive (aucun roulis).
  - Build des deux solutions ; tests complets.
- Commit : `feat(cameras): navigate and orbit around a given up axis`
- Note de validation (2026-12-01) : `ViewportUpAxis { Y = 0, Z = 1 }` ajouté ; `ViewportCameraState.UpAxis` (constructeur à 5 arguments, celui à 4 reste et vaut Y ; `Forward`, `Eye`, `From` et `ApplyTo` l'utilisent) ; `OrbitCameraComponent.UpAxis` (non sérialisé, ni lu ni écrit par `Load` ou le sérialiseur, copié par le constructeur de copie, son setter repose la caméra). Surcharges `ComputeForward(yaw, pitch, upAxis)`, `ComputeRight(yaw, upAxis)` et `GetUpVector(upAxis)` ; pour Y elles appellent les anciennes méthodes, inchangées ; la navigation (marche, rotation sur place, orbite, panoramique, molette, vol) passe `state.UpAxis`, les touches de vol « haut du monde » prennent `GetUpVector`. `OrbitCameraComponent` : orientation Z = quart de tour +90° autour de X × orientation Y (Hamilton, comme l'expression existante), `SetCamera` applique l'inverse (x, y, z) vers (x, z, -y) au vecteur cible vers position avant la formule existante, demi-tour de la distance négative inchangé dans son expression. Choix là où le plan se taisait : `ApplyTo` écrit `UpAxis` avant le pivot, la distance et les angles, pour que la première pose utilise déjà la bonne base ; `Direction` et `Right` suivent l'axe. Tests `CasaEngine.Tests/Scene/ViewportCameraNavigationUpAxisTests.cs` : 19 verts (Y : formules et pose d'orbite égales au bit près sur 11 yaws x 8 pitches ; Z : avant +Y et droite +X à zéro, pitch positif vers +Z, base = base Y tournée, base directe, œil fixe sous Look, pas de montée sous MoveAndTurn, panoramique, vol sur Z et sur Y, glissé à droite tourne à droite pour Y et Z, `ApplyTo`, `From`, `SetCamera` aller-retour et au zénith, distance négative sans roulis, clone). Tests existants inchangés. Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés. `dotnet test` complet : 9395 verts sur 9395.

### 🧪 T2.2 — La World Viewport prend l'axe haut du monde

- Objectif : P7.
- Fichiers : `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Runtime/EditorViewportCameraController.cs`, `CasaEngine.Editor/Runtime/DebugTools/GridComponent.cs`, tests.
- Étapes :
  1. Résoudre l'axe de rendu à l'ouverture et au rechargement du monde (P7), par une fonction pure testable ; le passer à `EditorViewportCameraController`, qui le donne à l'état de navigation et à l'orbite.
  2. Grille 3D : plan XZ à Y = 0 pour Y (inchangé), plan XY à Z = 0 pour Z.
  3. Gizmo et vue 2D inchangés.
- Validation : tests de la résolution (Y pour `Identity3d`, `Planar2d`, `TopDownElevation` et le nom vide avec une politique de projet `Identity3d` ; Z pour `identity_3d_z_up`) ; tests de la grille (toutes les lignes à Z = 0 pour Z, à Y = 0 pour Y, mêmes lignes qu'aujourd'hui pour Y) ; test du contrôleur (l'état et l'orbite reçoivent le même axe) ; build ; tests complets ; samples `WalkMeshSample` et `RPGDemo` relancés par le Launcher (code 0). 🧪 pour le regard dans l'éditeur.
- Commit : `feat(editor): follow the up axis of the world's space policy in the world viewport`
- Note de validation (2026-12-01) : résolveur pur `ViewportUpAxisResolver` (`CasaEngine.Editor/Runtime`) : nom nommé résolu par `SimulationSpacePolicy.CreateByName`, nom vide par la politique du projet (`GameSettings.PhysicsEngineSettings.SpacePolicy`, comme `PhysicsSystemComponent.ResolveSpacePolicy`), puis axe de rendu d = `DeriveRenderPosition(Up)` - `DeriveRenderPosition(0)` normalisé : +Z donne Z, +Y donne Y, tout autre cas ou nom inconnu donne Y avec un avertissement dans les Logs (`Logs.WriteWarning`, une fois par changement). `WorldViewportPanel.SynchronizeUpAxis` : appelée par `SynchronizeRenderViewWorld` (chaque image) et à la création de la vue avant la caméra ; la politique n'est résolue de nouveau que si le monde ou le nom de sa politique change (comparaison de référence et de chaîne, aucune allocation par image) ; un monde substitué (aperçu) garde Y (hors périmètre : les aperçus). `EditorViewportCameraController.UpAxis` (Y par défaut) : `CreateNavigationState()` (utilisé par `Update`) et `ApplyTo` (écrit `orbit.UpAxis` avant les autres valeurs) reçoivent le même axe. Grille : `GridComponent.BuildLines(ViewportUpAxis)` construit les 404 sommets ; Y = lignes d'avant (XZ à Y = 0), Z = mêmes lignes avec Y et Z échangés (XY à Z = 0) ; `DrawForView(gd, frame, upAxis)` choisit entre deux tableaux construits une fois au chargement ; la vue 2D et le gizmo ne changent pas. Choix là où le plan se taisait : l'axe n'est pas dans `EditorViewportCameraState` (sauvegarde du Play et de l'aperçu), il se déduit du monde ; un changement de `space_policy` dans le monde ouvert est repris à l'image suivante. Tests `CasaEngine.Tests/Editor/ViewportUpAxisTests.cs` : 17 verts (résolution pour les 4 politiques, nom vide avec politique de projet Y et Z, nom nommé prioritaire, nom inconnu, rendu sans axe haut, aucune politique ; grille Y à Y = 0 avec les lignes d'avant, grille Z à Z = 0, Z = Y avec Y et Z échangés ; contrôleur Y par défaut, état et orbite de même axe et même direction pour Y et Z, `ApplyTo`, avant à +Y pour Z au yaw et pitch nuls). Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés (461 sur la solution éditeur, comme avant). `dotnet test` complet : 9412 verts sur 9412. Launcher (8 s, code de sortie 0, stderr vide) : `WalkMeshSample` (960x540) et `RPGDemo` (1024x768). Reste à voir par l'auteur dans l'éditeur (non lancé) : un monde `identity_3d_z_up` ouvert debout, grille horizontale, orbite et vol dans le bon sens ; un monde Y haut inchangé.

## Phase 3 — Clôture

### 🧪 T3.1 — ADR, documentation, vérification

- Objectif : P8, docs, vérification indépendante.
- Fichiers : `docs/decisions/0169-…md`, `docs/decisions/0170-…md`, `docs/decisions/README.md`, `docs/editor/` (page de la World Viewport ou nouvelle page indexée dans `docs/README.md`), ce plan, `ai-agent/README.md`.
- Étapes :
  1. ADR-0169 et ADR-0170 `Proposed`, liées à ADR-0018, ADR-0089, ADR-0129 et ADR-0165.
  2. Documentation courte : bouton, marque, case, axe haut, limites.
  3. Contrôle de nommage sur les lignes ajoutées de chaque commit.
  4. Vérificateur neuf sur la branche entière.
- Validation : validation globale ; verdict du vérificateur.
- Commit : `docs(adr): record hidden entities and the world up axis in the editor viewport`
- Note de validation (2026-12-01) : ADR-0169 « The editor viewport draws hidden entities without changing them » (surcharges `World.Draw` et `Entity.Draw`, réglage de la vue, marque, bouton et préférence, case « Visible in game », opérations qui gardent `is_visible`) et ADR-0170 « The editor viewport follows the up axis of the world's space policy » (`ViewportUpAxis`, base Z, résolveur de rendu, grille), `Proposed`, liées à ADR-0018, ADR-0089, ADR-0091, ADR-0129, ADR-0130 et ADR-0165 ; ajoutées à `docs/decisions/README.md`. Documentation : nouvelle page `docs/editor/world-viewport-hidden-entities-and-up-axis.md` (bouton, marque, case, axe haut, limites), indexée dans `docs/README.md`, avec un renvoi dans `viewport-camera-controls.md` et le bloc `viewport` ajouté à `editor-preferences.md`. Contrôle de nommage (motif large du dépôt parent, insensible à la casse) sur les lignes ajoutées et le message de chacun des 6 commits depuis `9c9c5a76`, puis sur les fichiers de cette tâche : aucun résultat. Builds des deux solutions : 0 erreur (incrémental, aucun code touché par cette tâche). `dotnet test` complet : 9412 verts sur 9412. Hors tâche, constaté : `WorldViewportPanel.cs` a gagné un BOM UTF-8 en tête dans le commit de T1.2 (sans effet, non corrigé). Étape 4 : vérificateur neuf sur la branche entière, REFUTED sur F1 (P2 : cette note recopiait en clair le motif du contrôle de nommage) ; corrigé en réécrivant ce commit, non poussé. Avis du même passage : A1 (P3, le pool de picking ne suivait pas un changement de la case « Visible in game ») corrigé par `EditorViewportGizmoController.RefreshPickingPool` appelé depuis `GameEditor` ; A2 (P4, deux lignes collées et BOM ajouté dans `WorldViewportPanel.cs`) corrigé ; A3 (P4, la case apparaît aussi dans l'éditeur d'asset d'entité) laissé, sans défaut. Correctif : build de `CasaEngine.Editor.MonoGame.sln` 0 erreur, tests 9412 sur 9412 ; pas de test ajouté pour A1, le contrôleur de gizmo demandant un périphérique graphique (le filtre du pool est déjà couvert par `HiddenEntitiesViewTests`). Reste à voir par l'auteur dans l'éditeur (non lancé) : voir la validation globale.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | **Tranché par l'auteur le 2026-12-01 (« Oui, lance en AUTO ») : base `chantier/walk-mesh` (`9c9c5a76`).** Texte d'origine : Base de la branche. **Proposition : `chantier/walk-mesh` (`9c9c5a76`)**, seule base où `identity_3d_z_up`, `Projects/WalkMeshSample` et ADR-0164 à 0168 existent ; le chantier se fusionnera après le walk mesh. Si l'auteur choisit `main` (`26254030`) : la phase 1 reste telle quelle ; la phase 2 n'a plus de politique Z-haut de rendu à suivre (P7 donnerait Y partout) et sort du périmètre ; T2.1 et T2.2 passent en ⚠️ Blocked, l'ADR-0170 n'est pas écrite, T3.1 ne cite ni ADR-0165 ni `WalkMeshSample`, et l'ADR de la phase 1 prend le numéro libre de `main`. T0.1 vérifie la base et applique la variante. | T0.1 |
| O2 | **Tranché** : P1 à P8 validés avec le plan par l'auteur le 2026-12-01. | toutes |

> Relectures (2026-12-01) : trois plan-verifiers neufs. Première passe REVISE (porteur de l'axe, `TopDownElevation`, gizmo, variantes de base) : corrigé. Deuxième passe REVISE (demi-tour de l'orbite, réglage hors de `RenderFrame`) : corrigé. Passe de clôture REVISE (les aperçus sont aussi des `WorldViewportPanel`) : corrigé par `AllowsHiddenEntities` (P1, T1.2), sans nouvelle relecture, la passe de clôture ne relançant pas la boucle. Les calculs de base de P6 et la règle de P7 ont été confirmés par les deux dernières passes.

## Hors périmètre

- Changer les données d'un monde, ou la façon dont un jeu cache ses entités au départ.
- Une teinte ou une transparence par entité dans les renderers.
- Les overlays de lumière et de particules, l'ombre, le ciel procédural, l'IBL et l'atmosphère dans un monde Z-haut (ils utilisent `Vector3.Up` pour leur propre construction ; effet non mesuré).
- Les aperçus d'asset (matériau, animation, cutscene) : ils gardent Y haut.
- Le pilotage à distance de l'éditeur (`casa-editor`) : aucune commande nouvelle.
- Un « cadrer tout le monde » : le cadrage de la sélection (F, double-clic) existe déjà.
