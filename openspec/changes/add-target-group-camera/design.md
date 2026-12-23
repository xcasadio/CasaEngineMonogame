# Design

## Context

Voir `proposal.md` pour le besoin et la comparaison avec les moteurs modernes. Code lu à `e1f4dbe54`, sans build ni lancement.

**Prouvé par le code :**

| Fait | Source |
|---|---|
| L'orbite calcule la pose depuis une cible, une distance, un angle et une inclinaison, à chaque écriture d'une valeur | `OrbitCameraComponent.cs`, `ApplyToCamera` |
| Le monde met à jour ses entités dans l'ordre de leur liste, puis pose les plans de cinématique, puis lance le script du monde | `World.cs`, `UpdateBody` |
| Le déplacement des personnages passe avant les entités ; un corps physique dynamique écrit sa pose dans la mise à jour de son composant | `WorldRuntimeSystems.cs`, `Update` ; `PhysicsBaseComponent.cs:176-198` |
| Une pause est une échelle de temps nulle : le temps reçu par le monde vaut 0 | `GameManager.cs`, `UpdateWorld` |
| La projection dépend du champ vertical, de la forme de la vue, de `PictureOffset` et de `PictureScale` | `PerspectiveCameraComponent.cs`, `CreateProjection` |
| Les plans de cinématique ont déjà une demi-vie en secondes et une courbe douce | `CameraShotBlend.cs`, `Damp`, `EaseWeight` |
| `[SerializedProperty]` ne gère pas les listes | `docs/engine/component-persistence.md`, « Limits » |

## Goals / Non-Goals

**Goals:**

- Un réglage lisible, qui reste juste quand le champ, l'angle ou l'écran changent.
- Aucun calcul approché, aucune itération, aucune allocation par image.
- Une seule règle pour poser la caméra : l'orbite existante.

**Non-Goals:**

- Reproduire à l'unité près la distance d'un jeu donné.
- Créer un gestionnaire général de caméras virtuelles.

## Decisions

### 1. Un composant qui pilote l'orbite

`TargetGroupCameraComponent` est un `EntityComponent`, sur l'entité de la caméra (ADR-0148). Il calcule `Target` et `Distance` de l'orbite. `Yaw` et `Pitch` restent la propriété de l'orbite : le jeu ou un script les règle.

Pendant une transition, l'angle affiché diffère de l'angle voulu. L'orbite reçoit donc une méthode interne qui pose la caméra avec des valeurs données, sans changer `Yaw` et `Pitch`. Une écriture de l'orbite pendant la transition est gardée, mais ne pose pas la caméra. Si le groupe se vide à ce moment, l'orbite prend les angles affichés et redevient libre ; elle retrouve les angles voulus au retour d'une cible, sauf si le jeu en a écrit d'autres. Hors transition, le composant écrit la cible et la distance en une seule pose.

Il donne aussi sa cible à la caméra (`SetKeptTarget`, interne), pour qu'un plan de cinématique parte du bon point (ADR-0355, P5).

Alternatives écartées :

- Étendre l'orbite : l'éditeur et les démos l'utilisent sans groupe.
- Écrire la pose de la caméra sans orbite : ce serait une deuxième règle d'angle et d'inclinaison.

### 2. La taille à l'écran, pas la formule

**La formule n'est pas assez générique.** Ses poids dépendent du champ, de l'inclinaison et de la forme de l'image. Changer l'un d'eux oblige à tout régler de nouveau. Elle ignore aussi la profondeur : deux cibles écartées vers la caméra et deux cibles écartées en largeur donnent la même distance.

**Le lien entre les deux.** Pour deux cibles à la même profondeur, le cadrage en largeur donne :

`distance = (H + 2 × rayon) / (2 × tan(champ / 2) × forme × part de largeur)`, à un petit terme de bord près.

C'est une droite en H, comme la formule. Avec le champ du jeu, le poids 1,5 correspond à une part de 1,067, donc un peu plus que la largeur de l'image. En hauteur, le poids 4,03 correspond à une part de 0,53. La différence de fond est ailleurs : la formule **additionne** les deux écarts, le cadrage retient **le plus exigeant**.

