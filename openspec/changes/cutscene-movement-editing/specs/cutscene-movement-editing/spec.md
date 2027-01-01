# Spec Delta

## Purpose

Permettre de voir et de modifier les points et les clés d'un déplacement de cutscene dans l'Inspector, la timeline et l'aperçu, sans ouvrir le fichier et sans essais à l'aveugle.

## ADDED Requirements

### Requirement: FollowPath ajouté valide

L'éditeur SHALL créer une action FollowPath avec deux points, à 0 et 1 seconde, dont les positions diffèrent, de sorte qu'il ne manque que l'entité pour que l'action soit valide.

#### Scenario: Ajout depuis l'éditeur

- **WHEN** l'utilisateur ajoute un FollowPath puis choisit son entité
- **THEN** la validation ne signale aucune erreur sur cette action

#### Scenario: Partir du personnage

- **WHEN** l'utilisateur demande que le chemin parte de l'entité et que sa position au début de l'action est connue
- **THEN** tout le chemin est décalé pour que son premier point soit à cette position, en une entrée d'annulation

#### Scenario: Position de départ inconnue

- **WHEN** l'aperçu n'a pas encore joué le début de l'action
- **THEN** la commande est refusée, rien ne change, et le message dit d'amener l'aperçu au début de l'action

### Requirement: Points dans l'Inspector

L'Inspector SHALL montrer chaque point d'un FollowPath avec son heure, sa position et son événement facultatif, et permettre de les modifier, d'ajouter et de supprimer un point, chaque modification donnant une entrée d'annulation.

#### Scenario: Modifier une position

- **WHEN** l'utilisateur change la position du point 2
- **THEN** seul ce point change, et une seule annulation le rétablit

#### Scenario: Heure déjà prise ou hors ordre

- **WHEN** l'utilisateur donne au point 2 une heure qui n'est pas strictement entre celles des points 1 et 3
- **THEN** la valeur est refusée avec un message, et l'action ne change pas

#### Scenario: Dernier point restant

- **WHEN** l'action n'a plus qu'un point
- **THEN** sa suppression est refusée avec un message

#### Scenario: Fichier mal formé

- **WHEN** les points du fichier ont une erreur de format
- **THEN** leur édition est refusée avec cette erreur, et un enregistrement ne les efface pas sans l'avertissement existant

### Requirement: Clés dans la timeline

La timeline d'une cutscene SHALL pouvoir montrer, sous la ligne d'une entité, les points de ses FollowPath et les clés de ses AnimateTransform, à leur heure dans la cutscene ; un bouton SHALL masquer ou montrer ces lignes.

#### Scenario: Une ligne par sorte de clé

- **WHEN** une entité a un FollowPath et un AnimateTransform de position et de rotation
- **THEN** trois lignes de clés apparaissent sous la sienne : points, position, rotation

#### Scenario: Action répétée

- **WHEN** l'action est dans un Repeat
- **THEN** seules les clés du premier tour sont montrées et modifiables

#### Scenario: Choisir une clé

- **WHEN** l'utilisateur clique une clé
- **THEN** son action est choisie, et la même clé est choisie dans l'Inspector et dans l'aperçu

### Requirement: Glisser une clé

Glisser une clé de la timeline SHALL changer son heure et rien d'autre, alignée sur 1/60 s, sans passer ses voisines ni le début de l'action, en une entrée d'annulation au relâchement.

#### Scenario: Butée sur une voisine

- **WHEN** l'utilisateur glisse une clé au-delà de la suivante
- **THEN** la clé s'arrête avant elle et l'ordre des clés ne change pas

#### Scenario: Dernier point au-delà de la durée

- **WHEN** un FollowPath porte `seconds` et que son dernier point est glissé au-delà
- **THEN** `seconds` prend l'heure de ce point dans la même entrée d'annulation

#### Scenario: Bord droit de la barre

