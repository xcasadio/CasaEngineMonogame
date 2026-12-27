# Spec Delta

## Purpose

Fixer le décalage de profondeur des couches importées de Tiled.

## ADDED Requirements

### Requirement: Décalage sous le pas d'une passe

L'import Tiled SHALL donner aux couches des décalages de profondeur croissants et tous inférieurs à 1 ; jusqu'à dix couches, le pas SHALL rester 0,1. Source : `TiledMapImporter`.

#### Scenario: Douze couches

- **WHEN** une carte de douze couches est importée
- **THEN** les décalages sont croissants et le dernier est inférieur à 1

#### Scenario: Quatre couches

- **WHEN** une carte de quatre couches est importée
- **THEN** les décalages sont 0, 0,1, 0,2 et 0,3
