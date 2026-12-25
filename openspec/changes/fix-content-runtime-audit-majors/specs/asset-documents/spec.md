# Spec Delta

## Purpose

Fixer ce que l'éditeur dit d'un fichier illisible et ce que ses aperçus gardent en mémoire.

## ADDED Requirements

### Requirement: Fichier illisible expliqué

L'éditeur SHALL écrire un avertissement avec le fichier et la cause quand un matériau, un clip squelettique, un sprite, une animation 2D ou un effet de particules ne peut pas être ouvert. Source : `GameEditor`, `SpriteAssetInspectorPanel`, `Animation2dAssetInspectorPanel`, `ParticleAssetInspectorPanel`.

#### Scenario: Double-clic sur un fichier abîmé

- **WHEN** l'auteur ouvre un de ces fichiers dont le contenu est illisible
- **THEN** le journal donne le fichier et la cause

#### Scenario: Vignette impossible

- **WHEN** la vignette d'un sprite ou d'un effet ne peut pas être faite
- **THEN** un seul avertissement donne le fichier et la cause

#### Scenario: Modèle illisible pendant la recherche

- **WHEN** l'aperçu d'un clip rencontre un modèle illisible
- **THEN** un avertissement le nomme et la recherche continue

### Requirement: Textures rendues par les aperçus

Les aperçus de matériau et de sprite SHALL rendre les textures qu'ils n'affichent plus. Source : `MaterialPreviewViewport`, `EditorSpritePreviewComponent`.

#### Scenario: Aperçu fermé

- **WHEN** un aperçu a montré plusieurs réglages ou plusieurs sprites, puis est fermé
- **THEN** il ne garde aucune texture
