# Spec Delta

## Purpose

Fixer la recherche des tuiles cassables d'une carte qui utilise plusieurs tilesets.

## ADDED Requirements

### Requirement: Tuile cassable de chaque tileset

La collision d'une tuile SHALL chercher la tuile dans le tileset auquel elle appartient, pas seulement dans le premier. Source : `TileCollisionManager`, `TileMapComponent`.

#### Scenario: Second tileset

- **WHEN** une tuile cassable vient du second tileset de la carte et elle est touchée
- **THEN** elle est reconnue comme cassable
