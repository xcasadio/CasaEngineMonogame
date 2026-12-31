# ai-framework Specification

## Purpose

Fixer ce que le moteur offre pour l'IA : une seule voie par besoin, sans ancien code inutilisable à côté.

## Requirements

### Requirement: Ancien code d'IA retiré

L'assembly du moteur SHALL ne contenir aucun type des anciens algorithmes de décision, des graphes, de la recherche de chemin sur graphe, des anciennes conduites ni du routeur global de messages. Source : `CasaEngine/Framework/AI/`.

#### Scenario: Recherche des types retirés

- **WHEN** les types de l'assembly du moteur sont énumérés
- **THEN** aucun n'appartient à un espace de noms retiré ni ne porte le nom complet d'un type retiré

### Requirement: Services d'IA conservés

Le moteur SHALL garder les machines à états, le bus de messages du monde, la grille de navigation et les composants de navigation et de conduite, avec le même comportement. Source : `CasaEngine/Framework/AI/StateMachines/`, `Messaging/`, `Navigation/`.

#### Scenario: Chemin sur la grille

- **WHEN** un chemin est demandé à `GridPathfinder2D` sur une grille de navigation
- **THEN** le résultat est le même qu'avant la suppression

#### Scenario: Valeurs des messages

- **WHEN** un jeu utilise une valeur de `MessageType`
- **THEN** cette valeur est la même qu'avant la suppression
