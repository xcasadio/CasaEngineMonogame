# Design

## Context

Les constats ont été lus à `855a49aae`.

- `SpriteDepthStep.Apply` réduit le plan d'un sprite autour de la caméra. Un point et son image réduite sont sur la même ligne de vue : l'écran ne change pas, seule la profondeur change.
- `SpriteDepthStep` limite son avance à la moitié de la distance (`MaxAdvance`). Cette limite protège contre un trop grand nombre de parties. Elle ne connaît pas le plan proche.
- Les parties d'un sprite animé orienté sont données au shader dans l'espace de la vue (`InViewSpace`), car l'arrondi du monde dépasse le pas. Un sprite statique face à la caméra est encore donné dans l'espace du monde.
- Le tri sans clé utilise un Z explicite (`SortZ`), indépendant de la matrice de l'entrée.

## Goals / Non-Goals

**Goals:**

- Une distance en unités du monde, qui a le même sens sur toutes les machines et avec toutes les caméras.
- Aucun changement avec la valeur 0.
- Aucune allocation pendant le dessin, aucun état graphique ajouté.

**Non-Goals:**

- Trouver le sol à la place du jeu.
- Résoudre tous les cas où deux objets se croisent.

## Decisions

### 1. La profondeur avance le long des lignes de vue, dans la projection

Soit `d` la profondeur de l'origine du sprite dans la vue, et `D` le décalage.

- Perspective : toutes les distances sont multipliées par `(d - D) / d`. Dans un plan parallèle à l'écran, tous les points avancent exactement de `D`. Dans un plan debout ou tourné, un point de profondeur `z` avance de `D × z / d`, donc presque autant.
- Orthographique : tous les points avancent de `D`, exactement.

Dans la matrice de projection, un seul terme porte cette avance, `M43` : il est divisé par ce facteur en perspective, et augmenté de `D × M33` en orthographique. Les colonnes qui donnent `x`, `y` et `w` ne changent pas. La position à l'écran est donc identique au bit près, quelle que soit la position dans le monde.

`SpriteDepthOffset` porte cette valeur dans chaque entrée du renderer.

**Plan corrigé après la relecture indépendante du 2026-12-23.** La première version avançait le plan dans le monde, avec le calcul de `SpriteDepthStep`. L'arrondi des coordonnées du monde, grossi près de la caméra, déplaçait l'image loin de l'origine (jusqu'à 1,5 pixel à 5 000 unités avec un plan proche de 1), et changeait la grille de `screen_texel_snap`. Le comportement approuvé par l'auteur n'a pas changé.

Alternative écartée : changer la profondeur dans les shaders de sprites. Il faudrait modifier et recompiler plusieurs shaders pour le même résultat.

### 2. La séparation des parties ne change pas

Le pas entre les parties reste calculé à la distance réelle du sprite. Il est un peu plus grand que nécessaire à la distance avancée, donc l'ordre des parties reste garanti. Le décalage ne compte pas dans la limite `MaxAdvance`.

### 3. Le plan proche limite le décalage

La distance du plan proche se lit dans la projection : `M43 / M33`, en perspective comme en orthographique. Un test le confirme pour les caméras du moteur.

- Le décalage est réduit pour que le point du sprite le plus proche de la caméra, dans sa dernière partie, reste juste derrière le plan proche.
- Le point le plus proche se calcule avec les coins du plan, pas avec la seule origine : un sprite debout ou tourné a des coins plus proches qu'elle. Pour un sprite animé, le rayon des limites donne une borne sûre.
- Un sprite qui touche déjà le plan proche n'est pas avancé. Il est coupé comme aujourd'hui.
- La marge est relative, et vérifiée par un test sur carte graphique.

### 4. Un objet réellement plus proche peut être recouvert

C'est l'effet même du réglage. Tout objet situé à moins de `D` devant le sprite passe derrière lui à l'image : un petit muret, le pied d'un autre personnage. Le moteur ne peut pas distinguer ce cas du sol.

La documentation donne donc la plus petite valeur utile. Pour une image dont une longueur `s`, mesurée le long de l'image, est sous un sol plat, avec une caméra inclinée d'un angle `a` vers le bas, en orthographique :

| Mode | Décalage nécessaire |
|---|---|
| `FaceCamera` | `s / tan(a)` |
| `FaceCameraUpright` | `s / sin(a)` |

