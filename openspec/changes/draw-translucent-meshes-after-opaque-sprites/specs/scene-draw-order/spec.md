## ADDED Requirements

### Requirement: Sprites opaques avant les maillages translucides

Dans une vue, le moteur SHALL dessiner les sprites opaques et découpés après les maillages opaques et avant les maillages translucides. Un maillage translucide MUST être visible devant un sprite opaque plus éloigné et caché par un sprite opaque plus proche. Un sprite opaque trié après un sprite sans profondeur fait exception : il reste dessiné après les maillages translucides.

Source : ADR-0570

#### Scenario: Maillage translucide devant un sprite opaque

- **WHEN** un maillage translucide est plus proche de la caméra qu'un sprite opaque qui le recouvre à l'écran
- **THEN** la couleur affichée est celle du maillage mélangée à celle du sprite

#### Scenario: Maillage translucide derrière un sprite opaque

- **WHEN** le maillage translucide est plus éloigné que le sprite opaque
- **THEN** la couleur affichée est celle du sprite

#### Scenario: Sprite découpé

- **WHEN** un maillage translucide est derrière un sprite dont une partie des texels est transparente
- **THEN** le maillage est vu à travers ces texels et caché par les autres

#### Scenario: Film trié après les sprites opaques

- **WHEN** un film est trié après tous les sprites opaques et qu'un maillage translucide est devant l'un d'eux, hors du film
- **THEN** le maillage est visible devant ce sprite

#### Scenario: Film trié en premier

- **WHEN** un film est trié avant les sprites opaques et qu'un maillage translucide est devant l'un d'eux
- **THEN** ce sprite recouvre le maillage, comme avant ce changement

### Requirement: Sprites mélangés après les maillages translucides

Le moteur SHALL dessiner après les maillages translucides les sprites mélangés, translucides ou sans profondeur qui suivent le dernier sprite opaque de l'ordre des sprites.

Source : ADR-0570, ADR-0170

#### Scenario: Maillage translucide derrière un sprite translucide

- **WHEN** un maillage translucide est derrière un sprite `translucent`
- **THEN** le sprite est mélangé par-dessus le maillage

#### Scenario: Maillage translucide devant un sprite translucide

- **WHEN** un maillage translucide est devant un sprite `translucent`
- **THEN** le sprite est mélangé par-dessus le maillage, car les deux ne sont pas triés ensemble

#### Scenario: Sprite translucide trié avant un sprite opaque à clé

- **WHEN** un sprite `translucent` sans clé est trié avant un sprite opaque à clé et qu'un maillage translucide est derrière lui
- **THEN** le maillage est mélangé par-dessus le sprite `translucent`

#### Scenario: Sprite mélangé à clé de tri

- **WHEN** un sprite mélangé à clé de tri, marqué `translucent`, est trié avant un sprite opaque et qu'un maillage translucide est derrière lui
- **THEN** le maillage est caché, car le drapeau est sans effet avec une clé et le sprite écrit la profondeur

### Requirement: Ordre des sprites entre eux conservé

Le moteur MUST garder l'ordre des sprites entre eux, que la vue contienne ou non des maillages translucides.

Source : ADR-0570, ADR-0131

#### Scenario: Film derrière un sprite

- **WHEN** un film est dessiné avant un sprite opaque dans l'ordre des sprites et que la vue contient un maillage translucide
- **THEN** le sprite reste visible devant le film

#### Scenario: Vue sans maillage translucide

- **WHEN** une vue ne contient aucun maillage translucide
- **THEN** son image et ses appels de dessin sont ceux d'avant ce changement

### Requirement: Voile sans profondeur par-dessus les maillages translucides

Un sprite sans profondeur SHALL couvrir les maillages translucides de la vue, même si un sprite opaque est trié au-dessus de lui.

Source : ADR-0570, ADR-0034

#### Scenario: Voile noir et sprite au-dessus

- **WHEN** un voile noir opaque sans profondeur couvre la vue et qu'un sprite opaque est trié après lui
- **THEN** aucun maillage translucide n'est visible et le sprite est visible sur le voile

### Requirement: Ordre des autres moteurs de rendu conservé

Le moteur MUST garder l'ordre donné des moteurs de rendu autres que ceux des maillages. Les maillages translucides sont dessinés au rang du premier moteur de sprites qui suit le dernier moteur de maillages ; sans lui, juste après ce dernier.

Source : ADR-0570, ADR-0163

#### Scenario: Moteur ajouté avant les sprites

- **WHEN** une vue ajoute un moteur de rendu opaque entre les maillages et les sprites
- **THEN** un maillage translucide placé devant son dessin est visible

#### Scenario: Liste sans moteur de sprites

- **WHEN** la liste d'une vue ne contient aucun moteur de sprites
- **THEN** les maillages translucides sont dessinés juste après le dernier moteur de maillages

### Requirement: Même ordre dans toutes les vues

Les vues d'un jeu, celles de l'éditeur, les deux modes de couleur et les images hors écran prises par un effet SHALL suivre le même ordre.

Source : ADR-0570

#### Scenario: Image prise par un effet

- **WHEN** une image hors écran contient un sprite opaque et un maillage translucide placé devant lui
- **THEN** elle montre le maillage, comme la vue
