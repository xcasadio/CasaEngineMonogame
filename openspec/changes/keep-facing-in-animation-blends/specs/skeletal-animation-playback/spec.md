# Spec Delta

## Purpose

Ce qu'un clip squelettique produit pendant sa lecture, en dehors de la pose : déplacement de la racine, événements et sons.

## ADDED Requirements

### Requirement: Un mélange garde l'orientation du personnage
Quand des clips en boucle dont la racine se balance puis revient sont mélangés, par un graphe ou un fondu, le root motion MUST NOT laisser de rotation une fois leur poids revenu à zéro, et la marche SHALL garder sa direction (source : `CasaEngine/Framework/Animations/AnimationController.cs`).

#### Scenario: Huit allers-retours
- **WHEN** un personnage passe huit fois du repos à une marche dont la racine se balance de 5°, avec des rampes de 0,2 s
- **THEN** son orientation au repos et la direction de sa marche s'écartent de moins de 0,1° du départ, à 30 comme à 120 mises à jour par seconde

#### Scenario: Clip joué seul
- **WHEN** la même marche joue sans mélange
- **THEN** son root motion est celui d'avant ce changement

### Requirement: Un vrai tour n'est pas défait par un mélange
Un clip qui tourne vraiment le personnage SHALL garder le tour déjà fait quand son poids revient à zéro.

#### Scenario: Demi-tour interrompu
- **WHEN** un clip sans boucle a tourné le personnage de 90° et qu'un fondu ramène le repos
- **THEN** le personnage ne revient pas vers son ancienne direction
