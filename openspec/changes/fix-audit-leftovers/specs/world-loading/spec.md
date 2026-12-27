# Spec Delta

## Purpose

Fixer quel monde est chargé quand plusieurs demandes se suivent avant la mise à jour suivante.

## ADDED Requirements

### Requirement: Dernier monde demandé

Le moteur SHALL charger le dernier monde demandé, donné par son nom ou par l'objet, et oublier toute demande antérieure encore en attente. Source : `CasaEngine/Framework/Application/GameManager.cs`.

#### Scenario: Un monde donné après un nom

- **WHEN** un nom de monde est en attente et un objet monde est ensuite demandé
- **THEN** seul l'objet monde est chargé, et aucun nom ne reste en attente
