## Purpose

Décrire les animations 2D par direction : un jeu d'animations qui montre la bonne vue d'un personnage selon la place de la caméra, sans changer le déroulement de l'animation.

## ADDED Requirements

### Requirement: Format d'un jeu de directions

Un fichier `.directionalAnim2d` SHALL porter `id`, `name` et `directions`. Chaque direction SHALL porter `angle_degrees` (nombre), `animation_id` (identifiant d'un `.anim2d`) et `flip_x` (booléen, false par défaut, écrit seulement s'il est vrai). Le nombre de directions SHALL être libre, à partir d'une.

#### Scenario: Aller-retour

- **WHEN** on enregistre puis recharge un jeu de 8 directions, dont 3 en miroir
- **THEN** l'ordre, les angles, les animations et les miroirs sont conservés

#### Scenario: Même animation, deux côtés

- **WHEN** deux directions citent la même animation, l'une avec `flip_x`
- **THEN** le jeu se charge et chaque direction s'affiche dans son sens

### Requirement: Jeux de directions refusés

Le chargement SHALL échouer, avec un message qui nomme l'asset et la direction, quand la liste est vide, qu'un angle n'est pas un nombre fini, que deux angles sont égaux à un tour près, ou qu'une animation est absente du catalogue.

#### Scenario: Angles en double

- **WHEN** deux directions ont les angles 0 et 360
- **THEN** le chargement échoue et le message cite les deux directions

#### Scenario: Animation absente

- **WHEN** une direction cite un identifiant inconnu
- **THEN** le chargement échoue et le message cite cet identifiant

### Requirement: Durées différentes signalées

Quand une direction n'a pas la même durée ou le même type de lecture que la première, le moteur SHALL le signaler une fois par un avertissement et SHALL continuer. Une direction plus courte SHALL rester sur sa dernière image jusqu'à la fin de la durée de la première.

#### Scenario: Direction plus courte

- **WHEN** la première direction dure 1,0 s et la direction affichée 0,8 s
- **THEN** de 0,8 s à 1,0 s, la dernière image de la direction affichée reste visible

### Requirement: Déclaration sur le composant

`AnimatedSpriteComponent` SHALL lire et écrire la liste de ses jeux de directions sous la clé facultative `directional_animations`. Un fichier sans cette clé SHALL se charger et se réécrire à l'identique. Un nom partagé par deux animations ou jeux du même composant, dont au moins un jeu de directions, SHALL faire échouer l'initialisation avec un message qui le nomme.

#### Scenario: Composant existant

- **WHEN** on charge puis enregistre un composant qui n'a que `animations`
- **THEN** le fichier ne contient pas `directional_animations`

### Requirement: Lecture par le nom

`SetCurrentAnimation` SHALL accepter le nom d'un jeu de directions comme celui d'une animation. L'animation courante exposée au code SHALL être celle de la première direction, et le jeu en cours SHALL être exposé à part.

#### Scenario: Lancer un jeu

- **WHEN** le code appelle `SetCurrentAnimation("walk", true)` et que `walk` est un jeu de directions
- **THEN** l'appel renvoie true et le jeu commence au temps 0

#### Scenario: Retour à une animation simple

- **WHEN** le code lance ensuite une animation simple
- **THEN** plus aucun jeu de directions n'est en cours

### Requirement: Mesure de l'angle

L'angle SHALL être mesuré autour de l'axe vertical du monde, entre l'avant de l'entité et la direction qui va de l'entité à la caméra, projetés à l'horizontale. 0° SHALL correspondre à une caméra devant l'entité. Le sens positif SHALL suivre la règle de la main droite. Avec une caméra orthographique, la direction inverse du regard SHALL remplacer la direction vers la caméra.

#### Scenario: Caméra devant

- **WHEN** la caméra est placée droit devant l'entité
- **THEN** l'angle vaut 0°

#### Scenario: Entité qui tourne

- **WHEN** la caméra est fixe et que l'entité fait demi-tour
- **THEN** l'angle passe de 0° à 180°

#### Scenario: Caméra au-dessus

- **WHEN** la caméra est exactement au-dessus de l'entité
- **THEN** l'angle est calculé avec le haut de la caméra et reste un nombre fini

### Requirement: Choix de la direction

Le moteur SHALL afficher la direction dont l'angle est le plus proche de l'angle mesuré, en tenant compte du passage de 360° à 0°. À égalité, la première de la liste SHALL être choisie. Le choix SHALL dépendre seulement de la pose de l'entité et de la caméra.

#### Scenario: Huit directions

- **WHEN** les directions sont tous les 45° et que l'angle mesuré est 350°
- **THEN** la direction 0° est affichée

#### Scenario: Égalité

- **WHEN** les directions sont 0° puis 90° et que l'angle mesuré est 45°
- **THEN** la direction 0° est affichée

### Requirement: Changement de direction sans relance

Un changement de direction SHALL garder le temps de l'animation. Il ne SHALL déclencher aucun événement, ni fin, ni tour.

#### Scenario: Caméra qui tourne

- **WHEN** la caméra fait un tour complet pendant une animation de 2 s
- **THEN** les événements, les tours et la fin arrivent aux mêmes instants qu'avec une caméra fixe

### Requirement: Logique indépendante de la caméra

Le temps, les événements, les fins et les collisions SHALL venir de la première direction de la liste, quelle que soit la direction affichée. Ils SHALL être identiques sans aucune vue dessinée.

#### Scenario: Collisions

- **WHEN** la caméra change et que la direction affichée change
- **THEN** les volumes de collision actifs ne changent pas

#### Scenario: Sans affichage

- **WHEN** le monde avance sans être dessiné
- **THEN** les événements arrivent aux mêmes instants

### Requirement: Direction choisie par vue

La direction SHALL être choisie pour chaque vue dessinée, avec la caméra de cette vue. Ce choix et le dessin ne SHALL faire aucune allocation. Les limites de l'entité SHALL contenir toutes les directions, à tout instant de l'animation.

#### Scenario: Deux caméras

- **WHEN** une caméra est devant l'entité et une autre derrière, dans la même image
- **THEN** la première voit la face et la seconde le dos, au même temps d'animation

### Requirement: Miroir d'une direction

`flip_x` SHALL retourner toute l'animation composée autour de l'origine du sprite : positions, rotations, images et coins des parties. L'ordre de dessin SHALL être conservé.

#### Scenario: Animation à deux parties

- **WHEN** une partie est dessinée 10 unités à droite de l'origine et que la direction est en miroir
- **THEN** elle est dessinée 10 unités à gauche, avec son image retournée

### Requirement: Édition d'un jeu de directions

L'éditeur SHALL permettre de créer un `.directionalAnim2d`, d'ajouter, modifier, ordonner et retirer ses directions, avec annulation et rétablissement. Il SHALL montrer un aperçu animé dont l'angle se règle.

#### Scenario: Aperçu

- **WHEN** l'utilisateur déplace le curseur d'angle pendant la lecture
- **THEN** l'aperçu change de direction sans revenir au début

#### Scenario: Erreur visible

- **WHEN** deux directions ont le même angle
- **THEN** l'éditeur signale l'erreur et nomme les deux directions
