# Spec Delta

## Purpose

Fixer ce que montre l'aperçu d'un clip squelettique dans l'éditeur.

## ADDED Requirements

### Requirement: Événements joués dans l'aperçu

L'aperçu d'un clip SHALL afficher le dernier événement franchi par la lecture. Le jeu ne change pas : un graphe n'émet pas d'événement (ADR-0444). Source : `AnimationClipPreviewPanel`.

#### Scenario: Événement franchi

- **WHEN** la lecture passe le temps d'un événement
- **THEN** son nom est affiché comme dernier événement

#### Scenario: Retour au début

- **WHEN** la lecture en boucle repart et franchit un événement proche du début
- **THEN** cet événement est affiché

### Requirement: Déplacement racine de l'aperçu

L'aperçu SHALL tourner le déplacement racine par l'orientation du personnage. Source : `AnimationClipPreviewPanel`.

#### Scenario: Clip de marche

- **WHEN** un clip de marche vers l'avant est joué avec son déplacement racine
- **THEN** le personnage avance dans le sens où il regarde
