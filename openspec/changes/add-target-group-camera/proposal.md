# Proposal

## Why

Aucune caméra de CasaEngine ne cadre plusieurs entités. `OrbitCameraComponent` a une seule cible et ne bouge pas seule (`OrbitCameraComponent.cs:41-180`). `Follow2dCameraComponent` suit une entité dans le plan XY (`Follow2dCameraComponent.cs:63-108`). Un jeu de combat, un jeu à plusieurs joueurs ou une arène ont besoin d'une caméra qui garde un groupe dans l'image.

Le besoin vient du dépôt dbz-legends-decomp, changement `add-battle-flight`, décision 6. Il est repris ici de façon générique : rien de propre à DRAGON BALL Z LEGENDS n'entre dans le moteur ni dans l'éditeur. L'auteur a accepté le principe le 2026-12-23.

**Règle de l'auteur, appliquée à toutes les décisions :** « il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. » Les durées sont en secondes, jamais en nombre d'images.

## Questions pour l'auteur

1. **Cadrer par la taille à l'écran, sans la formule du besoin ?** La formule est « distance = base + poids × écart horizontal + poids × écart vertical ».
   - **A (recommandé)** : on règle la part de l'image que le groupe occupe, comme dans Cinemachine. Le réglage reste juste si le champ, l'angle ou la forme de l'écran changent. La distance diffère de celle du jeu d'origine : 12 % au plus sur les six cadrages comparés, 17 % en moyenne quadratique et 48 % au pire dans toute l'arène. Les deux combattants restent dans l'image dans les 600 placements calculés. Il faudra assouplir l'exigence « à 1 % près » de `add-battle-flight`.
   - B : ajouter en plus un mode « distance selon les écarts ». Les cadrages seraient exacts. Ce mode n'existe ni dans Unity, ni dans Unreal, ni dans Godot ; seule une extension de Godot a un réglage voisin.
2. **Où mettre l'entrée en douceur ?**
   - **A (recommandé)** : dans ce composant. Il part de la pose d'une autre caméra, figée au départ. C'est petit et cela couvre le besoin.
   - B : une transition générale entre deux caméras d'une vue, comme dans Unity et Unreal. C'est la forme la plus complète, mais elle touche les vues et le rendu. Elle mérite son propre changement et retarderait celui-ci.

Le plan est écrit pour les réponses A. Une réponse B demande de le réviser avant de coder.

## What Changes

- **Nouveau composant `TargetGroupCameraComponent`**, posé sur l'entité d'une caméra 3D, à côté d'un `OrbitCameraComponent`. Il calcule la cible et la distance de l'orbite. L'angle et l'inclinaison restent ceux de l'orbite, réglables en jeu.
- **Liste de cibles** : des entités nommées dans les données, ou ajoutées et retirées par le jeu. Chacune a un rayon.
- **Cadrage par la taille à l'écran** : part de l'image à occuper en largeur et en hauteur, place du groupe dans l'image, distance minimale et maximale, décalage dans le monde.
- **Amortissement en secondes**, séparé pour la cible et la distance, identique à 30, 60 et 144 images par seconde.
- **Entrée en douceur** depuis la pose d'une autre caméra, et transition quand le groupe change.
- **Cas limites définis** : cible détruite ou désactivée, liste vide, une seule cible, pause.
- **Ordre de mise à jour** : la caméra est posée après toutes les entités du monde, pour ne pas avoir une image de retard.
- **Éditeur** : enregistrement, et édition de la liste avec annulation.
- **Démo, documentation et ADR.**

Rien d'incompatible : aucun composant ni format existant ne change.

### Comparaison avec les moteurs modernes

Pages officielles lues le 2026-12-23.

