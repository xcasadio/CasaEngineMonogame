# Spec Delta

## Purpose

Décrire le fichier `.spline` qui enregistre une courbe du moteur, les garanties de sa lecture et de son écriture, et le composant qui place cette courbe dans un monde.

## ADDED Requirements

### Requirement: Fichier `.spline`

Le moteur SHALL lire une courbe depuis un fichier JSON `.spline` qui porte son identifiant, son nom, son mode, son état ouvert ou fermé, ses points, et en option ses canaux, ses plages et ses marqueurs. Les tableaux optionnels absents valent des listes vides, et les tangentes absentes valent zéro.

#### Scenario: Fichier minimal

- **WHEN** un fichier ne porte que `id`, `name` et `points`
- **THEN** la courbe se charge ouverte, en mode Catmull-Rom, sans canal, plage ni marqueur

#### Scenario: Fichier catalogué

- **WHEN** un asset `.spline` du catalogue est acquis deux fois par son identifiant
- **THEN** les deux détenteurs lisent la même instance

### Requirement: Fichier invalide refusé avec son contexte

Le moteur SHALL refuser un fichier `.spline` invalide par une erreur qui nomme le fichier, l'élément et le champ. Sont invalides : un mode inconnu, un nombre absent ou non fini, un canal dont le nombre de valeurs diffère du nombre de points, un nom vide, un nom de canal en double, une borne de plage hors de la courbe.

#### Scenario: Valeurs de canal manquantes

- **WHEN** la courbe a 5 points et le canal `width` 4 valeurs
- **THEN** le chargement échoue avec une erreur qui nomme le fichier, le canal `width` et les deux nombres

#### Scenario: Nombre trop grand

- **WHEN** une coordonnée vaut `1e60`
- **THEN** le chargement échoue avec une erreur qui nomme le point et la coordonnée

### Requirement: Aller-retour exact

L'écriture puis la lecture d'un fichier `.spline` SHALL rendre chaque `float` avec les mêmes bits, zéro négatif et valeurs dénormalisées compris, quelle que soit la culture du système. Écrire deux fois la même courbe donne le même texte.

#### Scenario: Valeur qui échoue avec l'écriture habituelle

- **WHEN** une coordonnée a les bits `0x15AE43FD` (7,038531E-26)
- **THEN** elle est relue avec les bits `0x15AE43FD`, et non `0x15AE43FE`

#### Scenario: Réécriture

- **WHEN** un fichier écrit par le moteur est chargé puis enregistré sans modification
- **THEN** les deux textes sont identiques

### Requirement: Écriture réservée à l'outillage

Les services d'édition SHALL enregistrer un asset `.spline` par le même service que les autres assets. Le runtime ne propose aucune écriture de ce format.

#### Scenario: Enregistrement

- **WHEN** un outil enregistre une courbe par le service d'écriture des assets
- **THEN** le fichier est écrit et l'événement d'enregistrement porte l'identifiant de l'asset

### Requirement: Placement dans un monde

Un composant de scène SHALL placer un asset `.spline` dans un monde : il en garde l'identifiant dans le monde enregistré, tient l'asset tant qu'il est dans un monde, et applique sa propre transformation à la courbe. Il est proposé dans la liste des composants à ajouter, sans code d'éditeur propre.

#### Scenario: Monde enregistré et relu

- **WHEN** une entité qui porte le composant est enregistrée dans un monde, puis relue
- **THEN** le composant désigne le même asset et a la même transformation

#### Scenario: Position dans le monde

- **WHEN** le composant est déplacé et tourné
- **THEN** la position rendue dans l'espace du monde suit cette transformation, et les points de l'asset ne changent pas

#### Scenario: Asset introuvable

- **WHEN** le composant désigne un asset absent ou invalide
- **THEN** une seule erreur nomme l'entité et l'asset, le monde continue de se charger, et le composant n'a pas de courbe

### Requirement: Changements relayés par le composant

Le composant SHALL exposer une révision et un événement qui couvrent les changements de sa courbe et le remplacement de cette courbe par une autre. Tous les composants qui placent le même asset voient ses changements.

#### Scenario: Deux composants sur le même asset

- **WHEN** un point de l'asset est déplacé
- **THEN** la révision des deux composants augmente et leur événement est levé

#### Scenario: Asset remplacé

- **WHEN** le composant, dans un monde, reçoit l'identifiant d'un autre asset
- **THEN** il rend l'ancien, prend le nouveau et signale un changement

#### Scenario: Composant retiré du monde

- **WHEN** le composant est détaché, puis l'asset est modifié
- **THEN** le composant ne reçoit plus rien, et l'asset ne le garde pas en mémoire

### Requirement: Courbe propre à une instance

Le composant SHALL accepter une courbe fournie par code, qui prend le pas sur l'asset et n'est jamais enregistrée. Un jeu peut ainsi modifier sa courbe sans toucher à l'asset partagé.

#### Scenario: Copie modifiée en jeu

- **WHEN** un jeu donne au composant une copie de la courbe de l'asset, puis déplace un point de cette copie
- **THEN** le composant suit la copie, et l'asset et les autres composants ne changent pas
