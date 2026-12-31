# scene-component-transform Specification

## Purpose

Décrire ce que rendent et écrivent les accesseurs de transformation du monde d'un composant de scène, pour qu'ils soient cohérents avec ses matrices du monde, sous un parent comme sans parent.

## Requirements

### Requirement: Orientation d'un composant sans parent

Un composant sans parent, dont l'entité n'a pas d'espace parent, SHALL rendre et écrire comme orientation du monde exactement son orientation locale, sans arrondi.

Source : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:133-166` avant ce changement (`:152-193` après).

#### Scenario: Racine d'une entité sans parent

- **WHEN** l'orientation du monde de la racine d'une entité sans parent est écrite à la valeur Q puis relue
- **THEN** la valeur relue est Q, bit à bit, et l'orientation locale est Q

### Requirement: Orientation du monde sous un parent

L'orientation du monde d'un composant qui a un parent, ou dont l'entité a un espace parent, SHALL être la rotation de sa matrice du monde sans échelle, en quaternion unitaire.

#### Scenario: Parent tourné

- **WHEN** un composant sans rotation locale est sous un parent tourné de 90 degrés autour de l'axe vertical
- **THEN** son orientation du monde est la rotation de 90 degrés autour de l'axe vertical, de norme 1

#### Scenario: Rotations qui ne commutent pas

- **WHEN** un composant tourné autour d'un axe horizontal est sous un parent tourné autour de l'axe vertical
- **THEN** son orientation du monde transforme chaque axe comme sa matrice du monde sans échelle

#### Scenario: Racine d'une entité enfant

- **WHEN** la racine d'une entité enfant est lue alors que l'entité parente est tournée
- **THEN** son orientation du monde compose la rotation de l'espace parent et la sienne

#### Scenario: Attache d'os

- **WHEN** l'orientation du monde d'une attache d'os qui suit la rotation de son os est lue
- **THEN** elle compose la rotation de l'os dans la pose courante et celle du maillage, et elle est la rotation de la matrice du monde sans échelle de l'attache

### Requirement: Écriture de l'orientation du monde sous un parent

Écrire l'orientation du monde d'un composant qui a un parent, ou dont l'entité a un espace parent, SHALL poser l'orientation locale telle que l'orientation du monde relue soit la valeur écrite, à la précision du calcul en simple précision, sans changer la position ni l'échelle locales.

#### Scenario: Écrire puis relire

- **WHEN** l'orientation du monde Q est écrite sur un composant sous un parent tourné, puis relue
- **THEN** la rotation relue est Q à la tolérance près (Q et -Q étant la même rotation)

#### Scenario: Quaternion non unitaire écrit

- **WHEN** un multiple non nul k·Q d'un quaternion unitaire Q est écrit sur un composant sous un parent
- **THEN** la rotation relue est Q à la tolérance près et l'orientation locale est unitaire

#### Scenario: Matrice du monde après écriture

- **WHEN** l'orientation du monde Q est écrite sur un composant sous un parent tourné
- **THEN** la rotation de sa matrice du monde sans échelle est Q à la tolérance près

### Requirement: Axes avant et haut

Les axes avant et haut du monde d'un composant SHALL être les axes avant et haut transformés par son orientation du monde.

#### Scenario: Avant sous un parent tourné

- **WHEN** un composant sans rotation locale est sous un parent tourné de 90 degrés autour de l'axe vertical
- **THEN** son axe avant est l'axe avant tourné de 90 degrés autour de l'axe vertical, de longueur 1

### Requirement: Lecture et écriture sans allocation

Lire et écrire l'orientation du monde d'un composant SHALL ne rien allouer.

#### Scenario: Lecture par image

- **WHEN** l'orientation du monde d'un composant sous un parent est lue et écrite à chaque image
- **THEN** aucune allocation n'est mesurée
