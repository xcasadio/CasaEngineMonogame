# Spec Delta

## Purpose

Décrire la courbe 3D générique du moteur : ses points de contrôle, son évaluation, sa longueur d'arc, les données libres qu'elle porte, et la façon dont elle signale ses changements à ceux qui la lisent.

## ADDED Requirements

### Requirement: Points de contrôle et segments

Une courbe SHALL porter une liste ordonnée de points de contrôle et être ouverte ou fermée. Avec N points (N au moins égal à 2), une courbe ouverte a N-1 segments et une courbe fermée en a N, le dernier reliant le dernier point au premier. Avec moins de deux points, une courbe est valide et n'a aucun segment.

#### Scenario: Courbe fermée

- **WHEN** une courbe fermée a 4 points
- **THEN** elle a 4 segments, et le segment 3 va du point 3 au point 0

#### Scenario: Courbe vide

- **WHEN** une courbe n'a aucun point ou un seul
- **THEN** elle a 0 segment et une longueur de 0, et demander une position sur elle est refusé par une erreur

#### Scenario: Valeur non finie

- **WHEN** un point reçoit une coordonnée NaN ou infinie
- **THEN** la modification est refusée par une erreur et la courbe ne change pas

### Requirement: Évaluation Catmull-Rom identique à MonoGame

En mode Catmull-Rom, la position au paramètre `t` d'un segment SHALL être, bit à bit, le résultat de `Vector3.CatmullRom` de MonoGame appelé avec le point précédent, les deux points du segment, le point suivant et `t` sans transformation.

#### Scenario: Courbe fermée échantillonnée

- **WHEN** chaque segment d'une courbe fermée est évalué à `i / (float)n` pour i de 0 à n-1
- **THEN** chaque composante a les mêmes bits que l'appel direct à `Vector3.CatmullRom` avec les voisins pris modulo le nombre de points

#### Scenario: Extrémité d'une courbe ouverte

- **WHEN** le premier ou le dernier segment d'une courbe ouverte est évalué
- **THEN** le voisin qui manque est remplacé par le point d'extrémité lui-même

### Requirement: Modes linéaire et Bézier

Une courbe SHALL proposer aussi un mode linéaire, où un segment est une droite, et un mode Bézier cubique, où chaque point porte une tangente d'entrée et une tangente de sortie exprimées comme des décalages depuis ce point. Les tangentes sont conservées dans les autres modes, sans effet sur la courbe.

#### Scenario: Segment de Bézier

- **WHEN** un segment de Bézier est évalué
- **THEN** la position suit la cubique dont les points sont le point de départ, le départ plus sa tangente de sortie, l'arrivée plus sa tangente d'entrée, et l'arrivée

#### Scenario: Changement de mode aller et retour

- **WHEN** une courbe de Bézier passe en linéaire puis revient en Bézier
- **THEN** ses tangentes et sa forme sont celles d'avant

### Requirement: Longueur d'arc

Une courbe SHALL donner sa longueur et convertir une distance parcourue en une position sur la courbe, et inversement. La mesure est une approximation par cordes, dans l'espace local de la courbe.

#### Scenario: Vitesse constante

- **WHEN** des distances régulièrement espacées sont converties en positions sur une courbe aux points irréguliers
- **THEN** les longueurs d'arc entre positions voisines sont égales à la tolérance documentée près

#### Scenario: Distance hors de la courbe

- **WHEN** la distance demandée est négative ou dépasse la longueur
- **THEN** elle est ramenée à l'extrémité sur une courbe ouverte, et reprise modulo la longueur sur une courbe fermée

### Requirement: Canaux nommés

Une courbe SHALL porter des canaux nommés, chacun avec une valeur par point de contrôle, une valeur par défaut et une interpolation (palier, linéaire ou Catmull-Rom). Un nom de canal est unique dans la courbe. Le moteur ne donne de sens à aucun nom.

#### Scenario: Lecture entre deux points

- **WHEN** un canal linéaire vaut 1 au point 0 et 3 au point 1
- **THEN** sa valeur au milieu du segment 0 est 2

#### Scenario: Point ajouté en fin de courbe ouverte

- **WHEN** un point est ajouté à la fin d'une courbe ouverte qui a déjà des points
- **THEN** chaque canal gagne une valeur, égale à celle de l'ancien dernier point

#### Scenario: Nom en double

- **WHEN** un canal est ajouté sous un nom déjà utilisé
- **THEN** l'ajout est refusé par une erreur qui nomme le canal

### Requirement: Plages nommées

