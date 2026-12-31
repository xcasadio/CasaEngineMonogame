# ai-navigation Specification

## Purpose

Fin d'un déplacement de navigation, vue par le jeu et par une cinématique, et suivi des obstacles évités par les agents.

## Requirements

### Requirement: Une navigation arrêtée est terminée
Quand le déplacement est annulé ou qu'aucun chemin n'existe, l'agent SHALL ne plus être en chemin, et une cinématique qui l'attend SHALL continuer (source : `CasaEngine/Framework/AI/Navigation/NavigationAgentComponent.cs`).

#### Scenario: Pilote annulé pendant une cinématique sans délai
- **WHEN** une cinématique attend l'arrivée et que le déplacement est annulé
- **THEN** l'action finit avec la raison « Cancelled »

#### Scenario: Aucun chemin
- **WHEN** la destination ne peut pas être atteinte
- **THEN** l'agent n'est plus en chemin et n'est pas dit arrivé

#### Scenario: Personnage retiré
- **WHEN** l'entité quitte le monde, ou que son pilote est retiré, pendant qu'une cinématique attend l'arrivée
- **THEN** l'action finit avec la raison « Cancelled »

### Requirement: La désactivation est une pause
Une navigation d'une entité désactivée SHALL attendre et MUST reprendre à la réactivation, comme `MoveTo` ; une cinématique qui l'attend attend aussi.

#### Scenario: Désactivé puis réactivé
- **WHEN** l'entité est désactivée pendant la marche puis réactivée
- **THEN** le personnage reprend et la cinématique finit à l'arrivée

### Requirement: Un obstacle est évité où il est
Un obstacle ou un mur déplacé SHALL être évité à sa nouvelle place dès la mise à jour suivante (source : `CasaEngine/Framework/AI/Navigation/UniformGridSteeringSpatialIndex.cs`).

#### Scenario: Caisse poussée
- **WHEN** une caisse est déplacée de 10 unités
- **THEN** les agents évitent la nouvelle place et passent par l'ancienne
