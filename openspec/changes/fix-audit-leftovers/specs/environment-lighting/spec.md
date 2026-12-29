# Spec Delta

## Purpose

Fixer l'espace de couleur annoncé aux shaders pour les cubemaps d'environnement.

## ADDED Requirements

### Requirement: Cubemap linéaire annoncé

L'environnement résolu SHALL annoncer si le cubemap du fond et celui des reflets sont linéaires, selon ADR-0106. Source : `EnvironmentResolver`.

#### Scenario: Ciel HDR

- **WHEN** un environnement utilise une image `.hdr`
- **THEN** les deux drapeaux sont vrais et aucun shader ne convertit l'image une seconde fois

#### Scenario: Ciel ordinaire

- **WHEN** un environnement utilise une image sRGB
- **THEN** les deux drapeaux sont faux