- **WHEN** l'utilisateur tire le bord droit de la barre d'un FollowPath avant son dernier point
- **THEN** le geste est refusé comme avant, et le message dit de déplacer le dernier point

### Requirement: Trajectoire dans l'aperçu

Quand un FollowPath, ou un AnimateTransform qui a une piste de position, est choisi, l'aperçu de la cutscene SHALL dessiner son trajet, ses points et des repères à intervalle de temps régulier, calculés comme le moteur les joue.

#### Scenario: Aucune action de trajet choisie

- **WHEN** l'action choisie n'a pas de trajet
- **THEN** l'aperçu ne dessine ni ligne ni poignée

#### Scenario: Vue par la caméra du monde

- **WHEN** l'aperçu montre la caméra du monde
- **THEN** ni ligne ni poignée n'est dessinée

#### Scenario: Pose de départ inconnue d'un AnimateTransform

- **WHEN** l'aperçu n'a pas encore joué le début de l'action
- **THEN** rien n'est dessiné à une place devinée, et un message propose d'aller au début de l'action

### Requirement: Déplacer un point dans l'aperçu

Glisser un point avec le gizmo de l'aperçu SHALL montrer le nouveau trajet pendant le geste sans rejouer la cutscene, puis la modifier en une seule entrée d'annulation au relâchement ; l'aperçu revient alors à la même heure.

#### Scenario: Relâcher

- **WHEN** l'utilisateur relâche le point après l'avoir déplacé pendant une pause à 1,5 s
- **THEN** la cutscene est rejouée une fois jusqu'à 1,5 s, en pause, et le point reste choisi

#### Scenario: Abandonner

- **WHEN** l'utilisateur appuie sur Échap pendant le geste
- **THEN** le document et l'historique sont ceux d'avant le geste

#### Scenario: Point d'un AnimateTransform

- **WHEN** l'utilisateur déplace un point d'un AnimateTransform dont les axes sont ceux de l'entité
- **THEN** le point suit le pointeur dans le monde, et la clé reçoit le décalage correspondant dans ces axes

#### Scenario: Valeur bornée ou annulée

- **WHEN** la piste de position a un minimum, un maximum ou un multiplicateur
- **THEN** ses points sont montrés sans pouvoir être déplacés, et un message dit de les modifier dans l'Inspector

### Requirement: Ajouter et supprimer dans l'aperçu

L'aperçu SHALL permettre d'ajouter un point d'un clic au sol, d'ajouter une clé à la tête de lecture sans changer la place du trajet à cet instant, et de supprimer le point choisi.

#### Scenario: Clic au sol

- **WHEN** le mode d'ajout est actif et que l'utilisateur clique une surface de l'aperçu
- **THEN** un point est ajouté après le dernier, l'entité posée sur cette surface, une seconde plus tard

#### Scenario: Aucune surface

- **WHEN** le clic ne rencontre ni surface ni grille à portée
- **THEN** aucun point n'est ajouté et un message le dit

#### Scenario: Clé à la tête de lecture

- **WHEN** l'utilisateur ajoute une clé alors que la tête de lecture est entre deux points
- **THEN** le nouveau point est sur le trajet, à cette heure, et il est choisi

#### Scenario: Tête de lecture hors de l'action

- **WHEN** la tête de lecture est avant le début ou après la fin de l'action
- **THEN** la commande est refusée avec un message

### Requirement: Choisir une entité dans l'aperçu

Cliquer une entité dans l'aperçu en pause SHALL choisir l'action qui la déplace à l'heure de la tête de lecture, à défaut la dernière avant elle, à défaut la première après ; un message SHALL le dire quand aucune action ne la déplace.

#### Scenario: Deux déplacements

- **WHEN** une entité a un FollowPath de 0 à 2 s et un autre de 3 à 5 s, et que la tête de lecture est à 4 s
- **THEN** un clic sur l'entité choisit le second

#### Scenario: Poignée devant l'entité

- **WHEN** le clic touche une poignée du trajet
- **THEN** la poignée est choisie, et non l'entité
