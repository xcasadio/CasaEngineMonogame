# Design

## Context

Un composant a au plus un chemin vers le monde : son `Parent`, sinon la racine de l'entité parente (`Owner.Parent.RootComponent`). Le code applique les deux. Le moteur utilise des vecteurs lignes : `monde = local * parent`.

Il existe deux matrices monde, `WorldMatrixWithScale` (dessin) et `WorldMatrixNoScale` (création des corps, audio). Elles placent un enfant à deux endroits différents sous un parent mis à l'échelle. `Position` a déjà deux branches : sous interpolation de rendu, elle lit la translation de la matrice **sans** échelle ; sinon, elle additionne.

## Goals / Non-Goals

**Goals**

- Une seule règle de composition, la même pour les matrices et les propriétés.
- Écrire une pose monde puis la relire rend la même valeur.
- Aucun changement, au bit près, de la pose d'un composant sans parent. Les corps de collision d'un sprite statique racine tourné font exception : ils suivent le dessin (décision de l'auteur du 2026-12-24).
- Chaque lecteur touché est nommé et vérifié.

**Non-Goals**

- Mode de compatibilité (décision de l'auteur du 2026-12-23).
- Cache de matrices monde ou nouvelle hiérarchie de transforms.

## Decisions

### 1. Un seul parent spatial

Une propriété interne rend le parent spatial : `Parent ?? Owner?.Parent?.RootComponent`. Les six membres de `SceneComponent`, `RenderProjectionComponent` et `ScreenTexelGrid` la lisent, au lieu de réécrire la règle. `VisualEffectRuntime.cs:694` suit déjà cette règle et n'est pas modifié.

La racine d'une entité, lue par ses composants enfants, remonte elle-même à l'entité parente : le parent reste appliqué, une fois.

Les deux copies changent **dans le même commit** que `SceneComponent`, sinon la projection et la grille de texels se décalent du dessin.

### 2. Orientation

Lecture : `parent.Orientation * LocalOrientation`, l'ordre de quaternions qui correspond à `local * parent`. Écriture : `Inverse(parent.Orientation) * value`. Sans parent, la valeur locale passe telle quelle. La branche d'interpolation, déjà en matrices, donne le même résultat.

### 3. Position

Sans parent, lecture et écriture directes de `LocalPosition` : même coût et mêmes bits qu'aujourd'hui. Avec parent, la lecture est la translation de `WorldMatrixWithScale`, et l'écriture passe par l'inverse de la matrice avec échelle du parent (décision de l'auteur du 2026-12-23) : la position est là où l'objet est dessiné. La branche d'interpolation, qui lit aujourd'hui la matrice sans échelle, prend la même. Sous un parent d'échelle nulle, la matrice n'a pas d'inverse : l'écriture laisse la position locale inchangée.

**Corps physiques** (réponse de l'auteur du 2026-12-24) : tous les corps d'un composant qui a un parent spatial sont placés à sa `Position`, là où il est dessiné, avec la rotation de `WorldMatrixNoScale` ; seuls les corps d'un `AnimatedSpriteComponent` non racine n'ont aucune rotation (paragraphe suivant). La taille des corps reste celle réglée sur chacun : l'échelle du parent n'y entre pas. Cela concerne les corps de `PhysicsBaseComponent` (création et resynchronisation) et ceux d'un `AnimatedSpriteComponent`, qui lisaient la matrice sans échelle. Sans parent spatial, la matrice est inchangée au bit près.

**Sprite animé non racine** (accepté par l'auteur le 2026-12-24 : placer ses collisions là où il est dessiné, sans casser la projection de rendu). Jusque-là ses corps étaient toujours sur la racine. Ils sont désormais à sa `Position`, sans aucune rotation, parce que son image ne tourne pas avec le composant ; le déplacement d'une `RenderProjectionComponent` de même espace (arrondi au pixel) est retiré. Sous une projection qui change d'espace, ils restent sur la racine : choix d'agent, pas une décision de l'auteur, parce qu'un décalage placé sous la projection est en axes de rendu. Sprite racine et taille des corps inchangés : l'échelle propre du sprite ne multiplie ni la taille ni le décalage de ses volumes.

Les corps d'un `StaticSpriteComponent` suivent la matrice avec laquelle le sprite est dessiné : le centre de chaque volume passe par `WorldMatrixWithScale`, et le corps prend `Orientation`, sans échelle. Cela vaut sous un parent spatial (relecture du 2026-12-24, B1) et sans parent (décision de l'auteur du 2026-12-24). Un sprite non tourné garde ses places. La surcharge publique de `SpriteCollisionHelper`, le long des axes du monde, reste telle quelle et n'a plus d'appelant dans le moteur.

Les collisions qui lisent `Position` suivent sans changement dans leur code :

- `SolidRegistry` et `GroundRegionSystem` ;
- `CharacterControllerComponent` et `CharacterMotionSystem`, qui coïncident ainsi avec le corps de leur `CollisionComponent`.

Le son (`AudioScenePose`) garde la matrice sans échelle : sous un parent mis à l'échelle, il est entendu ailleurs que l'objet dessiné, comme aujourd'hui.

**Position de caméra.** La vue des caméras reste l'inverse de `WorldMatrixNoScale`. La position donnée aux shaders, au tri des lumières et au choix des sondes est donc l'œil de cette matrice, et non `Position`, qui s'en écarte sous un parent mis à l'échelle.

**Décalage du monde.** `World.ApplyEntityShift` écrit `Position += offset`, et non `LocalPosition` : une entité enfant décalée sans son parent suit le même vecteur monde que ses corps.

Aucune allocation : tout reste en types valeur.

### 4. Scale

Remplacée le 2026-12-24 par décision de l'auteur, mot pour mot : « oui, la regle FF9 remplace celle du plan 3 mais ameliore les limites ». Le produit des échelles est abandonné.

`Scale` monde = échelle locale x étirement réel du repère parent le long des axes de l'enfant, soit la taille dessinée. L'écriture divise par le même étirement, donc relit la valeur demandée. La règle de longueur est celle de l'ADR-0407 du moteur FF9 (`25232b517`) ; rien d'autre de cette branche n'est repris. Limites traitées ici :

- **Signe.** Produit, axe par axe, des signes d'échelle de la chaîne, comme avant ce plan : il ne bascule pas quand un composant tourne et la parité des miroirs est juste. Choix de l'agent orchestrateur du 2026-12-24, prudent et réversible, signalé à l'auteur ; ce n'est pas une décision de l'auteur. Limite : à 90° sous un miroir d'un seul axe, l'axe marqué négatif n'est pas celui qui paraît retourné. Un signe tiré du sens de l'axe dessiné a été essayé puis retiré : il basculait quand l'enfant tournait. L'ADR-0407 perd le signe d'un parent en miroir.
- **Coût.** Sans parent, `LocalScale`. Parents d'échelle uniforme, positive ou négative, ou rien de tourné sous le composant du haut : produit des échelles. Sinon les trois axes suivent les matrices locales en cache.
- **Axe écrasé.** Étirement nul, ou sous 1e-6 fois le plus grand des trois : l'écriture le laisse tel quel. Jamais de NaN ni d'infini.

Le refus d'écriture de `Position` (déterminant sous 1e-12) n'est pas changé : voir les points ouverts de `tasks.md`.

### 5. Corps dynamique

Le corps donne la rotation du composant et la position où il est dessiné (décision 3). L'écriture retour va en trois temps : l'orientation monde du parent est posée pour que le composant prenne la rotation du corps ; l'écart entre la position du corps et `Position` du composant est mesuré ; cet écart est ajouté à `Parent.Position`. La cible est la pose absolue du corps : un corps au repos ne dérive pas. L'échelle locale du parent n'est pas modifiée.

Quand le composant n'a pas de décalage local et que son parent n'a pas de parent spatial, l'écriture directe actuelle est conservée : les entités de premier niveau ne perdent aucune précision. Le décalage local s'applique aussi à une entité sans parent (décision de l'auteur du 2026-12-23) : aujourd'hui, un corps décalé déplace la racine de ce décalage dès la première mise à jour.

Conséquence de la décision de l'auteur : déplacer l'entité parente ne déplace pas un enfant dont le corps est dynamique, puisque la simulation fixe sa pose monde.

### 6. Deux ADR

- « World pose follows the matrices » : décisions 1 à 4 ; remplace l'O33 de l'ADR-0064 et ses lignes sur `Position` et `Orientation` ; acte l'absence de mode de compatibilité.
- « A dynamic body of a child entity is driven in world coordinates » : décision 5.

Statut `Proposed`, numéros pris au moment de l'écriture (le dernier est 0390, d'autres branches peuvent en prendre).

## Lecteurs touchés

Relevé par références sémantiques (Serena) dans ce dépôt. « Entité enfant » veut dire que la valeur ne change que pour un composant d'une entité enfant, ou sous un composant parent tourné ou mis à l'échelle. Les numéros de ligne valent pour `b903bb613`. Chemins abrégés au nom du fichier.

### `Position` (S02-D2 et D3)

| Groupe | Fichiers et lignes | Ce qui change |
|---|---|---|
| Lumières | `LightComponent` 190, 206 | Place d'une lumière ponctuelle ou d'un spot enfant |
| Sprites, tri et collisions | `AnimatedSpriteComponent` 521-522, 560, 565, 588, 593, 607 ; `StaticSpriteComponent` 220, 226, 308, 312, 352, 390, 627 ; `VideoSpriteComponent` 450-451 | Clé de tri, volumes de collision |
| Tile maps | `TileMapComponent` 427-428 ; `TileMapSurfaceComponent` 318-320 | Tuiles visibles, surface |
| Personnage | `CharacterControllerComponent` 605-606, 634-635, 985, 988, 1078-1079, 1121, 1125, 1174, 1223-1224, 1661, 1679, 1709, 1751 ; `CharacterControllerComponent.WalkMesh` 98, 145, 158, 254, 262, 272, 351, 363, 388-390, 428, 458-459, 471-472, 504, 513 ; `CharacterMotionSystem` 137, 664, 670 ; `CharacterControllerMoveToDriverComponent` 139 ; `CharacterControllerNavigationDriverComponent` 140, 268 ; `CharacterControllerRagdollBridgeComponent` 125 | Lecture et écriture de la pose d'un personnage enfant |
| Sols et solides | `GroundRegionSystem` 206 ; `SolidRegistry` 95, 237, 256, 327 | Place du solide |
| Navigation et steering | `NavigationAgentComponent` 90 ; `SteeringAgentComponent` 402, 525 ; `SteeringObstacleComponent` 33 ; `UniformGridSteeringNeighborhoodService` 128 ; `UniformGridSteeringSpatialIndex` 183 | Place de l'agent et des obstacles |
| Cinématiques | `CutsceneActionCoroutineFactory` 733, 740, 771, 785, 2457, 2545, 2547, 2609, 2707 | MoveTo, MoveBy, FaceEntity, RestoreTransform |
| Caméra et vue | `RenderFrameFactory` 20, 33, 60 ; `RenderPipeline` 505 ; `ReflectionProbeResolver` 17 ; `DebugOverlay` 89 | Position de caméra passée aux shaders, jusqu'ici différente de la matrice de vue |
| Éditeur | `EditorParticleSystemComponentService` 17 ; `Animation2dAssetInspectorPanel` 566, 1369 ; `CutsceneAssetInspectorPanel` 2037 ; `MaterialPreviewViewport` 145-147 ; `ModelPreviewViewport` 214-215 ; `SpritePreviewViewport` 227-228 ; `WorldViewportPanel` 1830, 1929 ; `CutscenePreviewSession` 869 ; `TransformGizmoComponent` 95, 196, 213-225 ; `EditorSpritePreviewComponent` 80-84 ; `EditorTexturePreviewComponent` 90, 101-102 ; `EditorViewportGizmoController` 335, 612, 672-706 ; `GizmoTransformableAdapter` 18-31 ; `EditorLightOverlayCollector` 147 ; `GizmoTool/Gizmo.cs` 1446-1466 | Gizmo, annulation, repères, cadrage |

### `Orientation`, `Forward`, `Up` (S02-D1 et D3)

| Groupe | Fichiers et lignes | Ce qui change |
|---|---|---|
| Lumières | `LightComponent.Direction` 66 | Direction d'une lumière directionnelle ou d'un spot enfant |
| Personnage | `CharacterControllerRootMotionBridgeComponent` 92-93 ; `CharacterControllerComponent` 606, 635 ; `CharacterControllerComponent.WalkMesh` 465 ; `CharacterControllerRagdollBridgeComponent` 126 | Déplacement racine, ragdoll |
| Cinématiques | `CutsceneActionCoroutineFactory` 699, 703, 778, 790, 2454, 2610 | FaceEntity, MoveBy, RestoreTransform |
| Sprites | `StaticSpriteComponent` 352, 627 | Corps de collision |
| Éditeur | gizmo et ses instantanés d'annulation (mêmes lignes que `Position`), `EditorPropertyRules` | Rotation au gizmo, annulation |

### `Scale` (S02-D3)

Depuis la nouvelle décision 4, les lecteurs de `Scale` monde reçoivent la taille dessinée :

- `AnimatedSpriteComponent` et `VideoSpriteComponent`, au dessin ;
- `TileMapComponent`, chemin aligné sur les axes, et `TileMapSurfaceComponent`, cadrage de la surface ;
- le gizmo (`TransformGizmoComponent`) et ses instantanés d'annulation (`EditorViewportGizmoController`) ;
- l'aperçu de sprite de l'éditeur (`SpritePreviewViewport`), sur un composant sans parent.

`StaticSpriteComponent` ne lit plus `Scale` monde : il dessine et place ses volumes par la matrice. La taille des corps physiques (`LocalScale`) et le son (matrice sans échelle) ne la lisent pas.

### Matrices monde (S02-D3 seulement)

Ne changent que pour un composant qui a un `Parent`, dans une entité enfant.

| Groupe | Fichiers et lignes |
|---|---|
| Modèles | `StaticModelSubMeshComponent` 94, 123 ; `SkinnedMeshComponent` 725, 731, 752, 1151, 1234 |
| Sprites, vidéo, tile maps | `StaticSpriteComponent` 363, 367, 387, 624 ; `AnimatedSpriteComponent` 919, 998, 1008 ; `VideoSpriteComponent` 474 ; `TileMapComponent` 385, 389, 421, 1298-1299, 1362-1363 |
| Particules et effets | `ParticleSystemComponent` 181, 214, 228, 241, 259, 278, 315, 319, 350, 454 ; `VisualEffectRuntime` 1894, 1938, 1978, 1991 ; `LensFlareRendererComponent` 241, 441 ; `ScreenEffectComponent` 247 |
| Physique | `PhysicsBaseComponent` 151, 239, 454 ; `SteeringPhysicsBridgeComponent` 133 |
| Caméras | `Camera2dComponent` 91, 96 ; `PerspectiveCameraComponent` 164, 169 ; `CameraComponent` 35, 192 ; `CameraTrackComponent` 166 ; `Follow2dCameraComponent` 85 ; `CameraShotRuntime` 278 |
| Audio, gameplay | `AudioScenePose` 28, 40, 47 ; `PlayerStartComponent` 33 ; `SteeringWallComponent` 74 ; `SteeringAgentComponent` 417, 762 ; `CutsceneActionCoroutineFactory` 1842, 1851, 1889 |
| Composition et bornes | `SceneComponent` 252, 641, 668, 827, 903-906 ; `RenderProjectionComponent` 81-98 ; `ScreenTexelGrid` 89-122 |
| Éditeur | `AnimationClipPreviewPanel` 406 ; `EditorParticleOverlayCollector` 153 ; `EditorViewportGizmoController` 475 ; `EditorSpritePreviewComponent` 68 ; `EditorJointOverlayCollector` 141 ; `EditorCameraOverlayCollector` 154 ; `EditorTexturePreviewComponent` 81 ; `EditorPropertyRules` 26-29 |

### Scripts des projets

`RPGDemo` : `Character.cs:62`, `EnemyDyingState.cs:16`, `ScriptEnemySpawner.cs:38-39`, `ThrowableWeapon.cs:60` et suivantes. `WalkMeshSample` : script, 243, 273, 325. `SandBoxGame` : 62, 164-166. Tous sur des entités de premier niveau d'après la lecture, sauf l'épée de RPGDemo.

Relevé rejoué le 2026-12-24 avant la tâche 1.1, sur les lignes ajoutées depuis `b903bb613` (recherche textuelle, Serena ne répondait pas). Lecteurs apparus, tous des matrices avec échelle, donc touchés par la seule tâche 1.1 et seulement pour un composant enfant dans une entité enfant : `CameraOccluderSystem` (415, 453), `CameraOcclusionTargetComponent` (106, 124), `ParticleSystemComponent` 322, `VisualEffectRuntime` 1991, `CameraOccluderDemo` 220.

## À vérifier à l'écran

| Projet ou démo | Pourquoi |
|---|---|
| RPGDemo | Épée en entité enfant, ennemis, projectiles à corps dynamique, tri |
| SkinnedAnimationSample, EffectAssetDemo | `SoldierHierarchy`, seule hiérarchie d'entités des données |
| CasaEngine.WalkMeshSample | Contrôleur sur walk mesh |
| SandBoxGame | Lit les matrices monde |
| SpriteCutsceneSample, CutsceneGesturesDemo | Gestes de cinématique, corps dynamique |
| OrientedSpriteSample, PerspectiveCameraSample | Orientation et caméra |
| PixelUiSample, SpriteDrawOrderSample | Grille de texels, tri |
| VideoSpriteSample, VideoCameraTrackSample | Vidéo, piste de caméra |
| EntityShiftDemo, RenderInterpolationDemo | Décalage du monde, interpolation |
| Collision2dBasicDemo, Collision3dBasicDemo | Corps dynamiques de premier niveau |
| TileMap3dDemo, TopDownElevationDemo, AudioDemo | Tuiles, élévation, écoute |

Une scène d'éditeur couvre ce que les exemples ne montrent pas (tâche 3.1). `SampleProject` de l'auteur n'est pas lancé : l'éditeur y réécrit `viewport.editor.json`.

## Risks / Trade-offs

- [Sous un parent mis à l'échelle, son décalé de l'objet dessiné ; corps au bon endroit mais à la taille réglée sur lui] → limites acceptées par l'auteur, documentées.
- [Un jeu externe compense à la main] → tâche 3.3, en lecture seule, avant la fusion ; la correction se fait dans le jeu.
- [Un lecteur oublié] → la liste ci-dessus vient des références sémantiques ; la tâche 1.1 la rejoue sur le `main` du jour et la complète.
- [Coût : une matrice au lieu d'une addition] → seulement avec un parent ; test sans allocation, et le chemin sans parent est inchangé.
- [Écart d'arrondi sur une valeur relue] → tests en tolérance avec parent, à l'égalité stricte sans parent.
- [Mondes déjà enregistrés avec une compensation ou un quaternion non unitaire] → non réparés ; signalé dans l'ADR.
- [Trois commits successifs sur la même classe] → le dépôt reste buildable et testé à chacun, mais la fusion se fait d'un bloc.

## Migration Plan

Fusion en une fois, après les tâches 3.1 à 3.3. Retour arrière : annuler les commits des groupes 1 et 2 ensemble. Aucune donnée n'est convertie.

## Open Questions

P1 (échelle du parent), P2 (corps décalé d'une entité sans parent) et P4 (collisions qui lisent `Position`) ont été tranchées par l'auteur le 2026-12-23 : décisions 3 et 5. P5 (place de tous les corps) a été tranchée le 2026-12-24 : décision 3.

- **P3. Dossiers des jeux externes.** Levée le 2026-12-24 : les jeux ont été lus, voir `tasks.md` 3.3.
