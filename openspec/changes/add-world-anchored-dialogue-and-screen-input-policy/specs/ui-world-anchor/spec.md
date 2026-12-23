# Spec Delta

## Purpose

Donner à tout écran de l'UI la position, sur le bureau de l'UI, d'un point du monde vu par une caméra, pour placer un élément d'écran au-dessus d'un objet du monde.

## ADDED Requirements

### Requirement: Projection d'un point du monde

Le moteur SHALL fournir la position sur le bureau de l'UI de la projection d'un point du monde par une caméra donnée, en tenant compte du viewport de la caméra, du décalage d'image de la caméra perspective et de la présentation à résolution virtuelle de la vue.

#### Scenario: Point au centre

- **WHEN** un point est sur l'axe de la caméra, sans décalage d'image
- **THEN** sa position est le centre de la zone de l'UI qui montre cette vue

#### Scenario: Décalage d'image

- **WHEN** la caméra a un décalage d'image non nul
- **THEN** la position suit le même décalage que l'image rendue

### Requirement: Point derrière la caméra

La projection SHALL signaler qu'il n'y a pas de position quand le point est derrière la caméra ou hors de ses plans proche et lointain.

#### Scenario: Derrière

- **WHEN** le point est derrière la caméra
- **THEN** la projection indique qu'aucune position n'est disponible

### Requirement: Projection sans allocation

Une projection SHALL ne rien allouer, pour être appelée à chaque image.

#### Scenario: Appel par image

- **WHEN** la projection est appelée à chaque mise à jour
- **THEN** aucune allocation n'est mesurée
