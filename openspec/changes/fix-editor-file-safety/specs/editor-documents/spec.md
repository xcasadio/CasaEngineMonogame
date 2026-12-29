# Spec Delta

## Purpose

Fixer dans quel fichier un écran d'UI ouvert s'enregistre.

## ADDED Requirements

### Requirement: Écran ouvert suivi par son identifiant

Un écran d'UI ouvert SHALL s'enregistrer dans le fichier que son asset a maintenant ; la suppression du fichier SHALL laisser l'onglet ouvert et faire refuser l'enregistrement avec un message. Source : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`.

#### Scenario: Écran renommé pendant l'édition

- **WHEN** l'écran ouvert est renommé, puis enregistré
- **THEN** le nouveau fichier est écrit et l'ancien n'est pas recréé

#### Scenario: Écran supprimé pendant l'édition

- **WHEN** l'écran ouvert est supprimé, puis enregistré
- **THEN** l'onglet reste ouvert, rien n'est écrit et un message le dit
