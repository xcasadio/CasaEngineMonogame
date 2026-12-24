# Spec Delta

## Purpose

Faire suivre à des composants et à des entités un os d'un modèle à squelette animé, dans la pose courante, sans recopie de la position par le code de jeu ; chaque canal (position, rotation, échelle) peut venir de l'os, du modèle ou du repère du monde.

## ADDED Requirements

### Requirement: Rotation dans le repère du monde

Le composant d'attache SHALL offrir un réglage de rotation « dans le repère du monde », faux par défaut. Quand il est vrai, la rotation du monde de l'attache SHALL être sa rotation locale, sans rotation de l'os, du modèle, ni d'aucun parent du modèle ou de son entité.

#### Scenario: Personnage qui tourne

- **WHEN** l'attache a la rotation du monde, une rotation locale identité, et que l'entité du modèle tourne autour de l'axe vertical
- **THEN** la rotation du monde de l'attache reste l'identité et sa position suit l'os

#### Scenario: Rotation locale choisie

- **WHEN** l'attache a la rotation du monde et une rotation locale R
- **THEN** sa rotation du monde est R, quelle que soit la pose du modèle et l'orientation de son entité

### Requirement: Échelle dans le repère du monde

Le composant d'attache SHALL offrir un réglage d'échelle « dans le repère du monde », faux par défaut. Quand il est vrai, l'échelle du monde de l'attache SHALL être son échelle locale, sans échelle de l'os, du modèle, ni d'aucun parent.

#### Scenario: Modèle mis à l'échelle

- **WHEN** l'attache a l'échelle du monde, une échelle locale de 1, et que le modèle a une échelle de 0,01
- **THEN** l'échelle du monde de l'attache est 1 et ce qui est dessous n'est pas réduit

### Requirement: Position de l'attache sous la règle du monde

Sous la règle du monde de la rotation ou de l'échelle, la position du monde de l'attache SHALL rester celle qu'elle a sans cette règle : l'os dans la pose courante, placé par le modèle, avec le décalage local appliqué selon les canaux suivis.

#### Scenario: Même position avec ou sans la règle

- **WHEN** deux attaches identiques sur le même os, l'une avec la rotation et l'échelle du monde, l'autre sans, sont lues dans la même pose
- **THEN** leurs positions du monde sont égales

### Requirement: Canaux suivis sous la règle du monde

Un canal placé dans le repère du monde SHALL ignorer son réglage de suivi pour la rotation ou l'échelle de l'attache ; ce réglage SHALL rester la règle du repère où s'applique le décalage local.

#### Scenario: Rotation du monde et rotation de l'os suivie

- **WHEN** la rotation suit l'os et est placée dans le repère du monde, et que l'attache a un décalage local non nul
- **THEN** le décalage s'applique dans le repère de l'os et la rotation du monde de l'attache est sa rotation locale

### Requirement: Ce qui est sous une attache du monde la suit

Un composant enfant et une entité enfant attachée SHALL se placer dans le repère de l'attache, règle du monde comprise, comme sous toute autre attache.

#### Scenario: Sprite d'une entité enfant

- **WHEN** une entité enfant nomme une attache qui a la rotation et l'échelle du monde, et que sa racine a un décalage local D et une rotation locale R
- **THEN** la racine est à la position de l'attache plus D exprimé dans les axes du monde, avec la rotation du monde R, quand le personnage tourne

### Requirement: Fichiers existants inchangés

Les clés des deux réglages SHALL être optionnelles ; leur absence SHALL donner faux et le placement d'avant ce changement. L'écriture SHALL produire les deux clés, comme les autres propriétés sérialisées du composant.

#### Scenario: Monde existant

- **WHEN** un monde écrit avant ce changement est chargé
- **THEN** chaque attache se place comme avant, à la même position, rotation et échelle

#### Scenario: Aller-retour

- **WHEN** une attache avec la rotation du monde est écrite par l'éditeur puis relue
- **THEN** la règle est relue à l'identique

### Requirement: Lecture sans allocation sous la règle du monde

Le calcul des matrices du monde d'une attache SHALL ne rien allouer, règle du monde comprise.

#### Scenario: Lecture par image

- **WHEN** les matrices du monde d'une attache du monde sont lues à chaque image
- **THEN** aucune allocation n'est mesurée
