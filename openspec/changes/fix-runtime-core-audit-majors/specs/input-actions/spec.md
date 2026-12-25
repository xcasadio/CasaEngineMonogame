# Spec Delta

## Purpose

Fixer quelles touches déclenchent une action pendant une saisie dans l'interface.

## ADDED Requirements

### Requirement: Clavier pris par l'interface

Une action lue par un joueur SHALL ignorer le clavier pris par l'interface, et garder ses boutons de manette. Source : `CasaEngine/Framework/Input/PlayerInput.cs`.

#### Scenario: Saisie de texte, manette branchée

- **WHEN** le joueur tape dans un champ la touche liée à une action
- **THEN** l'action ne part pas, et le bouton de manette la déclenche toujours

### Requirement: Liaison fausse nommée

Une liaison illisible SHALL donner une erreur avec l'action, la clé et la valeur. Source : `CasaEngine/Framework/Input/InputMapping.cs`.

#### Scenario: Touche inconnue

- **WHEN** une action désigne une touche qui n'existe pas
- **THEN** l'erreur nomme l'action, la clé et la valeur
