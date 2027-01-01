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

Le décalage est relu à chaque lecture de la projection, à partir de la vue de la caméra et de la position de la cible ; la matrice n'est refaite que s'il a changé, comme la vue suit déjà la transformation. Il ne dépend donc pas de l'ordre de mise à jour des entités. Lire la projection ne change aucun état : deux lectures ou dix donnent la même image. Les deux seuls états, le dernier point suivi (décision 4) et la transition (décision 5), n'avancent que dans la mise à jour du composant.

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

- `target_entity_name` nomme une entité du monde, comme pour `Follow2dCameraComponent`. Un nom que personne ne porte est signalé une fois.
- `target_offset` est en unités du monde et dans ses axes. Une cible qui tourne ne fait pas tourner son décalage.
- `bounds_min` et `bounds_max` sont le coin haut gauche et le coin bas droit du décor, mesurés depuis l'axe de la caméra, en **hauteurs d'image**, y vers le bas. Un décor de deux écrans de haut va de −1 à 1.
- **Les bords ont des valeurs par défaut valides** : (−2, −0,5) et (2, 0,5), soit une image de haut et quatre de large. Cocher `has_bounds` ne casse donc rien.
- **Un maximum qui n'est pas au-dessus de son minimum n'empêche pas de charger.** Cet axe est centré entre les deux valeurs, comme un décor plus petit que la fenêtre, et un avertissement nomme l'entité et la clé. On peut ainsi changer un bord avant l'autre dans l'inspecteur. Seule une valeur non finie est refusée.

*Pourquoi la hauteur d'image.* Le champ de vision vertical est fixe (ADR-0095) : un même point du décor garde la même mesure dans toutes les fenêtres. Des fractions de largeur changeraient avec la forme de la fenêtre, des pixels avec sa taille.

*Rejeté :* prendre les bords d'une entité du décor. La caméra peut regarder un décor de biais et fait de plusieurs plans ; Cinemachine ne le permet lui-même que de face.

### 4. Le calcul (ADR-0609 D4)

1. Le point suivi est la position de la cible plus `target_offset`, vu par la caméra sans ses secousses.
2. Sa place, en hauteurs d'image depuis l'axe, donne le milieu de la fenêtre, corrigé de `PictureOffset`.
3. Ce milieu reste à une demi-fenêtre au moins de chaque bord. La demi-fenêtre vaut 0,5 en hauteur et la moitié du rapport largeur sur hauteur en largeur, divisées par `PictureScale`.
4. Sur un axe où la fenêtre est plus grande que le décor, le décor est centré.

**Quand le point ne se calcule pas** (cible détruite, introuvable ou derrière la caméra), l'image reste sur le **dernier point suivi**. Le composant garde ce point à un seul moment, sa mise à jour, avec les places de la logique. Il le garde en hauteurs d'image et avant les bords : si la fenêtre change de forme, les bords s'appliquent encore. Si aucun point n'a jamais été suivi, le décalage vaut 0.

**Trouver la cible par son nom.**

- Une cible trouvée par son nom est gardée tant qu'elle porte ce nom, qu'elle est dans le monde et qu'elle n'est pas détruite. Sinon, elle est cherchée de nouveau : une nouvelle entité du même nom est donc suivie, d'un coup.
- En jeu, la recherche se fait dans la mise à jour, une fois au plus. Un monde ouvert dans l'éditeur n'a pas de mise à jour : tant que la cible manque, la recherche s'y fait à la lecture. Un nom tapé, une entité ajoutée ou renommée se voient donc aussitôt, quel que soit l'ordre des entités dans le monde.
- Une cible donnée par le code passe avant le nom, et n'est pas enregistrée. Après une reprise de partie, le jeu la redonne. Si elle est détruite, le nom reprend la main ; sans nom, l'image reste en place.
- Une entité cachée est toujours suivie : la visibilité ne change pas sa place.

### 5. Changer de cible en jeu (ADR-0609 D5)

