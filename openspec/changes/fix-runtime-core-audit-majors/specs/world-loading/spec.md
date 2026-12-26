# Spec Delta

## Purpose

Fixer ce qui arrive quand le monde demandé n'existe pas.

## ADDED Requirements

### Requirement: Monde introuvable

Le moteur SHALL lever une erreur qui nomme le monde introuvable, sans vider le monde courant et sans garder le nom en attente. Source : `CasaEngine/Framework/Application/GameManager.cs`.

#### Scenario: Nom mal écrit

- **WHEN** un nom absent du catalogue est demandé
- **THEN** une erreur le nomme, le monde courant garde son contenu et la mise à jour suivante ne répète pas l'erreur
