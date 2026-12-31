## MODIFIED Requirements

### Requirement: Ordre de dessin à profondeur égale

Le moteur SHALL, pour deux sprites non translucides sans clé de tri, dessiner d'abord celui de Z monde le plus grand, puis à Z égal celui de `draw_order` le plus petit, puis à `draw_order` égal celui de plus petit rang de soumission dans la frame ; un sprite avec un `DepthSortable2DComponent` est comparé par sa clé de tri et son `draw_order` n'a alors aucun effet.

Source : `docs/engine/static-sprite-component.md`, ADR-0131

#### Scenario: Deux sprites au même Z

- **WHEN** deux sprites sans clé de tri ont le même Z et des `draw_order` 0 et 1
- **THEN** celui de `draw_order` 1 est dessiné après et apparaît au-dessus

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
