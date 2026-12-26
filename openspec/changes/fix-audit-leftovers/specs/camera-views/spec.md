# Spec Delta

## Purpose

Fixer la disposition des vues en écran partagé et la taille des cibles de rendu mises à l'échelle.

## ADDED Requirements

### Requirement: Limite de l'écran partagé

La disposition en écran partagé SHALL refuser plus de quatre vues par une erreur qui donne le nombre reçu et la limite, sans modifier aucune vue. Source : `ViewManager`, `SplitScreenLayout`.

#### Scenario: Cinq vues

- **WHEN** la disposition est demandée pour cinq vues
- **THEN** l'erreur nomme la limite de quatre et les cinq vues gardent leur zone

### Requirement: Échelle de rendu stable

La taille d'une cible de rendu mise à l'échelle SHALL être calculée depuis la taille demandée, jamais depuis la taille déjà réduite. Source : `RenderPipeline`, `RenderTargetSurface`.

#### Scenario: Plusieurs dessins à demi-échelle

- **WHEN** une vue de 800 sur 600 est dessinée dix fois à l'échelle 0,5
- **THEN** la cible mesure 400 sur 300 à chaque dessin

#### Scenario: Échelle 1

- **WHEN** une vue est dessinée à l'échelle 1
- **THEN** sa cible garde la taille demandée
