## MODIFIED Requirements

### Requirement: Ordre de dessin à profondeur égale

Le moteur SHALL comparer deux sprites par leur clé de tri, celle par défaut pour un sprite sans clé, puis à clé égale dessiner un sprite translucide après les autres. Entre deux sprites non translucides de même clé : le Z monde le plus grand d'abord, puis le plus petit `draw_order`, puis le plus petit rang de soumission dans la frame. Le `draw_order` d'un sprite avec un `DepthSortable2DComponent` n'a aucun effet.

Source : `docs/engine/static-sprite-component.md`, ADR-0131

#### Scenario: Deux sprites au même Z

- **WHEN** deux sprites sans clé de tri ont le même Z et des `draw_order` 0 et 1
- **THEN** celui de `draw_order` 1 est dessiné après et apparaît au-dessus

#### Scenario: Clé égale à la clé par défaut

- **WHEN** un sprite opaque sans clé, un sprite translucide sans clé et un sprite opaque à clé égale au défaut sont soumis dans n'importe quel ordre
- **THEN** le sprite translucide est dessiné en dernier et l'ordre des deux autres suit leur Z

### Requirement: Sprites translucides

Le moteur SHALL traiter comme translucide un sprite `translucent`, ou sans clé de tri avec un `blend_mode` autre que `Opaque`. Il teste la profondeur en `LessEqual` et ne l'écrit pas. Sans clé, il est dessiné après les autres sprites sans clé ; avec une clé, à la place de sa clé. Entre translucides de même clé : le plus petit `draw_order` d'abord, puis le plus loin dans la vue, puis la plus ancienne soumission.

Source : ADR-0170, ADR-0571

#### Scenario: Sprite translucide devant un autre

- **WHEN** un sprite translucide et un sprite opaque sans clé de tri sont soumis
- **THEN** le translucide est dessiné après l'opaque et n'écrit pas la profondeur

#### Scenario: Caméra tournée vers les Z croissants

- **WHEN** deux sprites translucides sans clé se recouvrent et que la caméra regarde vers les Z croissants
- **THEN** le plus éloigné de la caméra est dessiné d'abord

#### Scenario: Mode de fusion sans le drapeau

- **WHEN** un sprite sans clé a `blend_mode` `Additive` et aucune clé `translucent`
- **THEN** il n'écrit pas la profondeur et est dessiné après les sprites opaques sans clé

#### Scenario: Drapeau avec une clé de tri

- **WHEN** un sprite `translucent` a un `DepthSortable2DComponent`
- **THEN** il est dessiné à la place de sa clé et n'écrit pas la profondeur