| Fonction | Unity (Cinemachine 3.1) | Unreal | Godot 4 |
|---|---|---|---|
| Groupe de cibles avec rayon | [Target Group](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineTargetGroup.html) : poids, rayon, centre de la boîte | [`UAttachToActorGroupCameraNode`](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/GameplayCameras/UAttachToActorGroupCameraNode) : centre pondéré, sans distance | Non trouvé dans [`Camera3D`](https://docs.godotengine.org/en/stable/classes/class_camera3d.html) |
| Distance selon la taille à l'écran | [Group Framing](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineGroupFraming.html) : « Framing Size », « Dolly Only », « Dolly Range » | Non trouvé dans la [liste des nœuds](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/GameplayCameras) | Non trouvé |
| Place dans l'image | « Center Offset » | [`FCameraFramingZone`](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/GameplayCameras/FCameraFramingZone), pour une cible | Non trouvé |
| Amortissement | « Damping », une seule valeur pour le cadrage | [`USpringArmComponent`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/USpringArmComponent) : retard de la caméra, sous-pas contre les variations de cadence | Non trouvé |
| Transition entre caméras | [Blend](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineBlending.html), durée en secondes ; [« Freeze When Blending Out »](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineCamera.html) | [`FViewTargetTransitionParams`](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/Engine/FViewTargetTransitionParams) : `BlendTime`, `bLockOutgoing` | Non trouvé |
| Distance par poids sur les écarts | Non trouvé | Non trouvé | Non trouvé |

- [Phantom Camera](https://phantom-camera.dev/follow-modes/group) est une extension tierce de Godot. Son mode groupe règle la distance selon le plus grand écart, entre un minimum et un maximum. Ce n'est pas une fonction officielle.
- L'amortissement **séparé** de la cible et de la distance n'a pas été trouvé tel quel. [Position Composer](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachinePositionComposer.html) amortit séparément les trois axes de la caméra, dont la profondeur : c'est l'équivalent le plus proche.

### Hors périmètre

- Changer le champ de vision pour cadrer, et les caméras 2D.
- Un poids par cible, une zone morte, l'évitement des obstacles.
- Suivre un os ou calculer le rayon d'après le modèle.
- Une transition générale entre deux caméras quelconques (question 2).
- Une action de cinématique pour ce composant.
- Les réglages du jeu DBZ : ils appartiennent à `add-battle-flight`.

## Capabilities

### New Capabilities

- `target-group-camera` : cadrage d'un groupe d'entités par une caméra 3D. Couvre la liste de cibles, la distance, l'amortissement, les transitions, les cas limites, les données et l'éditeur.

### Modified Capabilities

Aucune. Les caméras n'ont pas encore de spec dans `openspec/specs/`.

## Documentation Impact

- **Engine:** `docs/engine/camera-behaviour-components.md` (nouvelle section, réglages, limites), ligne de `docs/engine/README.md`, renvoi dans `cameras-and-views.md`.
- **Editor:** `docs/editor/editor-inspector.md` (édition de la liste de cibles) ; `docs/editor/world-viewport-cameras.md` (aperçu d'une caméra de groupe).
- **Architecture:** `docs/architecture/cameras-and-views.md` (responsabilités, ordre de mise à jour, sérialisation).
- **Tutorials:** None. Aucun tutoriel ne traite des caméras de comportement.
- **ADR:** un ADR dans `docs/decisions/`, numéro à prendre au moment de l'écriture, et sa ligne dans l'index.
- **Screenshots:** une capture de la démo dans `docs/images/engine/`, avec sa ligne dans `docs/images/README.md`.
- **Examples:** la nouvelle démo, et l'extrait JSON du guide, vérifié par un test de chargement.
- **Documentation validation:** `bash Tools/check-docs.sh --strict`, puis `doc-verifier` sur la section du guide et sur l'architecture. Ligne S03 de `docs/documentation-coverage.md` à jour.

## Impact

- **Runtime** (`CasaEngine`) : nouveau composant et son calcul ; un point d'entrée interne dans `OrbitCameraComponent` ; une passe dans `World.UpdateBody` et `WorldRuntimeSystems`.
- **Éditeur** (`CasaEngine.EditorServices`, `CasaEngine.Editor`) : écriture du composant et éditeur de sa liste.
- **Tests** : `CasaEngine.Tests/Scene/` et `CasaEngine.Tests/Editor/`.
- **Démo** : `CasaEngine.Demos`.
- **Dépendances** : aucune nouvelle bibliothèque, aucun autre changement OpenSpec requis. `add-battle-flight` (tâche 5.3) attend celui-ci.