Ces deux formules ont été comparées à un calcul géométrique direct pour 15°, 30° et 60° : mêmes valeurs.

Exemple : `s` = 5 et `a` = 30° donnent environ 8,7 et 10. En perspective, avec `a` l'angle du rayon qui passe par le bas de l'image, `s / sin(a)` suffit dans les deux modes pour une caméra horizontale ou inclinée vers le bas ; `s / tan(a)` peut être trop petit quand ce bas est sous le centre de l'écran. Quand la caméra est presque à l'horizontale, la valeur devient très grande : mieux vaut alors relever l'origine du sprite.

Deux sprites avec le même décalage gardent entre eux leur ordre de profondeur réel, à l'arrondi près.

### 5. Le tri et l'écriture de profondeur

- `SortZ`, la clé de tri et `DrawOrder` ne changent pas. L'entrée garde sa matrice : seule la projection qui la dessine change.
- Un sprite opaque écrit sa profondeur avancée. Ce qui est dessiné après lui est donc comparé à cette profondeur.
- Un sprite `translucent` utilise la profondeur avancée pour le test et n'écrit rien, comme aujourd'hui.

### 6. Les limites de visibilité ne changent pas

Le sprite avancé occupe exactement la même place à l'écran. S'il est visible, il l'est déjà avec ses limites actuelles. Elles restent donc indépendantes du réglage.

Seule exception : le plan lointain. Un sprite entièrement au-delà reste non dessiné, car ses limites l'écartent. Un sprite qui traverse ce plan peut montrer une partie de plus, celle que le décalage fait passer devant.

### 7. L'image reste identique

- `x`, `y` et `w` sont identiques au bit près (décision 1).
- L'entrée envoyée est celle d'aujourd'hui, plus son décalage ; avec la valeur 0, il est vide et la projection de la vue est utilisée telle quelle.
- `screen_texel_snap` calcule sa grille avec la matrice de l'entrée et la projection de la vue, donc sans voir le décalage. Un test vérifie qu'il choisit les mêmes texels avec et sans décalage.

### 8. Comparaison avec `depth_bias` des matériaux

| | `depth_bias` (ADR-0329) | `depth_offset` (ce plan) |
|---|---|---|
| Porté par | un matériau, donc tous ses maillages | un sprite |
| Unité | dépend du backend et du format de profondeur | unités du monde |
| Effet selon la distance | varie en perspective | constant |
| Moyen | état du rasterizer | position donnée au shader |
| Sens | négatif = plus proche | positif = plus proche |
| Usage | séparer deux surfaces presque confondues | dégager une image d'une surface qu'elle traverse |

Réutiliser `depth_bias` sur les sprites est écarté : une valeur réglée sur une machine serait fausse sur une autre, et chaque valeur demanderait un état graphique de plus, donc des lots de dessin plus petits.

### 9. Format et éditeur

- Propriété `DepthOffset`, clé `depth_offset`, écrite seulement si elle diffère de 0.
- Une valeur négative, infinie ou non numérique est refusée : `ArgumentOutOfRangeException` dans le code, `InvalidDataException` avec la clé et la valeur au chargement.
- L'inspecteur générique montre la propriété. Un minimum de 0 et un pas passent par les attributs existants (`InspectorRange`, `InspectorStep`).

### 10. ADR

Un ADR pour les décisions 1, 3, 4 et 8. Il complète l'ADR-0411.

## Risks / Trade-offs

- **Valeur trop grande : le sprite passe devant des objets plus proches** → documenté, avec la formule de la plus petite valeur.
- **Autres lecteurs de la profondeur**, lus dans le code à la tâche 1.2 :
  - `LayeredViewPipeline` redessine la profondeur des sprites (`SpriteRendererComponent.FlushDepth`) pour la composer avec la 3D. Elle vient des mêmes entrées, donc elle contient le décalage. C'est voulu.
  - L'occlusion ambiante lit `SceneDepthPrepass`, où seuls les maillages statiques et skinnés écrivent. Les sprites n'y sont pas, avec ou sans décalage.
  - Ce qui est dessiné après les sprites dans la même cible est testé contre leur profondeur avancée (décision 5).
- **Conflits avec les deux changements ouverts sur les mêmes composants** → exécution l'une après l'autre.

## Migration Plan

Aucune migration. Les fichiers existants se chargent et se réécrivent à l'identique.

## Open Questions

Voir « Questions pour l'auteur » dans `proposal.md`.
