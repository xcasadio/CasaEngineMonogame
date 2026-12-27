# Spec Delta

## Purpose

Fixer ce que fait le moteur quand le dessin échoue.

## ADDED Requirements

### Requirement: Erreur de dessin

Une erreur de dessin SHALL arrêter le Play de l'éditeur ; ailleurs, le moteur SHALL continuer et n'écrire chaque erreur qu'une fois. Source : `CasaEngine/Framework/Application/CasaEngineGame.cs`.

#### Scenario: Pendant un Play

- **WHEN** un script lève une erreur dans son dessin pendant un Play
- **THEN** le Play s'arrête et l'erreur est au journal

#### Scenario: Dans un jeu

- **WHEN** la même erreur se produit à chaque image d'un jeu
- **THEN** le jeu continue et l'erreur est écrite une seule fois
