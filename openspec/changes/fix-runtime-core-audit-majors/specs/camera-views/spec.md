# Spec Delta

## Purpose

Fixer le coût de l'affichage de mise au point.

## ADDED Requirements

### Requirement: Textes de mise au point

L'affichage de mise au point SHALL refaire ses textes deux fois par seconde, et ne rien allouer entre deux. Source : `CasaEngine/Framework/Rendering/DebugOverlay.cs`.

#### Scenario: Entre deux rafraîchissements

- **WHEN** plusieurs images sont dessinées en moins d'une demi-seconde
- **THEN** les mêmes textes sont réutilisés
