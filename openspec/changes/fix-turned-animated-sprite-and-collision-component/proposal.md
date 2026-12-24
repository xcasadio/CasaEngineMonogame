## Why

Deux limites d'ADR-0458, avec l'accord de l'auteur (2026-12-25) :

- A. L'image d'un sprite animé ne tourne pas avec son entité ou son composant, alors que ses volumes tournent. **Bloqué** : voir `tasks.md`, « Points ouverts ».
- B. Le corps d'un composant de collision tourné sous un parent en miroir penche du mauvais côté.

## What Changes

- Sous un parent en miroir, le corps d'un composant de collision prend les axes de la matrice dessinée et ses fixtures portent les miroirs des parents : la limite voisine « A parent mirror does not mirror the fixtures » relève de la même correction et est traitée.

## Capabilities

### New Capabilities

- `mirrored-parent-collision`: corps des composants de collision sous un parent en miroir.

### Modified Capabilities

## Impact

`PhysicsBaseComponent`, `SpriteCollisionHelper`, `BoneAttachmentComponent`, `AnimatedSpriteComponent`, `CharacterControllerComponent`, `SteeringWallComponent` (membres internes). Aucune API publique ni aucun format changé. Effet sur les jeux : sous un parent en miroir seulement ; aucune échelle négative n'a été trouvée dans les jeux.

## Documentation Impact

- Engine: `docs/engine/physics-and-collision.md`.
- Editor: aucun.
- Architecture: `docs/architecture/physics-and-collision.md`.
- Tutorials: aucun.
- ADR: ADR-0460, limites d'ADR-0458.
- Screenshots: aucune.
- Examples: aucun.
- Documentation validation: `openspec validate --all`, contrôle des liens et des index.
