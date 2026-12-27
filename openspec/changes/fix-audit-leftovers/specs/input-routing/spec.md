# Spec Delta

## Purpose

Fixer ce que la molette transmet quand le pointeur passe d'une cible à une autre.

## ADDED Requirements

### Requirement: Molette au changement de cible

Le routeur d'entrée SHALL ne transmettre à une cible que la molette tournée pendant qu'elle est la cible. Cela vaut pour une vue et pour le repli. Source : `InputRouter`.

#### Scenario: Retour sur une vue

- **WHEN** le pointeur quitte une vue, la molette tourne ailleurs, puis le pointeur revient
- **THEN** le premier delta de molette reçu par la vue est nul

#### Scenario: Molette sur la vue

- **WHEN** la molette tourne pendant que la vue reste la cible
- **THEN** la vue reçoit ce delta
