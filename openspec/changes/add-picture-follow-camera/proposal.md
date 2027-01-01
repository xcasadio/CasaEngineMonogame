# Proposal

## Why

Une scène 3D posée sur un grand décor peint a une caméra fixe : si elle bougeait, les personnages glisseraient sur l'image. Quand le décor est plus grand que l'écran, c'est l'image qui défile pour garder le personnage au milieu, sans sortir du décor.

Le moteur sait décaler l'image (`PerspectiveCameraComponent.PictureOffset`), mais rien ne calcule ce décalage. Un jeu doit projeter lui-même le personnage, borner le résultat et l'écrire à chaque image. Ses réglages restent dans son code, hors de l'inspecteur.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`f65e42c5a`)

- `Follow2dCameraComponent` écrit la position X et Y de la caméra, avec une zone morte et un rectangle du monde (`CasaEngine/Framework/Scene/Entities/Components/Follow2dCameraComponent.cs:108-131`). Il n'a pas de décalage de la cible. C'est le seul composant qui suit une entité hors d'une cutscene.
- `PictureOffset` décale la projection, en fractions de la largeur et de la hauteur de la vue, sans bouger le point de vue (`PerspectiveCameraComponent.cs`, `CreateProjection`). Il est enregistré sous `picture_offset`. Aucune horloge de rendu ne l'interpole.
- Le champ de vision est vertical et ne dépend pas de la forme de la fenêtre (ADR-0095).
- Une secousse s'ajoute à la vue, et n'est jamais écrite dans les données de la caméra (ADR-0417).
- Une piste et un plan écrivent la position et l'orientation de la caméra, jamais `PictureOffset` (`CameraTrackComponent.cs:591-604`, `CameraShotRuntime.cs:517-524`). À leur fin, la caméra garde sa dernière pose.
- Dans une portée de rendu, la position d'une entité posée sur une horloge est celle qui est dessinée (ADR-0350).
- Une piste s'arrête à sa dernière clé (`CameraTrackComponent.UpdateTrack`), alors que sa cutscene peut continuer. Le directeur rend les transformations animées à la fin d'une lecture, avant `Ended` (`CutsceneDirector.cs`, `RestoreAnimatedTransforms`).
- Un monde ouvert dans l'éditeur, sans jouer, n'a pas de mise à jour ; seuls les aperçus en ont une.
- L'inspecteur modifie les types `string`, `float`, `bool`, `Vector2`, `Vector3` et les énumérations, pas `Rectangle` (`InspectableProperties.cs`, `IsSupportedType`).
- Aucun change ouvert ne traite le suivi par l'image.

## What Changes

- **Composant `PictureFollowCameraComponent`**, sur l'entité d'une caméra perspective. Il garde une entité au point voulu de l'image en décalant l'image, sans bouger la caméra.
- **Trois réglages dans l'inspecteur** : l'entité suivie, le décalage de la cible dans le monde, et les bords du décor que l'image ne dépasse pas.
- **En jeu** : changer d'entité ou de décalage, tout de suite ou par une transition en secondes.
- **Cutscenes** : une cutscene prend l'image à son premier plan ou à sa première piste, la garde jusqu'à sa fin, puis la rend avec la pose d'avant.
- **Éditeur** : l'aperçu de la caméra montre le suivi, et les bords se dessinent.
- **Démo, documentation et ADR-0609** (`Proposed`).

Aucun changement incompatible : sans ce composant, la projection est identique au bit près.

### Hors périmètre

- Une zone morte et un amortissement. Ils s'ajouteraient sans changer le format ; aucun besoin ne les demande.
- Le suivi sur une ligne, et des bords qui ne sont pas un rectangle.
- Une action de cutscene qui change l'entité suivie : `CameraShot` cadre déjà une entité.
- La caméra 2D, que `Follow2dCameraComponent` sert déjà.
- Un décor à plusieurs couches qui défilent à des vitesses différentes.
- La correction de l'occlusion ambiante sous une image décalée (`Ssao.fx`) : le défaut existe déjà avec `PictureOffset`.

## Capabilities

### New Capabilities

- `picture-follow-camera` : suivi d'une entité par le décalage de l'image, bords, transitions, cutscenes, rendu et éditeur.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : nouveau `PictureFollowCameraComponent.cs` ; `PerspectiveCameraComponent.cs` ajoute ce décalage à la projection ; `CutsceneDirector.cs` et `CameraTrackComponent.cs` disent à la caméra qui la tient, et lui rendent sa pose.
- **Éditeur** : `EditorCameraFrustum.cs` et son dessin, pour le décalage total et les bords. La sauvegarde passe par `[SerializedProperty]`.
- **Tests** : `CasaEngine.Tests/Scene/`, `Cutscenes/` et `Editor/`.
- Aucune nouvelle dépendance. `Follow2dCameraComponent` ne change pas.

## Documentation Impact

- **Engine** : `docs/engine/camera-behaviour-components.md`, `perspective-camera-component.md` (dont le point D20, périmé : l'inspecteur accepte `Vector2`), `cameras-and-views.md`, `cutscenes.md`.
- **Editor** : `docs/editor/world-viewport-cameras.md`.
- **Architecture** : `docs/architecture/cameras-and-views.md`.
- **Tutorials** : aucun ; la page moteur porte l'exemple.
- **ADR** : ADR-0609, `Proposed`, et l'index.
- **Screenshots** : une capture des bords dans la vue de l'éditeur.
- **Examples** : un second monde dans `Projects/PerspectiveCameraSample`.
- **Documentation validation** : `python -I Tools/check_docs.py --strict` ; ligne S03 de `docs/documentation-coverage.md`.
