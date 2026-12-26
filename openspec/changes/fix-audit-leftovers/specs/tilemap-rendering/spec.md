# Spec Delta

## Purpose

Fixer le dessin des tuiles automatiques dans un calque à tri dynamique.

## ADDED Requirements

### Requirement: Tuile automatique dans un calque trié

Une tuile automatique dans un calque à tri dynamique SHALL ne lever aucune exception au dessin. Elle est ignorée, avec un seul avertissement par composant. Source : `TileMapComponent`, `AutoTile`.

#### Scenario: Plusieurs dessins

- **WHEN** un calque à tri dynamique contient une tuile automatique et une tuile simple, et il est dessiné dix fois
- **THEN** la tuile simple est dessinée, aucune exception n'est levée et un seul avertissement est écrit
