# Spec Delta

## Purpose

Régler dans l'éditeur une cutscene qui contient du hasard : la rejouer à l'identique, voir ses tirages sur la frise, modifier ses branches, ses poids et ses durées.

## ADDED Requirements

### Requirement: Graine de l'aperçu

L'aperçu SHALL commencer avec la graine 0 et n'en changer qu'à `Restart`. `Play`, une reprise, un déplacement de la tête de lecture, un recul d'une image, `Stop` et une modification du document SHALL la garder.

#### Scenario: Retour en arrière

- **WHEN** l'auteur va à 5 s, revient à 2 s, puis retourne à 5 s
- **THEN** les mêmes branches et les mêmes durées sont jouées

#### Scenario: Modification pendant la lecture

- **WHEN** l'auteur modifie le document pendant que l'aperçu joue
- **THEN** l'aperçu repart du début avec la même graine

### Requirement: Tirages sur la frise

La frise SHALL placer les actions selon les tirages du premier passage avec la graine de l'aperçu. Elle SHALL montrer la branche tirée et sa part, et garder les autres visibles, estompées et sélectionnables, sans les compter dans la durée.

#### Scenario: Tête de lecture et barres

- **WHEN** l'aperçu joue un At de `seconds` 1 et de `random_extra_seconds` 2
- **THEN** l'action de l'At démarre quand la tête de lecture atteint le début de sa barre

#### Scenario: Après le premier tour

- **WHEN** une boucle sans fin contient du hasard et joue son deuxième tour
- **THEN** la tête de lecture reste à la fin du tour dessiné, et la ligne d'état dit que la lecture continue

### Requirement: Édition des branches

L'Inspector SHALL montrer le poids d'un enfant direct d'un RandomChoice et sa part en pourcentage. Déplacer, copier ou envelopper une branche SHALL garder son poids. Dégrouper une branche de plusieurs actions SHALL être refusé avec un message.

#### Scenario: Envelopper une branche

- **WHEN** l'auteur enveloppe dans une Sequence une branche de poids 3
- **THEN** la Sequence a le poids 3, et l'annulation rend le poids à l'action

#### Scenario: Déplacer un At variable

- **WHEN** l'auteur déplace d'une demi-seconde un At qui porte `random_extra_seconds`
- **THEN** `seconds` change d'une demi-seconde et `random_extra_seconds` ne change pas
