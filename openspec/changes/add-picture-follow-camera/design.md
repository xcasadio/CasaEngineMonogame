# Design

## Context

Les faits lus sont dans `proposal.md`. Comparaison avec les moteurs modernes, sur leur documentation officielle :

| Besoin | Unity, Cinemachine 3.1 | Unreal | Godot |
|---|---|---|---|
| Suivre une entité | [Position Composer](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachinePositionComposer.html) : garde la cible à un point de l'écran, en bougeant la caméra | [Spring Arm](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-spring-arm-components-in-unreal-engine) : la caméra est au bout d'un bras attaché à l'acteur | [Camera2D](https://docs.godotengine.org/en/stable/classes/class_camera2d.html) : l'écran défile avec son nœud, enfant de l'entité |
| Décaler la cible | `Target Offset`, dans le repère de la cible | [`target_offset`](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/SpringArmComponent?application_version=5.5), dans le repère du monde | `offset` de [Camera2D](https://docs.godotengine.org/en/stable/classes/class_camera2d.html), à l'écran |
| Rester dans le décor | [Confiner 2D](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineConfiner2D.html) : les bords de l'écran restent dans une forme ; la caméra doit la regarder de face | pas trouvé dans les pages lues | `limit_left`, `limit_top`, `limit_right`, `limit_bottom`, en pixels |
| Décaler l'image sans bouger la caméra | [`Camera.lensShift`](https://docs.unity3d.com/ScriptReference/Camera-lensShift.html) | `get_horizontal_projection_offset` de [CineCamera](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/CineCameraComponent?application_version=5.5) | `frustum_offset` de [Camera3D](https://docs.godotengine.org/en/stable/classes/class_camera3d.html) |
| Changer de cible ou de caméra | [Cinemachine Brain](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineBrain.html) : coupe ou fondu, en secondes | [`set_view_target_with_blend`](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/PlayerController?application_version=5.5) : durée et courbe | pas trouvé dans les pages lues |
| Rendu entre deux pas | réglage `Update Method` du Brain | sous-pas de l'amortissement du bras | [la caméra suit la cible interpolée](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/advanced_physics_interpolation.html), à chaque image |
| Voir dans l'éditeur | repères dans la vue de jeu | non cherché | `editor_draw_limits` dessine les limites |

Les trois moteurs ont les deux moitiés : suivre une entité dans des bords, et décaler l'image. Aucune page lue ne les réunit en un seul composant. Le composant proposé les réunit, avec leurs mots : cible, décalage de la cible, bords, transition en secondes.

## Goals / Non-Goals

**Goals :** un suivi sans code de jeu, réglable dans l'inspecteur ; la même image à un instant donné, quelles que soient la cadence et la taille de la fenêtre ; aucune allocation ; rien d'écrit dans les données de la caméra.

**Non-Goals :** voir « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Un composant à part (ADR-0609 D1)

`PictureFollowCameraComponent`, nommé « Follow Camera (picture) » dans l'éditeur.

*Rejeté :* étendre `Follow2dCameraComponent`. Seul le nom de la cible serait commun. L'un déplace la caméra, l'autre décale l'image ; les bords de l'un sont des unités du monde, ceux de l'autre appartiennent à l'image ; l'un accepte une caméra 2D, l'autre demande une caméra perspective. Un mode changerait le sens de chaque réglage.

### 2. Un décalage ajouté, jamais écrit (ADR-0609 D2)

La caméra lit le décalage de son composant et l'ajoute à `PictureOffset` dans sa projection, comme elle ajoute déjà les secousses à sa vue. `PictureOffset` garde la valeur de l'auteur : il dit où la cible se place, (0, 0) étant le milieu. Une sauvegarde pendant l'aperçu n'écrit donc rien de calculé, et retirer le composant rend l'image d'origine.

Le décalage est une fonction de la vue de la caméra et de la position de la cible. Il est relu à chaque lecture de la projection, et la matrice n'est refaite que s'il a changé, comme la vue suit déjà la transformation. Il ne dépend donc pas de l'ordre de mise à jour des entités.

*Rejeté :* écrire `PictureOffset` à chaque mise à jour. Une sauvegarde de l'éditeur écrirait la valeur calculée, et l'image serait en retard d'une mise à jour quand la cible passe après la caméra.

### 3. Les réglages (ADR-0609 D3)

```json
{
  "name": "PictureFollowCameraComponent",
  "type": "PictureFollowCameraComponent",
  "target_entity_name": "hero",
  "target_offset": { "x": 0.0, "y": 1.0, "z": 0.0 },
  "has_bounds": true,
  "bounds_min": { "x": -1.25, "y": -0.9 },
  "bounds_max": { "x": 1.25, "y": 0.8 }
}
```

- `target_entity_name` nomme une entité du monde, comme pour `Follow2dCameraComponent`. Un nom que personne ne porte est signalé une fois ; l'image reste à `PictureOffset`.
- `target_offset` est en unités du monde et dans ses axes. Une cible qui tourne ne fait pas tourner son décalage.
- `bounds_min` et `bounds_max` sont le coin haut gauche et le coin bas droit du décor, mesurés depuis l'axe de la caméra, en **hauteurs d'image**, y vers le bas. Un décor de deux écrans de haut va de −1 à 1.
- Un bord non fini, ou un maximum qui n'est pas au-dessus du minimum, est une erreur de chargement qui nomme l'entité et la clé.

*Pourquoi la hauteur d'image.* Le champ de vision vertical est fixe (ADR-0095) : un même point du décor garde la même mesure dans toutes les fenêtres. Des fractions de largeur changeraient avec la forme de la fenêtre, des pixels avec sa taille.

*Rejeté :* prendre les bords d'une entité du décor. La caméra peut regarder un décor de biais et fait de plusieurs plans ; Cinemachine ne le permet lui-même que de face.

### 4. Le calcul (ADR-0609 D4)

1. Le point suivi est la position de la cible plus `target_offset`, vu par la caméra sans ses secousses.
2. Sa place, en hauteurs d'image depuis l'axe, donne le milieu de la fenêtre, corrigé de `PictureOffset`.
3. Ce milieu reste à une demi-fenêtre au moins de chaque bord. La demi-fenêtre vaut 0,5 en hauteur et la moitié du rapport largeur sur hauteur en largeur, divisées par `PictureScale`.
4. Sur un axe où la fenêtre est plus grande que le décor, le décor est centré.

Un point derrière la caméra, ou une cible détruite, laisse le dernier décalage en place.

### 5. Changer de cible en jeu (ADR-0609 D5)

- `Target`, `TargetOffset` et les bords se changent à tout moment ; l'image prend la nouvelle valeur aussitôt.
- `Follow(target, targetOffset, seconds, curve)` passe de l'image montrée à celle de la nouvelle cible, en secondes du monde, avec `Linear` ou `Ease`. L'arrivée est relue à chaque image : une cible qui marche ne fait pas de saut à la fin. Un nouvel appel repart de l'image montrée.
- `IsBlending` et `CurrentOffset` se lisent. Un jeu qui défile lui-même désactive le composant et écrit `PictureOffset` depuis `CurrentOffset`, sans saut.

Les courbes sont celles de `CameraShotBlend`. `Damp` n'a pas de durée et est refusée.

### 6. Les cutscenes (ADR-0609 D6)

Une piste qui joue, ou un plan vivant, sur la même caméra **prend l'image** : le décalage du suivi vaut 0, et le plan est cadré comme son auteur l'a vu. À la fin, le suivi reprend aussitôt. Une transition en cours finit son temps pendant la cutscene. Pour un retour doux, le jeu appelle `Follow` avec une durée.

La caméra lit l'état de sa piste ; le directeur lui dit quand un plan commence et finit. La prise dure jusqu'au dernier intervalle dessiné de la piste (ADR-0370).

La pose finale d'une piste ou d'un plan reste sur la caméra, comme aujourd'hui : le jeu qui veut sa pose de départ la remet.

*Rejeté :* garder le suivi pendant la cutscene. Un plan qui cadre un visage serait déplacé par la place du héros.

### 7. Le rendu (ADR-0609 D7)

Dans une portée de rendu, la cible et la caméra donnent leur place dessinée. Le décalage est calculé avec elles : le héros et le décor bougent ensemble, sans tremblement, et il n'y a pas d'état à interpoler. Hors de la portée, la logique lit la valeur de la logique.

Le masque de visibilité, la désignation à la souris et l'interface attachée au monde passent par la projection, et suivent donc l'image.

### 8. L'éditeur (ADR-0609 D8)

- L'inspecteur montre les réglages, avec annulation et enregistrement.
- L'aperçu dans le coin et la vue pilotée montrent le suivi sur la place de départ de la cible.
- Caméra sélectionnée, le rectangle des bords est dessiné à la profondeur de la cible, avec le cadre de la caméra.

## Risks / Trade-offs

- **Coût.** Chaque lecture de la projection lit la position de la cible. Mesurer, et ne pas allouer. La recherche par nom se fait au plus une fois par mise à jour tant que la cible manque.
- **Un champ de vision changé** change ce que vaut une hauteur d'image, donc les bords. Limite documentée.
- **`EditorCameraFrustum`** refait la projection d'une caméra sans fond : il doit lire le décalage total.
- **Clone.** Une copie garde le nom de la cible, pas l'entité déjà trouvée, pour ne pas suivre celle de l'original.

## Migration Plan

Additif. Un moteur plus ancien signale le composant inconnu et garde la caméra fixe.

## Open Questions

Cinq choix attendent l'auteur, chacun avec la valeur retenue ici :

1. Un composant à part, et non une extension du suivi 2D (décision 1).
2. Une cutscene prend toute l'image (décision 6).
3. La transition en secondes fait partie de ce change (décision 5).
4. Un décor plus petit que la fenêtre est centré (décision 4).
5. Les bords sont en hauteurs d'image (décision 3).
