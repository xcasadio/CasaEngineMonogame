# Spec Delta

## Purpose

Fixer la vie de l'historique d'un document quand son onglet est fermé.

## ADDED Requirements

### Requirement: Historique d'une animation 2D fermée

Fermer un document d'animation 2D SHALL retirer son historique d'annulation, comme pour les autres documents. Source : `CasaEngine.Editor/GameEditor.cs`.

#### Scenario: Fermeture puis réouverture

- **WHEN** une animation 2D est modifiée, fermée sans enregistrer, puis rouverte
- **THEN** elle n'est pas marquée modifiée et annuler ne rejoue rien de l'ancien onglet
