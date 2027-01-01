# collision-volumes Specification

## Purpose

Définir la rotation des volumes rectangles de collision : sens et centre, effet des miroirs et des retournements, et import depuis Tiled.

## Requirements

### Requirement: Rotation d'un volume rectangle
Le corps d'un volume rectangle SHALL être tourné de `Rotation` degrés, en sens horaire sur l'image dessinée, autour de son centre.

#### Scenario: Quart de tour
- **WHEN** un volume de 10 sur 4 pixels porte une rotation de 90
- **THEN** son corps couvre 4 pixels de large et 10 de haut, centré au même point

### Requirement: Miroirs et retournements
Un miroir ou un retournement simple SHALL inverser le sens de la rotation ; deux SHALL le conserver.

#### Scenario: Tuile retournée horizontalement
- **WHEN** la cellule porte FlipHorizontal et le volume une rotation de 30
- **THEN** le corps est l'image en miroir du corps non retourné

### Requirement: Import Tiled
L'import SHALL placer le volume d'un objet tourné là où Tiled le montre.

#### Scenario: Rectangle tourné de 90 degrés
- **WHEN** un objet en (2, 3), de 10 sur 4, porte `rotation` 90
- **THEN** le volume couvre x de -2 à 2 et y de 3 à 13

### Requirement: Rotation nulle inchangée
Un volume sans rotation SHALL donner les mêmes corps, la même fusion de rectangles et les mêmes dessins qu'avant, sauf sur un sprite statique en miroir ou tourné : un miroir avec volume levait une exception et donne maintenant un corps, et le contour de débogage d'exécution suit ce corps.

#### Scenario: Volume sans rotation
- **WHEN** `Rotation` vaut 0
- **THEN** pose et taille du corps sont celles d'avant

#### Scenario: Sprite statique en miroir
- **WHEN** un sprite statique d'échelle X négative porte un volume rectangle
- **THEN** son corps se construit et le contour de débogage coïncide avec lui
