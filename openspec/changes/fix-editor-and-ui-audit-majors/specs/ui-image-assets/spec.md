# Spec Delta

## Purpose

Signaler une image d'interface qui ne se charge pas.

## ADDED Requirements

### Requirement: Image d'interface introuvable

Le moteur SHALL avertir une fois par nom quand une image d'interface ne se charge pas, avec la raison, et SHALL continuer sans elle. Source : `CasaUIAssetProvider.TryLoadTexture`.

#### Scenario: Deux demandes de la même image

- **WHEN** la même image absente est demandée deux fois
- **THEN** le journal contient un seul avertissement qui la nomme
