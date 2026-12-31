## Purpose

Règles qui décident quelle police un texte de l'interface reçoit quand plusieurs polices bitmap sont chargées.

## ADDED Requirements

### Requirement: Libérer une police n'en retire pas une autre
Quand une police est libérée, une autre police encore utilisée de la même famille SHALL rester disponible pour les textes (source : `CasaEngine/Framework/UI/UIFontRegistry.cs`).

#### Scenario: Deux polices de même famille
- **WHEN** deux polices de même famille sont tenues et que l'une est libérée
- **THEN** les textes de cette famille utilisent l'autre

#### Scenario: Dernière police
- **WHEN** la dernière police de la famille est libérée
- **THEN** la famille n'est plus disponible
