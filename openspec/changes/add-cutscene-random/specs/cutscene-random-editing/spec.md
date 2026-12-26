# Spec Delta

## Purpose

Régler dans l'éditeur une cutscene qui contient du hasard : la rejouer à l'identique, voir ses tirages sur la frise, modifier ses branches, ses poids et ses durées.

## ADDED Requirements

### Requirement: Graine de l'aperçu

L'aperçu SHALL tirer une graine à `Play` et à `Restart`, et SHALL la garder quand la tête de lecture se déplace, quand l'aperçu recule d'une image, à `Stop` et quand le document change.

#### Scenario: Retour en arrière

- **WHEN** l'auteur va à 5 s, revient à 2 s, puis retourne à 5 s
- **THEN** les mêmes branches et les mêmes durées sont jouées

### Requirement: Tirages sur la frise

La frise SHALL placer les actions selon les tirages du premier passage avec la graine de l'aperçu. Elle SHALL montrer la branche tirée et sa part, et garder les autres branches visibles, estompées et sélectionnables, sans les compter dans la durée.

#### Scenario: Tête de lecture et barres

- **WHEN** l'aperçu joue un At de `seconds` 1 et de `random_extra_seconds` 2
- **THEN** l'action de l'At démarre quand la tête de lecture atteint le début de sa barre

#### Scenario: Durée approchée

- **WHEN** un Repeat de trois tours contient du hasard
- **THEN** la durée totale est affichée comme approchée

### Requirement: Édition des branches

L'Inspector SHALL montrer le poids d'un enfant direct d'un RandomChoice et sa part en pourcentage. Déplacer, copier ou envelopper une branche SHALL garder son poids. Dégrouper une branche de plusieurs actions SHALL être refusé avec un message.

#### Scenario: Envelopper une branche

- **WHEN** l'auteur enveloppe dans une Sequence une branche de poids 3
- **THEN** la Sequence a le poids 3, et l'annulation rend le poids à l'action

#### Scenario: Déplacer un At variable

- **WHEN** l'auteur déplace d'une demi-seconde un At qui porte `random_extra_seconds`
- **THEN** `seconds` change d'une demi-seconde et `random_extra_seconds` ne change pas
