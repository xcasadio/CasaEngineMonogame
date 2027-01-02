# Spec Delta

## Purpose

Permettre à un effet de particules de déclarer des valeurs nommées et typées, que ses modules lisent et que le jeu, une entité, un effet visuel ou une cutscene règlent.

## ADDED Requirements

### Requirement: Déclaration

Un effet SHALL pouvoir déclarer des paramètres de type `number`, `vector` ou `color`, chacun avec une valeur par défaut. Un nom MUST être unique et suivre la règle des paramètres de cutscene. Un `number` MAY avoir `min` et `max`, et toute valeur reçue MUST y être ramenée.

#### Scenario: Nom en double

- **WHEN** un fichier déclare deux fois `density`
- **THEN** le chargement est refusé avec le chemin du second

### Requirement: Lien d'un réglage

Un réglage de module SHALL pouvoir être multiplié par un paramètre, ou remplacé par lui s'il est simple et du même type. Un lien vers un paramètre absent, d'un type incompatible, ou sur un réglage qui n'en accepte pas MUST être refusé avec son chemin.

#### Scenario: Multiplier une plage

- **WHEN** une taille de 1 à 2 est liée en `multiply` à un paramètre qui vaut 3
- **THEN** chaque particule naît avec trois fois la taille qu'elle aurait eue, avec le même tirage

#### Scenario: Remplacer une courbe

- **WHEN** un lien `replace` vise une courbe
- **THEN** le fichier est refusé avec le chemin du lien

### Requirement: Moment de la lecture

Une valeur SHALL être lue au début de chaque pas. Un réglage de naissance MUST agir sur les seules particules nées ensuite ; un réglage de mise à jour MUST agir sur toutes les particules dès ce pas. Lire ou changer une valeur MUST ne rien allouer.

#### Scenario: Gravité changée en vol

- **WHEN** le jeu change le paramètre qui multiplie la gravité entre deux pas
- **THEN** toutes les particules vivantes suivent la nouvelle gravité au pas suivant

#### Scenario: Effet sans paramètre

- **WHEN** un effet ne déclare aucun paramètre
- **THEN** ses particules sont identiques au bit près à celles d'avant ce changement

### Requirement: Valeur d'une entité et du jeu

Un composant de particules SHALL pouvoir garder une valeur par paramètre, enregistrée avec l'entité. Le jeu SHALL pouvoir la changer, la lire et la rendre à sa valeur de départ. Une valeur MUST ne toucher ni l'asset ni une autre entité.

#### Scenario: Deux entités

- **WHEN** deux entités jouent le même effet et l'une met `density` à 2
- **THEN** l'autre garde la valeur par défaut

#### Scenario: Nom inconnu

- **WHEN** le jeu règle un nom que l'effet ne déclare pas
- **THEN** l'appel rend `false` et rien ne change

### Requirement: Valeur donnée par un effet visuel

Un élément `particles` d'un `.vfx` SHALL pouvoir donner à chaque paramètre de son `.particle` une constante ou un paramètre de l'effet visuel, composante par composante pour un vecteur ou une couleur. Un nom ou un type qui ne correspond pas MUST empêcher l'effet de démarrer, avec son chemin.

#### Scenario: Puissance transmise

- **WHEN** un jeu joue l'effet avec `power` à 2 et que `density` lit `power`
- **THEN** les particules de cet élément naissent avec `density` à 2

### Requirement: Valeur donnée par une cutscene

L'action `SetParticleParameter` SHALL mener un paramètre de type nombre du composant de particules d'une entité de sa valeur présente à une valeur donnée, selon le temps écoulé. La fin d'une lecture, quelle qu'en soit la cause, MUST donner aussitôt sa valeur finale à un changement commencé. Une action pas encore atteinte n'est pas appliquée. L'éditeur SHALL avertir, sans bloquer, d'une action non attendue dont la durée dépasse la fin de la séquence.

#### Scenario: Montée en deux secondes

- **WHEN** l'action mène `density` de 1 à 3 en 2 s
- **THEN** la valeur est 2 après 1 s, quelle que soit la cadence

#### Scenario: Cutscene passée

- **WHEN** le jeu arrête la lecture pendant cette montée
- **THEN** la valeur est 3 aussitôt

#### Scenario: Changement non attendu trop long

- **WHEN** une action non attendue dure plus que ce qui reste de la séquence
- **THEN** la validation de la cutscene donne un avertissement qui la nomme

#### Scenario: pas d'avertissement à tort

- **GIVEN** un changement non attendu plus long que la suite de la séquence
- **WHEN** la fin ne se connaît pas avant de jouer, ou une action suivante reprend le même paramètre de la même entité
- **THEN** la validation ne donne pas cet avertissement

### Requirement: Édition des paramètres

L'éditeur SHALL permettre d'ajouter, renommer, régler et retirer un paramètre, de lier un réglage et de donner une valeur à une entité, chaque action étant une entrée d'annulation. Retirer un paramètre lié MUST être refusé avec la liste des liens. Les mêmes actions SHALL exister à distance.

#### Scenario: Renommer

- **WHEN** l'auteur renomme un paramètre lu par deux modules, puis annule
- **THEN** les deux liens suivent le renommage, puis reviennent avec l'ancien nom en une seule annulation