- `Target`, `TargetOffset` et les bords se changent à tout moment ; l'image prend la nouvelle valeur aussitôt.
- `Follow(target, targetOffset, seconds, curve)` passe de l'image montrée à celle de la nouvelle cible, en secondes du monde, avec `Linear` ou `Ease`. L'arrivée est relue à chaque image : une cible qui marche ne fait pas de saut à la fin. Un nouvel appel repart de l'image montrée.
- `IsBlending` et `CurrentOffset` se lisent. `CurrentOffset` est le décalage montré en entier, `PictureOffset` compris.
- **Un jeu qui défile lui-même** lit `CurrentOffset`, met `IsFollowing` à `false`, puis écrit cette valeur dans `PictureOffset` : rien ne saute. Pour le retour, il remet `IsFollowing` à `true`, appelle `Follow` avec une durée, puis remet `PictureOffset` à la valeur de l'auteur, dans la même mise à jour. `Follow` retient l'image montrée en entier : changer `PictureOffset` ensuite ne déplace pas le départ, et les deux décalages ne s'ajoutent jamais.

**Le temps d'une transition.** Une transition lancée pendant une mise à jour du monde compte tout le temps de cette mise à jour, que l'appel vienne avant ou après la mise à jour du composant. L'image part donc avec les entités qui commencent à bouger dans la même mise à jour, comme le suivi normal. Une transition remplacée rend le temps qu'elle avait déjà compté dans cette mise à jour : la nouvelle ne bouge pas deux fois. Un appel entre deux mises à jour compte à partir de la suivante.

*Rejeté :* ne pas compter la mise à jour de l'appel (première version) : l'image avait une mise à jour de retard pendant tout le trajet. Lire le temps du monde au lieu de le compter : un pas de jeu qui lit l'image avant la mise à jour du composant la verrait en avance sur les pas précédents.

**Les bords pendant une transition.** Ils tiennent à chaque image, même si la fenêtre ou les bords changent en route : un départ qui était dedans est borné de nouveau à chaque lecture. Un départ hors des bords, où le jeu avait fait défiler l'image, garde son écart et rentre en route, sans saut.

**La transition entre deux pas.** Son temps écoulé est un état de la logique, pris à l'instant que l'horloge donne au pas : la vitesse dessinée ne dépend pas de la cadence de l'écran. Le composant garde les valeurs des deux derniers pas et dessine entre elles, comme `CameraOffsetLayer` le fait pour les secousses (`IRenderInterpolated`). L'image dessinée mélange les deux décalages, chacun calculé avec la place dessinée de sa cible. Une transition qui en remplace une autre est donc continue elle aussi. Une coupe, sans durée, oublie le pas d'avant : elle n'est jamais étalée sur un intervalle.

Les courbes sont celles de `CameraShotBlend`. `Damp` n'a pas de durée et est refusée.

### 6. Les cutscenes (ADR-0609 D6)

**Prendre l'image.** Au premier plan ou à la première piste d'une cutscene sur cette caméra, le décalage du suivi passe à 0 : le cadre est celui que son auteur a vu. Une cutscene qui ne touche pas la caméra laisse le suivi en marche.

**La garder.** La cutscene garde l'image **jusqu'à sa propre fin**, quelle qu'en soit la cause. Une piste s'arrête à sa dernière clé alors que la cutscene continue : sans cette règle, l'image sauterait entre deux pistes. Une piste jouée hors d'une cutscene rend l'image à sa fin, et `StartCameraTrack`, qui survit à sa cutscene, la garde jusqu'à la fin de la piste. Si plusieurs lectures tiennent l'image, elle est rendue à la fin de la dernière. La prise dure jusqu'au dernier intervalle dessiné (ADR-0370).

**La rendre.** La caméra reprend d'un coup **la pose qu'elle avait à la prise**, et le suivi reprend avec elle. Les bords ne valent que pour cette pose : suivre depuis la dernière pose d'un plan montrerait l'extérieur du décor. Le directeur rend déjà les transformations animées avant `Ended` (`RestoreAnimatedTransforms`) ; la pose est rendue au même endroit, donc un jeu qui veut une autre pose l'écrit dans `Ended` et garde la main. Cinemachine arrive au même résultat parce que chaque plan y a sa propre caméra.

