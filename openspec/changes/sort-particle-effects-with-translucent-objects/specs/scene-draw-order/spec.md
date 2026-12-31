## ADDED Requirements

### Requirement: Effets de particules dans l'ordre commun

Le moteur SHALL trier chaque système de particules, chaque traînée et chaque faisceau comme un seul objet dans l'ordre commun des objets translucides. Son rang vient de son `draw_order`, puis de la profondeur dans la vue du centre de ce qu'il dessine. À égalité, il MUST être dessiné après un maillage et après un sprite.

Source : ADR-0590

#### Scenario: Fumée derrière un sprite mélangé

- **WHEN** un système de particules est plus loin de la caméra qu'un sprite translucide
- **THEN** le sprite est mélangé par-dessus toutes les particules du système

#### Scenario: Fumée devant un maillage translucide

- **WHEN** un système de particules est plus proche qu'un maillage translucide
- **THEN** toutes ses particules sont mélangées par-dessus le maillage

#### Scenario: Particules de part et d'autre d'un objet

- **WHEN** des particules d'un même système sont devant et derrière un maillage translucide, et que le centre du système est derrière lui
- **THEN** le maillage est mélangé par-dessus toutes les particules

#### Scenario: Deux systèmes

- **WHEN** deux systèmes de même `draw_order` se recouvrent
- **THEN** le plus proche est dessiné entièrement après l'autre, quelles que soient les files de leurs émetteurs

#### Scenario: Centre non fini

- **WHEN** le centre d'un système n'est pas un nombre fini
- **THEN** les autres objets de la vue gardent leur ordre et le système est dessiné avant ceux de même `draw_order`

### Requirement: Effets devant tous les objets translucides

Le moteur SHALL dessiner après tous les sprites, et avant les lignes 3D, les effets qui viennent après tous les maillages et sprites de l'ordre commun.

Source : ADR-0590

#### Scenario: Fumée devant un film

- **WHEN** une vue contient un film et un système de particules, sans autre objet translucide
- **THEN** les particules sont dessinées après le film

#### Scenario: Fumée devant un voile

- **WHEN** une vue contient un sprite qui ignore la profondeur et un système de particules, sans autre objet translucide
- **THEN** les particules sont dessinées après ce sprite

#### Scenario: Système seul

- **WHEN** un système de particules est le seul objet translucide de la vue
- **THEN** l'image est la même, au pixel près, qu'avant ce changement