**Calcul sur les cadrages du jeu.** Champ vertical `2 × atan(0,234375)`, soit 26,4° ; inclinaison 16,875° ; décalage d'image 0,4958 ; image 4:3. Un seul jeu de réglages pour tous les cas, trouvé par une recherche aléatoire : rayon 79, part de l'image 0,791 × 0,471, centre à 0,012 sous le milieu, décalage de 93,4 vers le haut, distance de 728 à 3840.

| Cadrage (H, V) | Distance du jeu | Cadrage à l'écran | Écart | Plus grand écart dans l'image |
|---|---|---|---|---|
| 100, 0 | 694 | 738 | +6 % | 2 % |
| 400, 0 | 1144 | 1138 | −1 % | 3 % |
| 800, 0 | 1744 | 1946 | +12 % | 6 % |
| Diagonale (1358, 0) | 2580 | 2270 | −12 % | 8 % |
| 100, 300 | 1903 | 2128 | +12 % | 8 % |
| 400, 768 | 3840 | 3840 | 0 % | 5 % |

- « Distance du jeu » vient de la formule. L'étude a mesuré 692, 1142, 1742, 2575 et 3840 sur cinq de ces cas. Elle ne donne pas de mesure pour (100, 300).
- « Écart dans l'image » : déplacement d'un combattant, en part de la largeur ou de la hauteur de l'image.
- Sur 600 placements tirés au hasard dans l'arène : écart de distance de 17 % en moyenne quadratique, 34 % pour 95 % des cas, 48 % au pire. Dans l'image, 4 % en moyenne quadratique et 19 % au pire.
- Dans ces 600 placements, un point à 100 unités au-dessus des pieds reste toujours dans l'image, en 4:3 et en 16:9.
- Une boîte à la place de la sphère ne gagne rien : 17 % aussi. Un seul rayon suffit.
- En 16:9, la même part de largeur rapproche la caméra : 1466 au lieu de 1946 pour H = 800. Une part de 0,593 redonne les distances du 4:3.

**Conclusion.** Le cadrage à l'écran couvre le besoin, garder le groupe lisible. Il ne copie pas la distance du jeu. L'auteur a retenu ce choix le 2026-12-23.

### 3. Un calcul direct

L'orientation est connue, donc on travaille dans les axes de la caméra : droite `x`, haut `y`, avant `z`. `z` est mesuré depuis le plan du centre du groupe, à mi-chemin entre la cible la plus proche et la plus lointaine.

La fenêtre donne quatre pentes : gauche `g`, droite `d`, bas `b`, haut `h`. Elles viennent du champ, de la forme de la vue, de `PictureScale` et de `PictureOffset`. Pour une sphère de rayon `r`, chaque bord ajoute la marge `r × √(1 + pente²)`.

- `X1 = max(x − d·z + marge)`, `X0 = min(x − g·z − marge)`, distance en largeur `(X1 − X0) / (d − g)`.
- Même calcul en hauteur, avec `h` et `b`.
- La distance est la plus grande des deux, bornée par le minimum et le maximum.
- La caméra se place à `(X1 + X0 − (d + g) × distance) / 2` en largeur, et de même en hauteur.

La cible de l'orbite est le point de l'axe de la caméra dans le plan du centre du groupe. Deux boucles sur les cibles suffisent : la première trouve ce plan, la seconde les extrêmes.

La vue doit avoir une taille valide. Sinon le composant attend.

### 4. Un amortissement exact entre deux images

L'unité est la demi-vie, déjà utilisée par les plans de cinématique. La cible et la distance ont chacune la leur.

La méthode courante, `écart × 0,5^(dt / demi-vie)`, suppose une cible fixe pendant l'image. Elle dépend donc de la cadence quand la cible bouge. On suppose à la place que le cadrage voulu va en ligne droite de l'ancienne valeur `a` à la nouvelle `n` :

`k = ln 2 / demi-vie`, `p = (n − a) / (k × dt)`, `valeur = n − p + (valeur − a + p) × e^(−k × dt)`.

