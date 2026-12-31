## REMOVED Requirements

### Requirement: Sprites mélangés après les maillages translucides

**Reason** : les sprites mélangés et les maillages translucides sont triés ensemble (ADR-0571).

**Migration** : aucune. Un sprite qui doit rester devant tous les maillages translucides reçoit un `draw_order` plus grand que 0, ou une clé de tri plus grande que la clé par défaut avec `translucent`.

## ADDED Requirements

### Requirement: Ordre commun des sprites translucides et des maillages translucides

Le moteur SHALL dessiner du plus loin au plus proche dans la vue les maillages translucides et la suite de sprites translucides qui commence juste après le dernier sprite opaque. Cette suite s'arrête au premier sprite qui n'est pas translucide ou qui ignore la profondeur. Les sprites suivants SHALL être dessinés après, dans leur ordre.

Source : ADR-0571

#### Scenario: Maillage devant un sprite mélangé

- **WHEN** un maillage translucide est plus proche de la caméra qu'un sprite translucide
- **THEN** le maillage est mélangé par-dessus le sprite

#### Scenario: Maillage derrière un sprite mélangé

- **WHEN** le maillage translucide est plus éloigné que le sprite translucide
- **THEN** le sprite est mélangé par-dessus le maillage

#### Scenario: Sprite entre deux maillages

- **WHEN** un sprite translucide est entre deux maillages translucides
- **THEN** l'image est celle du maillage éloigné, puis du sprite, puis du maillage proche

#### Scenario: Film entre les deux

- **WHEN** un sprite translucide est trié après un film
- **THEN** les maillages translucides sont dessinés avant le film et le sprite après lui

#### Scenario: Sprite translucide trié avant un sprite opaque à clé

- **WHEN** un sprite translucide sans clé est trié avant un sprite opaque à clé et qu'un maillage translucide est derrière lui
- **THEN** le maillage est mélangé par-dessus le sprite translucide

### Requirement: Priorités de l'ordre commun

Dans l'ordre commun, le moteur SHALL comparer d'abord la file `Overlay` d'un maillage (en dernier), puis la clé de tri, puis `draw_order`, puis la distance dans la vue. Un maillage a la clé par défaut et l'ordre 0. À égalité, le maillage MUST être dessiné avant le sprite.

Source : ADR-0571

#### Scenario: `draw_order` contre distance

- **WHEN** un sprite translucide de `draw_order` 1 est derrière un maillage translucide
- **THEN** le sprite est mélangé par-dessus le maillage

#### Scenario: Clé plus grande que le défaut

- **WHEN** un sprite `translucent` a un `DepthSortable2DComponent` par défaut et qu'un maillage translucide est devant lui
- **THEN** le sprite est mélangé par-dessus le maillage

#### Scenario: Même distance

- **WHEN** un sprite translucide et un maillage translucide ont la même profondeur dans la vue
- **THEN** le sprite est mélangé par-dessus le maillage

### Requirement: Particules après l'ordre commun

Le moteur SHALL dessiner les particules, les faisceaux et les traînées après les sprites et les maillages translucides.

Source : ADR-0571

#### Scenario: Faisceau derrière un maillage translucide

- **WHEN** un faisceau est derrière un maillage translucide
- **THEN** il est mélangé par-dessus le maillage

#### Scenario: Particule derrière un sprite mélangé

- **WHEN** une particule est derrière un sprite translucide
- **THEN** elle est mélangée par-dessus le sprite, qui n'écrit pas la profondeur
