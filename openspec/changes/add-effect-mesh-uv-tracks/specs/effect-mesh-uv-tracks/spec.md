# Spec Delta

## Purpose

Décrire comment un élément `mesh` d'un effet visuel anime le décalage et l'échelle de sa texture, en continu ou par sauts, seul ou avec un `flipbook`.

## ADDED Requirements

### Requirement: Pistes de décalage et d'échelle de texture

Un élément `mesh` SHALL accepter une piste `uv_offset` et une piste `uv_scale`, dont chaque clé porte deux nombres, `x` et `y`. Les coordonnées de texture dessinées SHALL être `uv × uv_scale + uv_offset`, sur chaque emplacement texturé du modèle. Une piste absente SHALL valoir l'identité : (0, 0) pour le décalage, (1, 1) pour l'échelle. Le paramètre `scale_by` et les bornes `min` et `max` SHALL s'appliquer à chaque axe.

#### Scenario: Défilement continu

- **WHEN** une piste `uv_offset` linéaire va de (0, 0) à 0 s à (1, 0) à 2 s
- **THEN** à 0,5 s la texture est décalée de (0,25 ; 0) et son échelle reste (1, 1)

#### Scenario: Échelle seule

- **WHEN** un élément n'a qu'une piste `uv_scale` constante de (0,25 ; 0,5)
- **THEN** le modèle montre le quart gauche de la moitié haute de sa texture

#### Scenario: Élément sans ces pistes

- **WHEN** un élément n'a ni `uv_offset`, ni `uv_scale`
- **THEN** il est dessiné exactement comme avant, avec ou sans `flipbook`

### Requirement: Sauts à rythme variable

Une piste `uv_offset` ou `uv_scale` SHALL accepter l'interpolation `step` : la valeur d'une clé tient jusqu'à la suivante, sans valeur intermédiaire. Les instants des clés SHALL être libres. À un instant donné, le résultat ne SHALL PAS dépendre de la cadence des mises à jour.

#### Scenario: Trois images de durées différentes

- **WHEN** une piste `uv_offset` en `step` a des clés (0, 0) à 0 s, (0,25 ; 0) à 0,1 s et (0 ; 0,5) à 0,5 s
- **THEN** le décalage est (0,25 ; 0) à 0,1 s et à 0,49 s, puis (0 ; 0,5) à 0,5 s

#### Scenario: Cadences différentes

- **WHEN** le même effet est avancé jusqu'à 0,3 s en une fois, puis en plusieurs petites avances
- **THEN** le décalage à 0,3 s est le même

### Requirement: Combinaison avec un flipbook

Quand un élément a aussi un `flipbook`, les pistes SHALL agir à l'intérieur de la case, avant le choix de la case. Un décalage de 1 SHALL correspondre à la taille d'une case. Le `flipbook` SHALL garder son horloge, l'âge de l'élément, et les pistes la leur, le temps de l'effet.

#### Scenario: Zoom dans une case

- **WHEN** un `flipbook` de 4 × 2 montre sa sixième case, avec `uv_scale` à (0,5 ; 0,5) et `uv_offset` à (0,25 ; 0,25)
- **THEN** l'échelle dessinée est (0,125 ; 0,25) et le décalage (0,3125 ; 0,625), soit le centre de cette case

### Requirement: Format et validation

Le fichier d'un effet qui utilise une piste `uv_scale`, ou une piste `uv_offset` avec un flipbook, SHALL être écrit en version 13 ; avec une piste `uv_offset` seule, il SHALL l'être en version 12 (ADR-0414). Un effet qui n'en utilise pas SHALL garder sa version et ses octets. Une clé qui n'a pas deux nombres finis, une piste sur un élément `particles`, `bound_meshes` ou `trail`, et une piste dans un fichier de version plus ancienne SHALL être refusées, avec le chemin de l'élément fautif.

#### Scenario: Aller-retour

- **WHEN** un effet avec les deux pistes est écrit, relu, puis réécrit
- **THEN** les deux textes sont identiques, en version 13

#### Scenario: Version trop ancienne

- **WHEN** un fichier de version 10 contient une piste `uv_scale`
- **THEN** la validation signale `tracks.uv_scale` avec « requires visual effect version 13 »

#### Scenario: Mauvais élément

- **WHEN** un élément `bound_meshes` a une piste `uv_scale`
- **THEN** la validation dit que cet élément ne peut pas animer `uv_scale`

### Requirement: Édition des pistes de texture

L'éditeur d'effets SHALL proposer les deux pistes sur un élément `mesh` seulement. La première clé SHALL valoir l'identité. Chaque clé SHALL s'éditer par deux nombres, et chaque modification SHALL pouvoir être annulée et rétablie. L'aperçu SHALL montrer le résultat.

#### Scenario: Ajout puis annulation

- **WHEN** l'auteur ajoute une piste `uv_scale`, change sa clé en (0,25 ; 0,5), puis annule deux fois
- **THEN** la clé revient à (1, 1), puis la piste disparaît