Écart le plus grand avec un calcul à 6000 images par seconde, demi-vie 0,05 s, réglages de la décision 2 :

| Mouvement | Méthode | 30 images/s | 60 images/s | 144 images/s |
|---|---|---|---|---|
| Vitesse constante | courante | 6,2 | 3,2 | 1,3 |
| Vitesse constante | retenue | 0,0 | 0,0 | 0,0 |
| Départ et arrêt brusques | courante | 34,0 | 17,6 | 7,4 |
| Départ et arrêt brusques | retenue | 0,6 | 0,2 | < 0,1 |
| Courbe rapide | courante | 58,6 | 30,4 | 12,8 |
| Courbe rapide | retenue | 3,6 | 0,5 | 0,1 |

Valeurs en unités, pour des distances de 728 à 3840. Le reste vient de la trajectoire inconnue entre deux images ; aucun filtre ne peut l'enlever.

Alternative écartée : des sous-pas, comme Unreal. Ils coûtent plus et restent approchés.

### 5. Les transitions

`BlendFrom(CameraComponent source, float seconds)` lit la position, l'orientation et le champ de la source dans le monde, puis les convertit en valeurs d'orbite. La cible de départ est le point devant la source à la profondeur du groupe. Si le groupe est derrière elle, on prend la distance voulue. On mélange ensuite la cible, la distance, l'angle par le plus court chemin, l'inclinaison et le champ, avec `EaseWeight`. Passer par ces valeurs fait tourner la caméra autour du groupe, comme « Spherical Position » de Cinemachine.

- La source peut être la caméra du composant : cas d'un jeu qui l'a pilotée autrement avant.
- Le composant n'active pas la vue. Le jeu change `RenderView.Camera`, comme aujourd'hui.
- Le cadrage est calculé avec le champ normal de la caméra. Le champ mélangé sert à l'affichage, puis le champ normal est remis, aussi quand le composant est désactivé.
- Un roulis de la source est perdu dès la première image, car l'orbite n'en a pas. `PictureOffset`, `PictureScale` et les plans de profondeur ne sont pas mélangés. Ce sont des limites documentées.

**Changement du groupe.** Le composant lance la même transition depuis la pose affichée, avec `member_blend_seconds`. L'amortissement repart alors du nouveau cadrage, pour ne pas lisser deux fois. Avec une durée nulle, seul l'amortissement agit.

`SnapToTargets()` demande une coupe. Une coupe remet aussi à zéro l'interpolation de rendu de la caméra, comme une coupe de cinématique.

### 6. Les cibles

- **Nommées** dans les données, cherchées parmi les entités du monde comme `Follow2dCameraComponent`. La recherche a lieu seulement tant qu'un nom manque. Une cible nommée détruite est cherchée de nouveau.
- **Ajoutées par le jeu** : `AddTarget(Entity, float radius)`, `RemoveTarget(Entity)`, `SetTargetRadius(Entity, float)`, `ClearTargets()`. Une cible détruite sort de la liste. `ClearTargets` oublie aussi les noms.
- Une entité détruite ou inactive est ignorée. Une entité seulement cachée reste cadrée.
- Une copie du composant garde les noms et les réglages, pas les entités trouvées. Cela évite le défaut D16 relevé sur `Follow2dCameraComponent`.

### 7. Une passe après les entités

Le composant s'inscrit auprès de `WorldRuntimeSystems` quand il devient actif et se retire quand il ne l'est plus. `World.UpdateBody` appelle la passe après la boucle des entités et juste avant les plans de cinématique, qui gardent donc la priorité. Le composant se tait si une `CameraTrackComponent` de son entité joue.

Le script du monde passe après. Un jeu qui utilise l'interpolation de rendu y valide ses pas, avec la caméra déjà posée (`docs/engine/render-interpolation.md`).

Quand le temps écoulé vaut 0, la passe ne fait rien, sauf pour la première pose et dans le monde édité.

Alternative écartée : la mise à jour normale du composant. Selon l'ordre des entités, la caméra aurait une image de retard, donc un retard variable avec la cadence.

### 8. Les données

