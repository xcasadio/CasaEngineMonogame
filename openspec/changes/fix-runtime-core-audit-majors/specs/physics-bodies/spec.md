# Spec Delta

## Purpose

Fixer ce qui est dit d'un corps physique mal réglé.

## ADDED Requirements

### Requirement: Corps dynamique sans masse

Un composant Dynamic de masse nulle SHALL rester immobile avec un avertissement qui nomme l'entité ; dans l'éditeur, passer à Dynamic SHALL proposer une masse de 1. Source : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`.

#### Scenario: Fichier existant

- **WHEN** un composant Dynamic de masse nulle est chargé
- **THEN** son corps reste immobile et un avertissement nomme l'entité

#### Scenario: Réglage dans l'éditeur

- **WHEN** l'auteur passe à Dynamic un composant de masse nulle
- **THEN** la masse vaut 1, et une seule annulation rend les deux valeurs

### Requirement: Erreur de collision nommée

Une erreur de composant de collision SHALL nommer l'entité et le composant. Source : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`.

#### Scenario: Deux profils

- **WHEN** un composant Dynamic utilise deux profils de collision
- **THEN** l'erreur nomme l'entité et le composant