**Enchaîner.** Une cutscene qui cadre cette caméra et démarre quand une autre finit, dans `Ended` ou à sa place, repart de la dernière image de la première : la vue de jeu n'apparaît pas entre les deux. Le gestionnaire d'`Ended` trouve toujours la pose d'avant, et peut en écrire une autre ; la caméra la prend à la fin de la dernière cutscene. « Cadrer » veut dire : avoir une piste ou un plan sur cette caméra, n'importe où dans ses actions, même après une attente ou dans une branche de `RandomChoice`. Une suite sans caméra montre la vue de jeu aussitôt.

Une caméra sans ce composant garde sa dernière pose, comme aujourd'hui. Une transition en cours finit son temps pendant la cutscene. Pour un retour doux, le jeu appelle `Follow` avec une durée.

C'est le seul cas où le composant écrit la transformation de la caméra, et il n'y remet que ce qui y était.

*Rejeté :* garder le suivi pendant la cutscene : un plan qui cadre un visage serait déplacé par la place du héros. Laisser chaque jeu remettre la pose : tous ceux qui utilisent ce composant devraient l'écrire.

### 7. Le rendu (ADR-0609 D7)

Dans une portée de rendu, la cible et la caméra donnent leur place dessinée. Le décalage est calculé avec elles : le héros et le décor bougent ensemble, sans tremblement. Le suivi simple n'a donc rien à interpoler ; la transition, si (décision 5). Une cible téléportée est suivie d'un coup, comme elle est dessinée. Hors de la portée, la logique lit la valeur de la logique.

Le masque de visibilité, la désignation à la souris et l'interface attachée au monde passent par la projection, et suivent donc l'image.

### 8. L'éditeur (ADR-0609 D8)

- L'inspecteur montre les réglages, avec annulation et enregistrement.
- L'aperçu dans le coin et la vue pilotée montrent le suivi sur la place de départ de la cible, trouvée à la lecture (décision 4).
- Caméra sélectionnée, le rectangle des bords est dessiné à la profondeur de la cible, avec le cadre de la caméra.

## Risks / Trade-offs

- **Coût.** Chaque lecture de la projection lit la position de la cible. Mesurer, et ne pas allouer. Dans l'éditeur, une cible absente coûte une recherche par lecture : mesurer sur un grand monde.
- **Occlusion ambiante.** `Ssao.fx` refait les positions avec l'échelle de la projection, sans son décalage : elles sont fausses dès que l'image est décalée. Le défaut existe déjà avec `PictureOffset`, mais le suivi le rendrait courant. Hors de ce change : il demande sa propre correction, à faire avant d'utiliser les deux ensemble. La documentation le dit d'ici là.
- **Ombres.** La carte d'ombre sans cascade est centrée sur la caméra, ou sur `ShadowSettings.FocusPosition`. Sur un grand décor, la cible peut en sortir : le jeu règle `FocusPosition`. Limite documentée.
- **Film en fond de vue.** Il remplit la fenêtre et ne lit pas la projection : il ne défile pas avec le décor. Limite documentée.
- **Secousses.** Elles s'ajoutent à la vue après les bords et peuvent montrer un peu l'extérieur du décor. Limite documentée.
- **Une caméra dans deux vues de formes différentes** n'a qu'une taille, comme aujourd'hui : les bords ne sont justes que pour elle. Une caméra par vue évite le cas.
- **Un champ de vision changé** change ce que vaut une hauteur d'image, donc les bords. Limite documentée.
- **`EditorCameraFrustum`** refait la projection d'une caméra sans fond : il doit lire le décalage total.
- **Clone.** Une copie garde le nom de la cible, pas l'entité déjà trouvée, pour ne pas suivre celle de l'original.

## Migration Plan

Additif. Un moteur plus ancien signale le composant inconnu et garde la caméra fixe.

## Choix acceptés

L'auteur a accepté le plan et les sept choix le 2027-01-01, avec la valeur retenue ici :

1. Un composant à part, et non une extension du suivi 2D (décision 1).
2. Une cutscene prend toute l'image (décision 6).
3. La transition en secondes fait partie de ce change (décision 5).
4. Un décor plus petit que la fenêtre est centré (décision 4).
5. Les bords sont en hauteurs d'image (décision 3).
6. Une cutscene garde l'image jusqu'à sa propre fin, et non pendant chaque piste (décision 6).
7. Après une cutscene, une caméra qui a ce composant reprend seule sa pose d'avant (décision 6).
