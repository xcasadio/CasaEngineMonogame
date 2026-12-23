# Spec Delta

## Purpose

Permet de modeler une courbe du moteur directement dans la vue du monde et de régler ses canaux, ses plages et ses marqueurs dans l'inspecteur.

## ADDED Requirements

### Requirement: Points d'une courbe dans la vue

La vue SHALL afficher la courbe d'un composant de courbe sélectionné et une poignée par point de contrôle, à leur place dans le monde. Déplacer une poignée SHALL modifier ce point seulement.

#### Scenario: Composant déplacé et tourné

- **WHEN** le composant a une position, une rotation et une échelle non nulles
- **THEN** la poignée suit le pointeur et le point est enregistré dans le repère de la courbe

#### Scenario: Axe non touché

- **WHEN** un point est tiré sur un seul axe, sur un composant sans rotation ni échelle
- **THEN** les deux autres coordonnées du point gardent exactement leurs bits

#### Scenario: Composant sans courbe

- **WHEN** le composant ne désigne aucune courbe
- **THEN** aucune poignée n'est affichée et l'inspecteur le dit

#### Scenario: Échelle nulle

- **WHEN** le composant a une échelle nulle sur un axe
- **THEN** les poignées ne peuvent pas être tirées

### Requirement: Insérer, supprimer, ouvrir et fermer

L'outil SHALL insérer un point après le point sélectionné, supprimer le point sélectionné et ouvrir ou fermer la courbe. Chaque opération SHALL être une seule entrée d'annulation qui rend aussi les canaux et les plages d'avant.

#### Scenario: Insertion

- **WHEN** l'utilisateur insère un point après le point 3
- **THEN** le nouveau point est le point 4, sur la courbe entre les anciens points 3 et 4, et il est sélectionné

#### Scenario: Suppression annulée

- **WHEN** l'utilisateur supprime un point puis annule
- **THEN** le point, les canaux et les plages sont identiques au bit près à ceux d'avant

#### Scenario: Trop peu de points

- **WHEN** la suppression laisserait moins de deux points, ou moins de trois sur une courbe fermée
- **THEN** elle est refusée et la raison est affichée

#### Scenario: Fermeture

- **WHEN** l'utilisateur ferme une courbe ouverte
- **THEN** la vue montre le tronçon qui relie le dernier point au premier

### Requirement: Tangentes

L'outil SHALL afficher les poignées de tangente du point sélectionné quand la courbe est en Bézier, et MUST n'en afficher aucune dans les autres modes. Deux tangentes opposées au début du geste SHALL le rester.

#### Scenario: Catmull-Rom

- **WHEN** la courbe est en Catmull-Rom et qu'un point est sélectionné
- **THEN** aucune poignée de tangente n'est affichée

#### Scenario: Tangentes saisies

- **WHEN** la courbe est en Bézier et que l'utilisateur tire une tangente
- **THEN** le point ne bouge pas, la courbe change de forme et le geste donne une entrée

#### Scenario: Tangentes opposées

- **WHEN** les deux tangentes d'un point sont opposées et que l'utilisateur tire l'une d'elles
- **THEN** l'autre tourne pour rester opposée et garde sa longueur

#### Scenario: Passage en Bézier

- **WHEN** l'utilisateur passe en Bézier une courbe Catmull-Rom sans tangentes
- **THEN** la courbe garde sa forme et l'historique a une seule entrée de plus

### Requirement: Marqueurs

La vue SHALL afficher une poignée par marqueur de la courbe sélectionnée. L'inspecteur SHALL permettre de changer le nom, la position et la valeur d'un marqueur, d'en ajouter et d'en supprimer. L'ordre des autres marqueurs MUST être conservé.

#### Scenario: Déplacer un marqueur

- **WHEN** l'utilisateur tire un marqueur
- **THEN** seule sa position change, les points de la courbe restent identiques et le geste donne une entrée

#### Scenario: Insérer un marqueur

- **WHEN** l'utilisateur insère un marqueur après le marqueur 2
- **THEN** le nouveau marqueur est le marqueur 3 et les suivants gardent leur ordre

### Requirement: Canaux dans l'inspecteur

L'inspecteur SHALL lister les canaux de la courbe et permettre de modifier leur valeur à chaque point, d'ajouter et de supprimer un canal. Chaque champ validé SHALL être une entrée d'annulation. Une valeur refusée MUST laisser la courbe inchangée.

#### Scenario: Modifier une largeur

- **WHEN** l'utilisateur change une valeur du canal `width`
- **THEN** la courbe reçoit une seule modification validée et Ctrl+Z rend l'ancienne valeur

#### Scenario: Valeur non valable

- **WHEN** l'utilisateur saisit une valeur que la courbe refuse
- **THEN** la courbe reste inchangée et le champ signale l'erreur

### Requirement: Plages dans l'inspecteur

L'inspecteur SHALL lister les plages nommées et permettre de changer leur début, leur fin et leur nom, d'en ajouter et d'en supprimer. La vue SHALL tracer les plages dans une autre couleur.

#### Scenario: Modifier un tunnel

- **WHEN** l'utilisateur change la fin d'une plage `tunnel`
- **THEN** la partie colorée de la courbe change dans la vue et l'historique a une entrée de plus

### Requirement: Courbe partagée

L'inspecteur SHALL indiquer combien de composants du monde utilisent la courbe. Une modification SHALL apparaître dans tous ces composants. Hors du document du monde, la courbe MUST être en lecture seule.

#### Scenario: Deux composants

- **WHEN** deux composants du monde utilisent la même courbe et qu'un point est tiré sur l'un
- **THEN** l'autre montre la même modification et l'inspecteur annonce deux utilisations

#### Scenario: Éditeur d'entité

- **WHEN** la courbe est montrée dans l'éditeur d'un asset d'entité
- **THEN** ses champs sont en lecture seule et un message dit de l'éditer depuis un monde
