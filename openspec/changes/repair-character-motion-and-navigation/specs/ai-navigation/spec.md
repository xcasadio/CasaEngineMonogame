## Purpose

Fin d'un déplacement de navigation, vue par le jeu et par une cinématique, et suivi des obstacles évités par les agents.

## ADDED Requirements

### Requirement: Une navigation arrêtée est terminée
Quand le déplacement est annulé ou qu'aucun chemin n'existe, l'agent SHALL ne plus être en chemin, et une cinématique qui l'attend SHALL continuer (source : `CasaEngine/Framework/AI/Navigation/NavigationAgentComponent.cs`).

#### Scenario: Pilote annulé pendant une cinématique sans délai
- **WHEN** une cinématique attend l'arrivée et que le déplacement est annulé
- **THEN** l'action finit avec la raison « Cancelled »

#### Scenario: Aucun chemin
- **WHEN** la destination ne peut pas être atteinte
- **THEN** l'agent n'est plus en chemin et n'est pas dit arrivé

### Requirement: Un obstacle est évité où il est
Un obstacle ou un mur déplacé SHALL être évité à sa nouvelle place dès la mise à jour suivante (source : `CasaEngine/Framework/AI/Navigation/UniformGridSteeringSpatialIndex.cs`).

#### Scenario: Caisse poussée
- **WHEN** une caisse est déplacée de 10 unités
- **THEN** les agents évitent la nouvelle place et passent par l'ancienne