Une courbe SHALL porter des plages nommées, chacune avec un début et une fin désignés par un segment et un paramètre. Plusieurs plages peuvent porter le même nom et se recouvrir. Sur une courbe fermée, une plage dont la fin précède le début passe par la jonction.

#### Scenario: Plage qui passe par la jonction

- **WHEN** une plage d'une courbe fermée va du segment 3 au segment 0
- **THEN** une position du segment 3 après le début et une position du segment 0 avant la fin sont dans la plage, et une position du segment 1 n'y est pas

### Requirement: Marqueurs nommés

Une courbe SHALL porter une liste ordonnée de marqueurs, chacun avec un nom, une position libre dans l'espace local de la courbe et une valeur. Un marqueur n'est attaché à aucun point : modifier les points ne le déplace pas. L'ordre et les doublons sont conservés.

#### Scenario: Marqueur hors de la courbe

- **WHEN** un marqueur est placé à une position qui n'est pas sur la courbe, puis un point est déplacé
- **THEN** la position et la valeur du marqueur gardent les mêmes bits

### Requirement: Données conservées quand les points changent

Quand un point est inséré ou retiré, une courbe SHALL garder les valeurs de canal avec leur point et déplacer les bornes des plages vers le segment qui correspond à leur ancienne place.

#### Scenario: Insertion avant une plage

- **WHEN** un point est inséré dans le segment 1 et une plage commence au segment 4
- **THEN** la plage commence au segment 5, au même paramètre

#### Scenario: Segment partagé

- **WHEN** un segment est partagé au paramètre 0,25 et une borne de plage s'y trouvait au paramètre 0,5
- **THEN** la borne passe sur la seconde moitié, au paramètre un tiers

#### Scenario: Plus aucun segment

- **WHEN** le retrait d'un point laisse moins de deux points
- **THEN** les plages sont retirées, et les canaux et les marqueurs restent

### Requirement: Révision

Une courbe SHALL exposer un numéro de révision qui augmente à chaque modification effective. Deux lectures de la même révision donnent le même contenu. Une modification qui ne change aucun bit ne change pas la révision et ne signale rien.

#### Scenario: Même valeur

- **WHEN** un point reçoit exactement la valeur qu'il a déjà
- **THEN** la révision ne change pas et aucun changement n'est signalé

#### Scenario: Lecture par scrutation

- **WHEN** un lecteur compare la révision une fois par mise à jour et que dix modifications ont eu lieu entre deux lectures
- **THEN** il voit un seul changement et lit le dernier contenu

### Requirement: Session d'édition

Une courbe SHALL permettre d'ouvrir une session d'édition, une seule à la fois. Pendant la session, la courbe se déclare en cours d'édition et chaque modification est signalée comme un aperçu. Hors session, chaque modification est signalée comme validée.

#### Scenario: Geste validé

- **WHEN** une session est ouverte, un point est déplacé trois fois, puis la session est validée
- **THEN** trois aperçus puis une validation sont signalés, la révision augmente aussi à la validation, et la courbe n'est plus en cours d'édition

#### Scenario: Geste annulé

- **WHEN** une session qui a modifié la courbe est annulée, ou libérée sans avoir été validée
- **THEN** la courbe reprend bit à bit son contenu d'avant la session, la révision augmente et une annulation est signalée

#### Scenario: Geste sans effet

- **WHEN** une session est ouverte puis fermée sans modification
- **THEN** la révision ne change pas et rien n'est signalé

#### Scenario: Deuxième session

- **WHEN** une session est demandée alors qu'une autre est ouverte
- **THEN** la demande est refusée par une erreur et la première session continue

### Requirement: Copie et comparaison exactes

Une courbe SHALL pouvoir être copiée, recevoir le contenu d'une autre en une seule modification, et être comparée bit à bit à une autre. Une copie ne partage rien avec son original.

#### Scenario: Retour à un état antérieur

- **WHEN** une copie prise avant une série de modifications est réappliquée à la courbe
- **THEN** la courbe est égale bit à bit à la copie, et un seul changement est signalé

#### Scenario: Zéro négatif

- **WHEN** deux courbes ne diffèrent que par une coordonnée 0 et une coordonnée -0
- **THEN** la comparaison les déclare différentes

### Requirement: Lecture sans allocation

L'évaluation d'une position, d'une direction, d'un canal ou d'une distance MUST n'allouer aucune mémoire une fois les tables de la révision courante construites.

#### Scenario: Suivi d'une courbe à chaque mise à jour

- **WHEN** une courbe inchangée est évaluée mille fois de suite après une première lecture
- **THEN** aucun octet n'est alloué
