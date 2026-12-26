# Spec Delta

## Purpose

Décrit comment lire l'état des entités, des scripts, des cutscenes et de l'interface d'un jeu en marche.

## ADDED Requirements

### Requirement: Entités du jeu en marche

L'inspecteur SHALL montrer l'arbre des entités du monde en cours, avec une recherche, et les valeurs des composants de l'entité choisie. Une entité supprimée par le jeu SHALL quitter l'inspecteur sans erreur. Fermé, l'inspecteur MUST NOT parcourir le monde.

#### Scenario: Entité détruite

- **WHEN** l'entité choisie est détruite par le jeu
- **THEN** le choix se vide et l'inspecteur reste utilisable

#### Scenario: Changement de monde

- **WHEN** le jeu change de monde
- **THEN** l'arbre montre le nouveau monde, et l'ancien n'est plus retenu en mémoire

### Requirement: Choix dans l'image

L'utilisateur SHALL pouvoir cliquer dans l'image pour choisir l'entité la plus proche sous la souris. Ce clic MUST NOT parvenir au jeu.

#### Scenario: Deux objets alignés

- **WHEN** deux objets sont sous la souris
- **THEN** le plus proche de la caméra affichée est choisi

### Requirement: Lecture à distance d'un jeu seul

Un jeu seul SHALL répondre à `world.entities` et `entity.get` avec la même forme que l'éditeur.

#### Scenario: Agent sur un jeu seul

- **WHEN** un agent demande une entité d'un jeu seul en pause
- **THEN** il reçoit ses composants et leurs valeurs du moment

### Requirement: Valeur changée en jeu

Si l'auteur retient cette possibilité, une valeur changée pendant la partie SHALL agir sur le jeu en marche seulement. Elle MUST NOT modifier le monde édité, un fichier ou l'historique de l'éditeur. Les propriétés modifiables SHALL être celles de l'éditeur.

#### Scenario: Fin du Play

- **WHEN** une vitesse est changée pendant le Play, puis le Play s'arrête
- **THEN** le monde édité a sa valeur d'origine et n'est pas marqué comme modifié

### Requirement: État au-dessus de l'entité

L'utilisateur SHALL pouvoir afficher au-dessus de l'entité choisie l'état de son contrôleur et de son animation. Une information absente SHALL être omise.

#### Scenario: Personnage qui saute

- **WHEN** le personnage choisi quitte le sol
- **THEN** le texte passe de « grounded » à l'état du saut

### Requirement: Scripts et cutscenes en cours

L'outil SHALL donner les coroutines en cours, ce qu'elles attendent, et l'état de la cutscene. Il MUST NOT rien calculer tant que personne ne lit.

#### Scenario: Coroutine en attente

- **WHEN** une coroutine attend deux secondes
- **THEN** elle figure dans la liste avec son attente

### Requirement: Inspecteur d'interface

L'utilisateur SHALL pouvoir pointer un élément de l'interface du jeu et lire son nom, sa zone, son état et l'origine de ses valeurs. L'élément qui a le focus SHALL être indiqué. Le menu des outils MUST NOT s'inspecter lui-même.

#### Scenario: Bouton du jeu

- **WHEN** la souris est sur un bouton du jeu, inspecteur d'interface allumé
- **THEN** sa zone est encadrée et l'origine de sa couleur est donnée

#### Scenario: Menu des outils

- **WHEN** la souris est sur le menu des outils
- **THEN** aucun élément n'est désigné
