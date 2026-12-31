# effect-view-placement Specification

## Purpose

Définir comment un élément d'effet fait face à la caméra ou se place dans son repère, vue par vue.

## Requirements

### Requirement: Maillage face à la caméra

Un élément `mesh` SHALL accepter `facing` : `none`, `camera_plane`, `camera_position` ou `camera_yaw`. Pour `camera_plane`, le modèle MUST prendre l'orientation de la caméra : son avant −Z dans le sens du regard et son haut sur celui de la caméra. La rotation propre de l'élément SHALL s'appliquer dans ces axes.

Source : ADR-0412

#### Scenario: Deux vues

- **WHEN** deux caméras d'orientations différentes dessinent le même élément dans la même image
- **THEN** la face +Z du modèle est tournée vers chacune dans sa vue

#### Scenario: Halo qui tourne

- **WHEN** l'élément a une piste `rotation` sur Z
- **THEN** il tourne dans le plan de l'écran

#### Scenario: Lacet seul

- **WHEN** `facing` vaut `camera_yaw` et que la caméra regarde de haut
- **THEN** le haut du modèle reste celui du monde, Y ou Z selon le monde

### Requirement: Ancre dans le repère de la caméra

L'ancre d'un élément `mesh` ou `particles` SHALL accepter la source `camera`, avec `distance` en mètres et `unit`. L'élément MUST être placé dans le repère de la caméra de chaque vue, à cette distance, et MUST être dessiné dans chaque vue sans dépendre de sa place dans le monde.

Source : ADR-0412

#### Scenario: Caméra en mouvement

- **WHEN** la caméra se déplace et tourne entre deux images
- **THEN** l'élément garde exactement sa place dans l'image

#### Scenario: Loin de l'origine

- **WHEN** la caméra est à 5 000 mètres de l'origine du monde
- **THEN** l'élément est dessiné

### Requirement: Taille en part de l'image

Avec `unit: view_height`, une longueur de 1 SHALL couvrir la hauteur de la vue à la distance de l'élément ; avec `unit: view`, 1 en x SHALL couvrir sa largeur et 1 en y sa hauteur. Cela MUST rester vrai à tout format et à tout champ de vision, en perspective et en orthographique.

Source : ADR-0412

#### Scenario: Voile plein cadre

- **WHEN** un panneau de 1 × 1 est ancré avec `unit: view`, en 4:3 puis en 21:9
- **THEN** ses bords coïncident avec ceux de l'image dans les deux cas

### Requirement: Émetteur dans le repère de la caméra

Un élément `particles` à ancre `camera` SHALL accepter seulement `unit: meters` et des émetteurs en simulation `Local` sans collision. Sinon l'effet MUST NOT partir, et le message MUST nommer l'émetteur et la raison.

Source : ADR-0412

#### Scenario: Émetteur en simulation World

- **WHEN** l'asset contient un émetteur `World`
- **THEN** l'effet ne part pas et l'aperçu montre la même raison

#### Scenario: Émetteur dans deux vues

- **WHEN** deux caméras dessinent l'émetteur dans la même image
- **THEN** chaque vue le montre dans son repère et la matrice de l'instance logique ne change pas

### Requirement: Format et coût du placement

Une clé dans une version inférieure à 12, `facing` avec `inherit_bone_rotation` ou une ancre `camera`, une clé d'entité à côté de `camera`, une distance nulle, négative ou non finie SHALL être refusés avec leur chemin. Une source `camera` MUST être refusée à l'ancre d'un `trail`. Les refus qui dépendent d'une ancre reçue de l'action MUST avoir lieu au lancement. Un dessin MUST n'allouer aucune mémoire et MUST NOT produire de valeur non finie.

Source : ADR-0412

#### Scenario: Œil sur l'élément

- **WHEN** l'œil est exactement à l'origine d'un élément en `camera_position`
- **THEN** il est orienté comme en `camera_plane`
