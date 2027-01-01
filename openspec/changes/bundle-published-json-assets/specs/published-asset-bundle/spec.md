# Spec Delta

## Purpose

Publier moins de fichiers et charger un monde plus vite, sans changer les fichiers d'édition.

## ADDED Requirements

### Requirement: Petits assets réunis à la publication

La publication SHALL réunir les sprites, animations 2D, tile maps et tile sets du catalogue dans un seul fichier, sans modifier le projet. Un fichier que `Include` nomme MUST rester séparé. Deux publications du même projet MUST donner les mêmes octets.

#### Scenario: Jeu publié

- **WHEN** un projet avec des sprites est publié
- **THEN** le jeu les charge par leur identifiant ou leur nom comme avant, et leurs fichiers séparés ne sont pas dans `Game/`

### Requirement: Même résultat

Un asset lu dans le fichier réuni MUST être identique à celui lu dans son fichier séparé.

#### Scenario: Comparaison

- **WHEN** le même asset est chargé des deux façons
- **THEN** tous ses champs sont égaux

### Requirement: Fichier séparé prioritaire

Quand un asset existe aussi en fichier séparé à sa place normale, le jeu SHALL lire ce fichier.

#### Scenario: Correctif

- **WHEN** on ajoute un `.sprite` corrigé dans `Game/`
- **THEN** le jeu utilise le sprite corrigé

### Requirement: Fichier réuni abîmé

Un fichier réuni coupé, invalide ou d'une version inconnue SHALL arrêter le jeu au démarrage avec une erreur qui le nomme.

#### Scenario: Fichier coupé

- **WHEN** `assets.bundle` a perdu sa fin
- **THEN** l'erreur nomme ce fichier, avant le premier monde