```json
{
  "name": "TargetGroupCameraComponent",
  "type": "TargetGroupCameraComponent",
  "targets": [
    { "entity": "player_1", "radius": 1.0 },
    { "entity": "player_2", "radius": 1.0 }
  ],
  "target_offset": { "x": 0, "y": 1, "z": 0 },
  "framing_size": { "x": 0.8, "y": 0.8 },
  "screen_position": { "x": 0, "y": 0 },
  "min_distance": 5,
  "max_distance": 50,
  "target_half_life_seconds": 0.1,
  "distance_half_life_seconds": 0.2,
  "member_blend_seconds": 0.5
}
```

| Champ | Domaine | Défaut |
|---|---|---|
| `targets` | noms non vides et uniques, rayon ≥ 0 | liste vide, rayon 1 |
| `target_offset` | fini | (0, 0, 0) |
| `framing_size` | chaque valeur dans ]0 ; 1] | (0,8 ; 0,8) |
| `screen_position` | chaque valeur dans [−0,5 ; 0,5], 0 au centre, y vers le bas | (0 ; 0) |
| `min_distance` | > 0 | 1 |
| `max_distance` | ≥ `min_distance` | 1000, comme `DefaultFarPlane` |
| Les trois durées | ≥ 0 | 0,1 ; 0,2 ; 0,5 |

Le composant lit et vérifie ces champs dans `Load`. `EditorEntityJsonSerializer` les écrit, sur le modèle de `SaveFollow2dCameraComponent`. Le jeu qui donne une valeur hors domaine par code reçoit une exception.

### 9. L'éditeur

- Un éditeur de composant dans `ComponentEditorRegistry`, sur le modèle des compagnons de `CutsceneBindingComponentEditor` : une ligne par cible, le choix de l'entité, le rayon, « Remove » et « Add target ». Un nom absent reste affiché avec « (missing) ».
- Dans le monde édité (`ExecutionPolicy.IsEditorPreview`), la passe applique le cadrage final. L'aperçu de la caméra sélectionnée le montre.
- La cible et la distance de l'orbite sont alors recalculées et ne se règlent plus à la main. Elles ne créent pas d'entrée d'historique.
- « Pilot » refuse déjà une caméra qui a une orbite.

Probable, à vérifier par la tâche 3.2 : le monde édité est mis à jour assez souvent pour que l'aperçu suive un déplacement au gizmo.

### 10. La démo

`TargetGroupCameraDemo`, dans `CasaEngine.Demos` : trois objets se croisent, s'écartent et montent. Des commandes ajoutent et détruisent une cible, tournent l'orbite, mettent en pause et entrent en douceur depuis une caméra fixe. L'écran affiche la distance et le nombre de cibles. Une démo suffit : le besoin est visible et le code sert d'exemple.

### 11. Un ADR

Un seul ADR couvre le composant, le cadrage à l'écran, l'amortissement, la passe du monde et le format. Son numéro se prend au moment de l'écrire : d'autres branches en réservent. Titre proposé : « A target group camera frames entities by their size on screen ».

## Risks / Trade-offs

- **La distance diffère de celle de DBZ Legends** → accepté par l'auteur le 2026-12-23. `add-battle-flight` devra tester la présence dans l'image plutôt que la distance.
- **Changement de cible dominante** : la distance suit la cible la plus exigeante, sa vitesse peut donc changer d'un coup → l'amortissement l'adoucit ; avec une demi-vie nulle, la distance reste continue mais pas sa vitesse.
- **Une cible qui avance par pas fixes** bouge en escalier pour la caméra → utiliser l'interpolation de rendu ; documenté.
- **Caméra avec un parent** : l'orbite écrit une pose locale → même limite que les autres composants de caméra, documentée.
- **Le jeu change le champ pendant une transition** : sa valeur est écrasée → documenté.
- **Deux fichiers partagés avec d'autres branches**, `World.cs` et `EditorEntityJsonSerializer.cs` → ajouts courts, conflits simples.

## Migration Plan

Rien à migrer. Le composant est nouveau et aucun fichier existant ne change.
