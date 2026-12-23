## Purpose

Permettre à un projet de choisir les manettes qui pilotent ses menus, ou de les accepter toutes.

## ADDED Requirements

### Requirement: Choix des manettes de l'interface

Le moteur SHALL lire les manettes de l'interface dans la clé de projet `UIGamePads` : `"All"`, ou une liste non vide de numéros distincts de 1 à 4. Sans la clé, seule la première manette SHALL piloter l'interface. Une valeur invalide, ou la clé sans `UIInputMapping`, SHALL arrêter le démarrage avec un message qui nomme la clé.

#### Scenario: Projet sans la clé

- **WHEN** le projet n'a pas la clé et que la manette 2 presse le bouton de validation
- **THEN** rien ne se passe, et la clé n'est pas ajoutée à l'enregistrement du projet

#### Scenario: Numéro hors limites

- **WHEN** la clé vaut `[1, 5]`
- **THEN** le chargement échoue avec un message qui nomme la clé et la valeur

### Requirement: Navigation par toute manette choisie

Chaque action de la mise en correspondance de l'interface SHALL être lue sur chaque manette choisie, quel que soit le numéro de manette écrit dans l'action. Les entrées nommées par `input_commands` SHALL suivre la même règle. Une manette non choisie ne SHALL rien piloter.

#### Scenario: Toutes les manettes

- **WHEN** la clé vaut `"All"` et que la manette 3 presse Bas
- **THEN** le focus descend d'un élément

#### Scenario: Liste

- **WHEN** la clé vaut `[1, 2]` et que la manette 3 presse Bas
- **THEN** le focus ne bouge pas

#### Scenario: Entrée nommée

- **WHEN** la clé vaut `"All"` et que la manette 2 presse le bouton d'une entrée de `input_commands`
- **THEN** la commande liée est lancée une fois

### Requirement: Une action tenue par plusieurs manettes

Une action SHALL se déclencher quand elle passe de « tenue par aucune manette » à « tenue par une manette ». Une direction tenue SHALL se répéter à une seule cadence, celle de la mise en correspondance.

#### Scenario: Second appui pendant le premier

- **WHEN** la manette 1 tient le bouton de validation et que la manette 2 le presse
- **THEN** la validation n'est pas lancée une seconde fois

### Requirement: Manette branchée ou débranchée

Une manette choisie mais absente SHALL compter comme une manette au repos, sans erreur. Une fois branchée, elle SHALL piloter l'interface sans recharger l'écran.

#### Scenario: Débranchée pendant un appui

- **WHEN** la manette 2 est débranchée pendant qu'elle tient Bas
- **THEN** la répétition s'arrête

#### Scenario: Branchée pendant l'écran

- **WHEN** la manette 2 est branchée pendant qu'un écran est ouvert, puis presse Bas
- **THEN** le focus descend d'un élément
