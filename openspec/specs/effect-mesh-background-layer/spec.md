# effect-mesh-background-layer Specification

## Purpose

Définir le dessin d'un maillage d'effet en arrière-plan : couche, fondu et format.

## Requirements

### Requirement: Maillage d'effet en arrière-plan

Un élément `mesh` d'un `.vfx` SHALL accepter `render_layer` (`default` ou `background`) et `background_priority` (entier signé de 32 bits). En `background`, il MUST être dessiné après le fond de la vue et avant tout maillage ordinaire, dans le groupe de sa priorité, les priorités hautes après les basses.

Source : ADR-0415, ADR-0367

#### Scenario: Ciel d'effet derrière un acteur

- **WHEN** un `mesh` en `background` est plus proche de la caméra qu'un acteur opaque
- **THEN** l'acteur est entièrement visible devant lui

#### Scenario: Priorités

- **WHEN** un tunnel de priorité 1 et un ciel de priorité 0 se recouvrent
- **THEN** le tunnel est dessiné devant le ciel, quelle que soit leur distance

### Requirement: Fondu de l'arrière-plan

La piste `opacity` SHALL faire apparaître et disparaître un `mesh` en `background`, en laissant voir l'arrière-plan qui est derrière lui.

Source : ADR-0415

#### Scenario: Demi-fondu

- **WHEN** l'opacité vaut 0,5 en mélange `alpha`
- **THEN** la couleur affichée est la moyenne de celle du maillage et de celle du fond d'origine

### Requirement: Format de la couche

Les valeurs par défaut MUST NOT être écrites. Un asset qui utilise `background` SHALL prendre la version 12 ; `render_layer` ou `background_priority` dans une version plus ancienne, une valeur inconnue, ou une priorité non nulle sans `background` SHALL être refusées avec leur chemin. Un `.vfx` existant MUST garder ses octets après lecture et écriture.

Source : ADR-0415

#### Scenario: Priorité sans couche

- **WHEN** un `mesh` porte `background_priority: 2` sans `render_layer`
- **THEN** la validation donne une erreur sur `elements[i].background_priority`
