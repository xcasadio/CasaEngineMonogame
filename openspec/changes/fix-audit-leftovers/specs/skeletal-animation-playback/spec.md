# Spec Delta

## Purpose

Fixer l'avance dans le temps des couches et des fondus d'un contrôleur d'animation squelettique.

## ADDED Requirements

### Requirement: Avance des couches

Les couches d'un contrôleur d'animation SHALL avancer avec le temps écoulé, sous un état comme sous un graphe, et aussi par `Advance`. Source : `AnimationController`.

#### Scenario: Couche sous un graphe

- **WHEN** un graphe est joué et une couche porte un clip
- **THEN** après une demi-seconde, la couche a avancé d'une demi-seconde

#### Scenario: Avance à la demande

- **WHEN** `Advance` est appelé avec une demi-seconde
- **THEN** les couches avancent aussi d'une demi-seconde

### Requirement: Fondu en pause

Un fondu enchaîné SHALL s'arrêter pendant la pause du contrôleur et reprendre où il en était. Source : `AnimationController`.

#### Scenario: Pause pendant un fondu

- **WHEN** le contrôleur est mis en pause au milieu d'un fondu
- **THEN** le poids du fondu ne change pas jusqu'à la reprise

#### Scenario: Clip source terminé

- **WHEN** le clip quitté arrive à sa fin pendant le fondu, sans pause
- **THEN** le fondu continue jusqu'à son terme
