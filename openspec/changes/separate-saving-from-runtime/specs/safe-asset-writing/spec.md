# Spec Delta

## Purpose

Garantir qu'un enregistrement fait par l'éditeur ne laisse jamais un fichier du projet abîmé, et que tous les enregistrements suivent la même règle.

## ADDED Requirements

### Requirement: Un enregistrement interrompu ne coupe pas le fichier

L'éditeur SHALL écrire le nouveau contenu à côté du fichier, puis le mettre à sa place en une opération. Sont concernés les assets, le catalogue, le suivi des sources importées et le fichier de projet.

#### Scenario: Arrêt pendant l'écriture

- **WHEN** l'éditeur s'arrête pendant l'écriture du nouveau contenu
- **THEN** le fichier du projet garde son ancien contenu complet

#### Scenario: Fichier tenu par un autre programme

- **WHEN** le fichier ne peut pas être remplacé
- **THEN** l'enregistrement échoue avec le nom du fichier, l'ancien contenu reste et aucun fichier provisoire ne subsiste

#### Scenario: Fichier provisoire laissé par un arrêt

- **WHEN** un arrêt a laissé un fichier provisoire dans le projet
- **THEN** le Content Browser ne le montre pas et il n'entre pas dans le catalogue

### Requirement: Un enregistrement est annoncé

Tout enregistrement d'asset par l'éditeur SHALL être annoncé au reste de l'éditeur, qu'il vienne d'un panneau, d'une commande à distance ou d'une restauration. Un réimport de modèle, son annulation et son rétablissement SHALL recharger en une fois les assets changés, sans annonce par fichier. Comportement existant, confirmé par l'auteur le 2026-12-26, source : `CasaEngine.EditorServices/ModelReimport.cs`.

#### Scenario: Matériau créé à distance

- **WHEN** une commande à distance crée un matériau
- **THEN** l'éditeur reçoit la même annonce que pour un matériau enregistré depuis son panneau

#### Scenario: Réimport d'un modèle

- **WHEN** un réimport remplace plusieurs fichiers
- **THEN** l'éditeur recharge les assets changés une seule fois, après le dernier fichier, et aucune annonce n'est faite par fichier

#### Scenario: Échec

- **WHEN** l'enregistrement échoue
- **THEN** aucune annonce n'est faite

### Requirement: Un écran garde ce que l'éditeur ne connaît pas

L'enregistrement d'un écran SHALL garder les clés inconnues, la marque d'encodage et les fins de ligne de son fichier. Comportement existant (ADR-0435), source : `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenWorldAttachmentFileWriter.cs`.

#### Scenario: Clé inconnue

- **WHEN** l'auteur enregistre un écran dont le fichier contient une clé inconnue
- **THEN** la clé est encore dans le fichier
