# Spec Delta

## Purpose

Fixer les réglages d'un mur et d'un agent que l'auteur modifie dans l'inspecteur.

## ADDED Requirements

### Requirement: Réglages d'un mur et d'un agent modifiables

L'inspecteur SHALL montrer les extrémités d'un mur, les réglages d'un agent de déplacement et la requête d'un agent de navigation ; chaque modification SHALL s'annuler en une fois et être enregistrée. Source : `CasaEngine.Editor/Runtime/EditorPropertyRules.cs`, `CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs`.

#### Scenario: Extrémité d'un mur

- **WHEN** l'auteur change la fin d'un mur, enregistre et recharge le monde
- **THEN** le mur garde la nouvelle fin

#### Scenario: Annulation

- **WHEN** l'auteur change la vitesse maximale d'un agent puis annule une fois
- **THEN** l'ancienne vitesse revient, dans l'agent et dans l'inspecteur
