# Design

## Context

Un composant a au plus un chemin vers le monde : son `Parent`, sinon la racine de l'entité parente (`Owner.Parent.RootComponent`). Le code applique les deux. Le moteur utilise des vecteurs lignes : `monde = local * parent`.

Il existe deux matrices monde, `WorldMatrixWithScale` (dessin) et `WorldMatrixNoScale` (création des corps, audio). Elles placent un enfant à deux endroits différents sous un parent mis à l'échelle. `Position` a déjà deux branches : sous interpolation de rendu, elle lit la translation de la matrice **sans** échelle ; sinon, elle additionne.

## Goals / Non-Goals

**Goals**

- Une seule règle de composition, la même pour les matrices et les propriétés.
- Écrire une pose monde puis la relire rend la même valeur.
- Aucun changement, au bit près, pour un composant sans parent.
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

Sans parent, lecture et écriture directes de `LocalPosition` : même coût et mêmes bits qu'aujourd'hui. Avec parent, la lecture est la translation de la matrice monde, et l'écriture passe par l'inverse de la matrice du parent. La matrice retenue est le point ouvert P1 ; la branche d'interpolation prend la même.

Aucune allocation : tout reste en types valeur.

### 4. Scale

Reste le produit des échelles. Sous un parent tourné à échelle non uniforme, aucune échelle à trois axes n'est exacte ; c'est documenté.

### 5. Corps dynamique

`corps = localComposant * localParent * auDessus`, donc `localParent = Inverse(localComposant) * corps * Inverse(auDessus)`, où `auDessus` est la matrice monde sans échelle du parent spatial de `Parent`. Les matrices sans échelle sont les bonnes ici, car le corps est créé avec `WorldMatrixNoScale` (`PhysicsBaseComponent.cs:239`), quelle que soit la réponse à P1. L'échelle locale du parent n'est pas modifiée.

Quand `auDessus` et `localComposant` sont l'identité, l'écriture actuelle est conservée : les entités de premier niveau ne perdent aucune précision. Le facteur `localComposant` est le point ouvert P2.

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

`AnimatedSpriteComponent` 522, `StaticSpriteComponent` 352 et 627, `TileMapComponent` 428, `VideoSpriteComponent` 451, `TileMapSurfaceComponent` 318, aperçus de sprite et de texture de l'éditeur, gizmo.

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

- [Un jeu externe compense à la main] → tâche 3.3, en lecture seule, avant la fusion ; la correction se fait dans le jeu.
- [Un lecteur oublié] → la liste ci-dessus vient des références sémantiques ; la tâche 1.1 la rejoue sur le `main` du jour et la complète.
- [Coût : une matrice au lieu d'une addition] → seulement avec un parent ; test sans allocation, et le chemin sans parent est inchangé.
- [Écart d'arrondi sur une valeur relue] → tests en tolérance avec parent, à l'égalité stricte sans parent.
- [Mondes déjà enregistrés avec une compensation ou un quaternion non unitaire] → non réparés ; signalé dans l'ADR.
- [Trois commits successifs sur la même classe] → le dépôt reste buildable et testé à chacun, mais la fusion se fait d'un bloc.

## Migration Plan

Fusion en une fois, après les tâches 3.1 à 3.3. Retour arrière : annuler les commits des groupes 1 et 2 ensemble. Aucune donnée n'est convertie.

## Open Questions

- **P1. Quelle matrice pour `Position` : avec ou sans échelle ?** Les deux diffèrent sous un parent mis à l'échelle. Proposé : **avec** échelle, c'est là que l'objet est dessiné, donc là que le gizmo et la lumière doivent être. En contrepartie, l'audio et les corps physiques, qui lisent la matrice sans échelle, restent à un autre endroit sous un tel parent, comme aujourd'hui. Avec cette réponse, écrire `Position` sous un parent d'échelle nulle n'a pas de solution ; proposé : laisser la position locale inchangée. À trancher avant la tâche 1.3.
- **P2. Corps dynamique décalé de son parent.** Aujourd'hui, un corps dont le composant a un décalage local déplace la racine de ce décalage dès la première mise à jour, même pour une entité de premier niveau. La formule complète le corrige aussi. Les données lues (RPGDemo : `character_link`, `character_octopus`, `weapon_rock`) ont un décalage nul. Proposé : corriger les deux ensemble. Sinon, garder l'ancien résultat pour les entités de premier niveau. À trancher avant la tâche 2.1.
- **P3. Dossiers des jeux externes.** À demander à l'auteur au moment de la tâche 3.3.
