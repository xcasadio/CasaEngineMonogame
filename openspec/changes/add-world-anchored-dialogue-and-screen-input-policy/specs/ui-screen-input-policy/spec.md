# Spec Delta

## Purpose

Permettre à n'importe quel écran de la pile de l'UI, écrit en code ou piloté par les données, de suspendre la navigation et de choisir les directions qui naviguent quand il est au sommet.

## ADDED Requirements

### Requirement: Suspension déclarée par l'écran du sommet

Le moteur SHALL suspendre la navigation de l'UI (clavier, manette et souris) tant que l'écran au sommet de la pile déclare une suspension, qu'il soit piloté par les données ou écrit en code.

#### Scenario: Écran écrit en code

- **WHEN** un écran écrit en code au sommet déclare une suspension et que le joueur valide
- **THEN** aucune commande n'est déclenchée et un clic ne déplace pas le focus

#### Scenario: Fin de la suspension

- **WHEN** l'écran cesse de déclarer la suspension
- **THEN** une entrée tenue pendant la suspension n'agit qu'après avoir été relâchée, comme pour un écran piloté par les données

### Requirement: Directions déclarées par l'écran du sommet

Le moteur SHALL n'accepter que les directions de navigation déclarées par l'écran au sommet (`all`, `vertical` ou `horizontal`), qu'il soit piloté par les données ou écrit en code ; un écran qui ne déclare rien accepte toutes les directions.

#### Scenario: Liste verticale en code

- **WHEN** un écran écrit en code au sommet déclare `vertical` et que le joueur appuie à gauche
- **THEN** le focus ne bouge pas

### Requirement: Écrans existants inchangés

Un écran piloté par les données SHALL garder sa suspension pendant une attente (`wait_fade`, `wait_animations`) et ses `navigation_directions`, et un écran qui n'implémente pas la politique SHALL ne jamais suspendre la navigation ni limiter les directions.

Source : `CasaEngine/Framework/UI/ScreenStack.cs:36`, `:42-43`

#### Scenario: Écran de code ancien

- **WHEN** un écran écrit avant ce changement est au sommet
- **THEN** la navigation n'est pas suspendue et toutes les directions naviguent
