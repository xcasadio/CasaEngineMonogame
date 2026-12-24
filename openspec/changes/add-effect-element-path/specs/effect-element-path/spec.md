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

### Requirement: Avance le long du chemin

La piste `path_progress` SHALL donner p, avec les lois de toutes les pistes. `path.speed` SHALL donner une durée égale à la distance au départ divisée par la vitesse. Les deux ensemble MUST être refusées.

Source : ADR-0411

#### Scenario: Vitesse constante

- **WHEN** la distance au départ est de 6 m et la vitesse de 12 m/s
- **THEN** l'élément arrive 0,5 s après son départ, à toute cadence

#### Scenario: Fin à l'arrivée

- **WHEN** `at_arrival` vaut `end`
- **THEN** l'élément se termine au premier pas où p atteint 1

#### Scenario: Points confondus

- **WHEN** les deux ancres sont au même point et qu'une vitesse est donnée
- **THEN** l'élément est arrivé dès son départ, sans valeur non finie

### Requirement: Arc et oscillation

`path.arc` SHALL écarter l'élément de la ligne de `4p(1 − p)` fois ses valeurs, en mètres, de côté et vers le haut. `path.wave` SHALL y ajouter une oscillation sinusoïdale à la fréquence donnée en hertz. Un arc, et une onde avec `taper`, MUST être nuls aux deux bouts.

Source : ADR-0411

#### Scenario: Sommet de l'arc

- **WHEN** `arc.up` vaut 2 et p vaut 0,5 entre deux points de même hauteur
- **THEN** l'élément est 2 m au-dessus de la ligne

### Requirement: Orientation le long du chemin

Avec `path.orient: along`, l'avant du modèle (`Vector3.Forward`, −Z) MUST suivre la tangente du chemin, arc compris. Quand la direction n'existe pas, la dernière orientation valide SHALL être gardée.

Source : ADR-0411

#### Scenario: Projectile en cloche

- **WHEN** un projectile suit un arc vers le haut
- **THEN** il pointe vers le haut au départ, à l'horizontale au sommet et vers le bas à l'arrivée

### Requirement: Format, horloge et coût du trajet

`path` ou `path_progress` sans `end_anchor`, une vitesse nulle ou négative, `along` avec `inherit_bone_rotation` ou `facing`, une ancre `camera` ou un `bone_walk` à l'arrivée, et ces clés dans une version inférieure à 12 SHALL être refusés avec leur chemin. Sur une horloge de rendu, la position MUST être interpolée comme celle des autres éléments. Un pas MUST n'allouer aucune mémoire.

Source : ADR-0411, ADR-0378

#### Scenario: Retour arrière

- **WHEN** l'aperçu rejoue l'effet jusqu'au même pas
- **THEN** l'élément est à la même position
