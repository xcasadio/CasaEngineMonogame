# Spec Delta

## Purpose

Animer une région de la texture d'un maillage de modèle à squelette par une suite d'images rangées dans la même texture, avec une durée par image et une attente aléatoire en secondes, sans écrire dans la texture.

## ADDED Requirements

### Requirement: Déclaration d'un flipbook de région

Un modèle à squelette SHALL accepter, par maillage désigné par le nom de sa texture, un flipbook fait d'un rectangle source et d'une liste d'images, chacune un rectangle de même taille dans la même texture et une durée strictement positive en secondes. Un modèle sans flipbook SHALL se dessiner comme avant.

#### Scenario: Monde existant

- **WHEN** un monde écrit avant ce changement est chargé
- **THEN** ses modèles à squelette se dessinent à l'identique

#### Scenario: Données invalides

- **WHEN** un flipbook n'a aucune image, a une durée nulle ou négative, ou une image d'une autre taille que le rectangle source
- **THEN** le chargement échoue avec une erreur qui nomme le composant, la texture et le champ fautif

#### Scenario: Texture inconnue

- **WHEN** le nom de texture d'un flipbook ne désigne aucun maillage du modèle
- **THEN** le chargement échoue avec une erreur qui nomme le composant et la texture

### Requirement: Image montrée dans la région

Pendant qu'une image est courante, les points du maillage dont les coordonnées de texture tombent dans le rectangle source SHALL montrer le contenu du rectangle de cette image ; les autres points SHALL montrer la texture inchangée.

#### Scenario: Deuxième image

- **WHEN** la deuxième image est courante
- **THEN** la région montre le contenu du rectangle de la deuxième image, et le reste de la texture ne change pas

### Requirement: Avance par le temps

Le flipbook SHALL passer d'une image à la suivante quand la durée de l'image courante est écoulée, selon le temps du monde de son composant (échelle de temps comprise) ; l'image courante à un instant donné SHALL ne pas dépendre de la cadence des mises à jour.

#### Scenario: Durées par image

- **WHEN** trois images durent 0,1, 0,2 et 0,1 seconde et que 0,25 seconde s'est écoulée depuis le départ
- **THEN** la deuxième image est courante

#### Scenario: Cadence

- **WHEN** le même flipbook avance avec des mises à jour de 1/30 puis de 1/144 de seconde
- **THEN** l'image courante est la même aux mêmes instants

### Requirement: Fin de la suite

En mode `Once`, le flipbook SHALL garder la dernière image après sa durée. En mode `Loop`, il SHALL garder la dernière image pendant une attente tirée uniformément entre un minimum et un maximum en secondes (0 et 0 par défaut), puis repartir de la première.

#### Scenario: Attente aléatoire

- **WHEN** un flipbook en `Loop` a une attente entre 1 et 3 secondes
- **THEN** la dernière image reste entre 1 et 3 secondes après sa propre durée, puis la première image revient

#### Scenario: Graine fixée

- **WHEN** deux composants ont la même graine et avancent du même temps
- **THEN** leurs attentes tirées sont identiques

### Requirement: État par instance

Chaque composant SHALL porter son propre état de flipbook : deux instances d'un même modèle SHALL pouvoir montrer des images différentes au même instant.

#### Scenario: Deux personnages

- **WHEN** deux entités utilisent le même modèle avec des graines différentes
- **THEN** leurs attentes sont tirées indépendamment

### Requirement: Contrôle par le jeu

Le jeu SHALL pouvoir démarrer, arrêter et remettre au début un flipbook d'un composant, et lire son image courante.

#### Scenario: Remise au début

- **WHEN** le jeu remet un flipbook au début
- **THEN** la première image est courante à la mise à jour suivante et son temps repart de zéro

### Requirement: Aucune écriture dans la texture

Le flipbook SHALL ne jamais modifier la texture : une texture partagée par d'autres modèles SHALL rester inchangée pour eux.

#### Scenario: Texture partagée

- **WHEN** deux modèles partagent une texture et qu'un seul a un flipbook
- **THEN** l'autre modèle montre la texture d'origine dans la région
