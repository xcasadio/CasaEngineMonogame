# Spec Delta

## Purpose

Décrit ce que montrent la hiérarchie d'un monde et celle d'un asset d'entité quand des entités entrent, sortent ou changent de nom, dans l'éditeur et pendant le Play.

## ADDED Requirements

### Requirement: Seules les lignes concernées changent

Quand des entités entrent, sortent, changent de nom ou de visibilité, les hiérarchies SHALL ne changer que les lignes de ces entités et, avec un filtre, celles de leurs parents. Le travail du panneau MUST NOT reconstruire les autres lignes, pendant le Play non plus.

#### Scenario: Une entité ajoutée à un grand monde

- **WHEN** une entité entre dans un monde de 1 000 entités
- **THEN** une seule ligne est construite, et les autres lignes restent les mêmes

#### Scenario: Une entité brève pendant le Play

- **WHEN** le jeu crée puis détruit une entité entre deux mises à jour de la hiérarchie
- **THEN** aucune ligne n'est construite

#### Scenario: Un nom changé

- **WHEN** une entité change de nom
- **THEN** sa ligne montre le nouveau nom et aucune ligne n'est construite

### Requirement: Ordre du monde

Les lignes SHALL suivre l'ordre des entités du monde et des enfants de chaque entité, avec ou sans filtre.

#### Scenario: Suppression annulée

- **WHEN** l'utilisateur supprime une entité puis annule
- **THEN** sa ligne revient à la fin de la liste de son parent, à la place que le monde lui donne

#### Scenario: Entité trouvée par le filtre

- **WHEN** un filtre est actif et une entité du milieu du monde prend un nom qui lui correspond
- **THEN** sa ligne apparaît entre celles qui la précèdent et la suivent dans le monde

### Requirement: Ce que l'utilisateur avait sous les yeux reste

Un changement d'autres entités SHALL garder la sélection, les nœuds ouverts ou fermés, le filtre et la position de défilement.

#### Scenario: Changement ailleurs

- **WHEN** une entité est choisie, un nœud est ouvert, la liste est défilée, et une autre entité entre
- **THEN** la sélection, le nœud ouvert et la position de défilement ne changent pas

#### Scenario: L'entité choisie part

- **WHEN** l'entité choisie dans la hiérarchie sort du monde
- **THEN** la hiérarchie n'a plus de sélection

### Requirement: Hiérarchie d'un asset d'entité

La hiérarchie d'un asset d'entité SHALL suivre les mêmes règles. Une commande annulable qui ne change pas l'arbre MUST NOT construire de ligne.

#### Scenario: Propriété modifiée

- **WHEN** l'utilisateur change une propriété d'un composant dans un document d'entité
- **THEN** aucune ligne de la hiérarchie n'est construite

### Requirement: Reconstruction complète

La hiérarchie du monde SHALL être reconstruite en entier quand un autre monde est montré, quand le monde est vidé, quand le texte du filtre change et quand l'utilisateur demande Refresh.

#### Scenario: Début du Play

- **WHEN** le Play montre le monde du jeu
- **THEN** la hiérarchie montre ce monde, puis suit ses entités ligne par ligne
