# Spec Delta

## Purpose

Fixer quelles touches et quels clics déclenchent une action pendant que l'interface s'en sert.

## ADDED Requirements

### Requirement: Clavier et souris pris par l'interface

Une action lue par un joueur SHALL ignorer le clavier et la souris pris par l'interface, et garder ses boutons de manette. Source : `CasaEngine/Framework/Input/PlayerInput.cs`.

#### Scenario: Saisie de texte, manette branchée

- **WHEN** le joueur tape dans un champ la touche liée à une action
- **THEN** l'action ne part pas, et le bouton de manette la déclenche toujours

#### Scenario: Clic sur un bouton de l'interface

- **WHEN** le joueur clique sur l'interface avec un bouton de souris lié à une action
- **THEN** l'action ne part pas

#### Scenario: Clic hors de l'interface

- **WHEN** le joueur clique dans la vue, hors de l'interface
- **THEN** l'action part

### Requirement: Liaison fausse nommée

Une liaison illisible SHALL donner une erreur avec l'action, la clé et la valeur. Source : `CasaEngine/Framework/Input/InputMapping.cs`.

#### Scenario: Touche inconnue

- **WHEN** une action désigne une touche qui n'existe pas
- **THEN** l'erreur nomme l'action, la clé et la valeur
