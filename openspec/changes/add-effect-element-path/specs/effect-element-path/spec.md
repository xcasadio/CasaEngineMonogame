## ADDED Requirements

### Requirement: Trajet entre deux ancres

Un élément `mesh` ou `particles` SHALL accepter `end_anchor`, une seconde ancre. Il MUST être placé à `A + (B − A) × p`, A et B étant les positions courantes des deux ancres et p l'avance. Sans piste ni vitesse, p SHALL aller linéairement de 0 à 1 du début à la fin de l'élément.

Source : ADR-0411

#### Scenario: Cible mobile

- **WHEN** la cible se déplace pendant le trajet et que son ancre suit
- **THEN** l'élément arrive sur la position courante de la cible

#### Scenario: Centre d'un groupe

- **WHEN** `end_anchor` cite trois entités dans `targets`
- **THEN** l'élément arrive au centre de leurs racines

#### Scenario: Milieu de deux mains

- **WHEN** les deux ancres visent deux os de la même entité et que `path_progress` n'a qu'une clé, 0,5
- **THEN** l'élément reste au milieu des deux os pendant toute l'animation

#### Scenario: Ancre illisible au départ

- **WHEN** l'ancre d'arrivée ne peut pas être lue au départ de l'élément
- **THEN** l'élément n'est ni montré ni avancé jusqu'au premier pas où les deux ancres sont lues

### Requirement: Avance le long du chemin

La piste `path_progress` SHALL donner p, avec les lois de toutes les pistes. `path.speed` SHALL donner une durée égale à la distance au départ divisée par la vitesse. Les deux ensemble MUST être refusées.

Source : ADR-0411

#### Scenario: Vitesse constante

- **WHEN** la distance au départ est de 6 m et la vitesse de 12 m/s
- **THEN** l'élément est arrivé au premier pas à partir de 0,5 s après son départ

#### Scenario: Fin à l'arrivée

- **WHEN** `at_arrival` vaut `end`
- **THEN** l'élément se termine au premier pas où p atteint 1

#### Scenario: Points confondus

- **WHEN** les deux ancres sont au même point et qu'une vitesse est donnée
- **THEN** l'élément est arrivé dès son départ, sans valeur non finie

### Requirement: Dernière image d'un trajet

Au pas où un élément qui a un trajet se termine, sa racine MUST d'abord être placée à p évalué à cet instant, puis l'élément MUST être terminé. Sur une horloge de rendu, l'élément SHALL donc être dessiné jusqu'à cette position pendant le dernier intervalle.

Source : ADR-0411, ADR-0378

#### Scenario: Dernière image avant la fin

- **WHEN** un élément sans piste ni vitesse parcourt 6 m en 8 pas, sur une horloge de rendu
- **THEN** pendant l'intervalle qui suit le pas 7, il est dessiné entre 5,25 m et 6 m, et il atteint 6 m quand l'intervalle s'achève

#### Scenario: Dernière image avec une fin à l'arrivée

- **WHEN** `at_arrival` vaut `end` et que p atteint 1 à un pas
- **THEN** l'élément est dessiné jusqu'à la cible avant de disparaître

### Requirement: Arc et oscillation

`path.arc` SHALL écarter l'élément de la ligne de `4p(1 − p)` fois ses valeurs, en mètres, de côté et vers le haut. `path.wave` SHALL y ajouter une oscillation sinusoïdale à la fréquence donnée en hertz. Un arc, et une onde avec `taper`, MUST être nuls aux deux bouts.

Source : ADR-0411

#### Scenario: Sommet de l'arc

- **WHEN** `arc.up` vaut 2 et p vaut 0,5 entre deux points de même hauteur
- **THEN** l'élément est 2 m au-dessus de la ligne

#### Scenario: Monde Z en haut

- **WHEN** le haut du monde est Z et `arc.up` vaut 2
- **THEN** l'élément s'écarte selon Z

### Requirement: Orientation le long du chemin

Avec `path.orient: along`, l'avant du modèle (`Vector3.Forward`, −Z) MUST suivre la tangente du chemin, arc compris. Quand la direction n'existe pas, la dernière orientation valide SHALL être gardée.

Source : ADR-0411

#### Scenario: Projectile en cloche

- **WHEN** un projectile suit un arc vers le haut
- **THEN** il pointe vers le haut au départ, à l'horizontale au sommet et vers le bas à l'arrivée

### Requirement: Refus du trajet

`path` ou `path_progress` sans `end_anchor`, une vitesse nulle ou négative, `along` avec `inherit_bone_rotation` ou `facing`, une ancre `camera` ou un `bone_walk` à l'arrivée, et ces clés dans une version inférieure à 12 SHALL être refusés avec leur chemin. Les refus qui dépendent de `anchor` MUST aussi avoir lieu au lancement quand elle vient de l'action.

Source : ADR-0411

#### Scenario: Ancre de l'action

- **WHEN** l'action donne une ancre `camera` à un élément qui a un trajet
- **THEN** l'effet ne part pas et le message nomme l'élément

### Requirement: Horloge et coût du trajet

Sur une horloge de rendu, la position MUST être interpolée comme celle des autres éléments. Un pas MUST n'allouer aucune mémoire.

Source : ADR-0411, ADR-0378

#### Scenario: Retour arrière

- **WHEN** l'aperçu rejoue l'effet jusqu'au même pas
- **THEN** l'élément est à la même position
