# Design

## Context

Les constats ont été lus à `5ad7c518a`.

- `AnimatedSpriteComponent` garde un échantillonneur par animation (`RegisterCompositionSampler`) et une animation courante. `Update` avance l'échantillonneur, les événements, l'horloge logique (ADR-0046) et les collisions.
- `Animation2dCompositionSampler.Seek` applique les pistes sans déclencher d'événement.
- `World.CurrentRenderFrame` donne la caméra de la vue en cours pendant `Draw`.
- `SceneComponent.Forward` est l'axe −Z local (`SceneComponent.cs:241`).
- `SpriteEffect` retourne aujourd'hui l'image de chaque partie, pas la composition entière.
- `add-billboard-animated-sprites` apporte le dessin dans un plan 3D et la règle commune de l'axe vertical.

## Goals / Non-Goals

**Goals:**

- Un personnage à plusieurs vues sans code de jeu.
- Une logique de jeu identique quelle que soit la caméra.
- Un nombre libre de directions, avec ou sans miroir.

**Non-Goals:**

- Un graphe d'animations 2D.
- Des directions verticales. Le format pourra recevoir un second angle plus tard.

## Decisions

### 1. Un asset séparé

`DirectionalAnimation2dData`, extension `.directionalAnim2d` :

```json
{
  "id": "…",
  "name": "walk",
  "directions": [
    { "angle_degrees": 0,   "animation_id": "…" },
    { "angle_degrees": 90,  "animation_id": "…" },
    { "angle_degrees": 180, "animation_id": "…" },
    { "angle_degrees": 270, "animation_id": "…", "flip_x": true }
  ]
}
```

Alternatives écartées :

- une liste dans le composant : elle serait recopiée dans chaque entité ;
- des directions dans le `.anim2d` : cela changerait un format utilisé partout, et une vue ne pourrait plus servir seule ;
- une convention sur les noms, comme dans les jeux d'exemple : une faute de frappe n'y est pas détectée.

Règle moderne : c'est le modèle des séquences directionnelles des extensions 2D d'Unreal.

### 2. La première direction conduit la logique

Son échantillonneur est l'échantillonneur courant du composant. Tout le code actuel reste valable : `Update`, événements, horloge logique, collisions, `CurrentAnimation`.

La caméra ne change donc jamais une règle du jeu. C'est nécessaire pour les parties sans affichage, à plusieurs caméras ou rejouées.

Alternative écartée : faire avancer la direction affichée. Un événement ou un volume d'attaque dépendrait alors de la caméra.

### 3. La direction affichée est échantillonnée au dessin

Dans `Draw`, le composant mesure l'angle, choisit la direction, place son échantillonneur au temps courant avec `Seek`, puis dessine. Chaque jeu possède un échantillonneur par direction, créé au chargement, distinct de celui qui conduit la logique. `Seek` n'est appelé que si le temps ou la direction a changé.

Une direction plus courte est bornée à sa durée, même si l'animation boucle : `Seek` seul la ferait repartir au début. Une direction plus longue est coupée à la durée de la première. Dans les deux cas, un avertissement est écrit une fois.

### 4. Mesure de l'angle

Fonction pure : avant de l'entité, position, caméra et axe vertical en entrée, angle dans [0, 360[ en sortie. À 90°, la caméra est à gauche de l'entité : c'est la règle de la main droite autour de +Y, à partir de −Z.

La position de la caméra est utilisée en perspective (question 2). Le choix est indépendant du mode d'orientation du sprite.

Précisions d'implémentation (2026-12-23) :

- la pose lue est celle du composant sprite telle qu'elle est dessinée, parents compris. Sans rotation propre du composant, c'est celle de l'entité ;
- une entité qui regarde exactement vers le haut ou le bas garde le cap de sa pose juste avant la verticale ;
- deux directions sont à égalité quand l'écart est inférieur à 0,001°, pour que le bruit de calcul ne change pas le choix.

Sans mémoire d'une image à l'autre (question 3), le résultat est le même pour toutes les vues et dans les tests.

### 5. Le miroir porte sur la composition

Une direction en miroir change le signe des positions horizontales et des rotations, inverse le retournement de chaque image et échange les coins gauche et droit. Une échelle négative sur la matrice est écartée : elle inverserait les faces, que le rendu élimine.

Les volumes de collision ne sont pas concernés : ils viennent de la première direction.

Précisions d'implémentation (2026-12-23) :

- le rendu tourne et retourne un rectangle autour de son centre. C'est donc le centre qui change de côté, et l'origine de l'image entre dans le calcul ; changer le signe de la position ne suffit que pour une image centrée ;
- les quatre coins libres changent de signe en X et chacun garde son coin de texture. Les échanger annulerait le retournement de l'image. Le mode `Planar` décale alors la fenêtre d'un texel, comme le veut ADR-0068 pour un axe retourné.

### 6. Limites calculées au chargement

Une distance maximale à l'origine est calculée une fois par jeu, sur toutes les directions et toutes les clés. Elle sert de rayon aux limites. Elle est large, mais ne dépend ni de la caméra ni du temps. Le calcul se fait à la première demande des limites, donc à l'entrée dans le monde, et se refait quand une image est rechargée.

### 7. Composant et noms

`directional_animations` est une liste d'identifiants, écrite seulement si elle n'est pas vide. `SetCurrentAnimation(string, bool)` cherche d'abord dans les animations, puis dans les jeux. Deux noms identiques sont refusés à l'initialisation, sauf entre deux animations simples : ce cas existe déjà et garde son comportement.

`CurrentDirectionalAnimation` expose le jeu en cours. Sans animation simple, le premier jeu démarre seul, comme la première animation aujourd'hui.

### 8. Éditeur

L'asset suit les points d'enregistrement habituels : `Constants.FileNameExtensions`, `AssetLoaderRegistry`, `EditorAssetJsonSerializer`, `AssetPreviewClassifier` et les routes de `GameEditor`. Le document montre la liste et un aperçu avec un curseur d'angle. L'aperçu utilise `AnimatedSpriteComponent`, comme celui des `.anim2d`.

### 9. ADR

Un ADR, numéro libre au moment de l'écriture, statut `Proposed`, pour le format (décision 1), la logique indépendante de la caméra (décision 2) et la mesure de l'angle (décision 4).

## Risks / Trade-offs

- **Clignotement à la limite entre deux directions** → vérifié dans le sample ; une marge pourra être ajoutée sans changer le format.
- **Mémoire** : toutes les directions d'un jeu chargent leurs images → coût normal ; le mesurer avec un jeu réel avant d'optimiser.
- **Collisions d'une vue dessinée de côté** : elles viennent de la première direction → la documentation conseille d'y placer des volumes valables pour toutes les vues.
- **Conflit de code avec `add-billboard-animated-sprites`** → commencer après son implémentation et sa relecture (décision de l'auteur du 2026-12-23).

## Migration Plan

Aucune migration. Les jeux d'exemple gardent leur choix par nom.

## Open Questions

Voir « Questions pour l'auteur » dans `proposal.md`.
