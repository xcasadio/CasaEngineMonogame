## ADDED Requirements

### Requirement: Suivi par le décalage de l'image

Le moteur SHALL fournir un composant qui garde une entité à un point de l'image d'une caméra perspective en décalant l'image. Il SHALL ne jamais écrire la transformation ni `PictureOffset` de la caméra. Sans ce composant, la projection SHALL être identique au bit près.

#### Scenario: La cible marche

- **WHEN** l'entité suivie se déplace loin des bords du décor
- **THEN** elle reste au milieu de l'image, et la caméra garde sa position et son orientation

#### Scenario: Cadrage de l'auteur

- **WHEN** `PictureOffset` vaut (0, 0,25)
- **THEN** la cible se place un quart d'image sous le milieu

#### Scenario: Sauvegarde

- **WHEN** le monde est enregistré pendant que le suivi décale l'image
- **THEN** `picture_offset` garde la valeur de l'auteur

### Requirement: Décalage de la cible

Le composant SHALL viser la position de la cible plus `target_offset`, en unités et dans les axes du monde.

#### Scenario: Viser au-dessus du pied

- **WHEN** `target_offset` vaut un mètre vers le haut
- **THEN** le point situé un mètre au-dessus de l'origine de la cible vient au milieu de l'image

#### Scenario: La cible tourne

- **WHEN** la cible tourne sur place
- **THEN** l'image ne bouge pas

### Requirement: Bords du décor

Avec `has_bounds`, l'image SHALL rester dans le rectangle de `bounds_min` à `bounds_max`, en hauteurs d'image depuis l'axe de la caméra. Sur un axe où la fenêtre est plus grande que ce rectangle, l'image SHALL être centrée sur lui.

#### Scenario: Près d'un bord

- **WHEN** la cible approche du bord gauche du décor
- **THEN** l'image s'arrête sur ce bord, et la cible continue vers le bord de l'écran

#### Scenario: Plusieurs tailles de fenêtre

- **WHEN** la même scène est montrée en 4:3 et en 16:9, à plusieurs hauteurs
- **THEN** dans chaque fenêtre, aucun point hors du rectangle n'est visible tant que le rectangle est plus grand que la fenêtre

#### Scenario: Fenêtre plus large que le décor

- **WHEN** la fenêtre montre plus large que le rectangle
- **THEN** le rectangle est centré en largeur, et la hauteur suit toujours la cible

#### Scenario: Bords invalides

- **WHEN** un maximum n'est pas au-dessus de son minimum
- **THEN** le chargement échoue avec un message qui nomme l'entité et la clé

### Requirement: Changement en jeu

Le jeu SHALL pouvoir changer la cible, le décalage et les bords à tout moment. Une transition SHALL durer le temps demandé, en secondes du monde, partir de l'image montrée et arriver sur la place actuelle de la cible. Son résultat à un instant donné SHALL ne pas dépendre de la cadence.

#### Scenario: Changement immédiat

- **WHEN** le jeu donne une nouvelle cible sans durée
- **THEN** l'image suivante est cadrée sur elle

#### Scenario: Transition vers une cible qui marche

- **WHEN** une transition d'une seconde vise une entité en mouvement
- **THEN** l'image arrive sur elle au bout d'une seconde, sans saut

#### Scenario: Transition remplacée

- **WHEN** une seconde transition commence pendant la première
- **THEN** elle part de l'image montrée à cet instant

#### Scenario: Cible absente

- **WHEN** aucune entité ne porte le nom demandé
- **THEN** un avertissement est écrit une seule fois, et l'image reste à `PictureOffset`

#### Scenario: Cible détruite

- **WHEN** l'entité suivie est détruite
- **THEN** l'image reste où elle était

### Requirement: Cutscenes

Une piste qui joue ou un plan vivant sur la caméra SHALL prendre l'image : le décalage du suivi vaut 0. À leur fin, quelle qu'en soit la cause, le suivi SHALL reprendre.

#### Scenario: Plan sur un visage

- **WHEN** un `CameraShot` cadre une entité pendant que le suivi vise le héros
- **THEN** l'image est celle du plan seul

#### Scenario: Cutscene arrêtée

- **WHEN** la lecture est arrêtée avant sa fin
- **THEN** le suivi reprend à l'image suivante

### Requirement: Rendu interpolé

Dans une portée de rendu, le décalage SHALL être calculé avec la place dessinée de la cible et de la caméra. Le calcul SHALL ne rien allouer.

#### Scenario: Logique plus lente que l'écran

- **WHEN** la logique avance trente fois par seconde et l'écran cent vingt
- **THEN** loin des bords, la cible reste au même pixel sur toutes les images

### Requirement: Éditeur

L'éditeur SHALL montrer les réglages dans l'inspecteur, avec annulation et enregistrement, SHALL montrer le suivi dans l'aperçu de la caméra et SHALL dessiner les bords quand la caméra est sélectionnée.

#### Scenario: Régler les bords

- **WHEN** l'auteur change `bounds_max` dans l'inspecteur
- **THEN** le rectangle et l'aperçu changent aussitôt, et l'annulation rend l'ancienne valeur
