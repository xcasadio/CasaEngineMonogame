# ADR-0592: A viewport click selects what is drawn under the pointer

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/pick-viewport-entities-precisely/proposal.md` (decisions of the author) and `design.md` (D1 to D5); findings V5 to V10 of `docs/audits/viewport-selection-audit.md`

## Context

A click selected by one axis-aligned box per entity, the box of its root: it missed objects, took others beside them, and a box around the camera hid everything inside it. The test was in the gizmo tool (`Gizmo.PickObject`), which knows nothing of what an entity draws.

## Decision

- An entity is met by what it draws: the triangles of a static model that the renderer draws, the joint boxes of a skinned mesh in its pose, the rectangle of a sprite on the plane it is drawn on, whatever its scale in depth, the box of any other drawn component. An entity that draws nothing is met by the marker box of each of its scene components. A box that holds the origin of the ray is ignored. The entities are listed nearest first, the icons the pointer touches ahead of them.
- At the same distance the entity drawn over the others comes first, as the renderer orders them (ADR-0571): a sprite before what is not one, then the 2D sort key, the translucent over the opaque, the larger draw order, and last the later entity of the world. The renderer takes the order of submission from its spatial index, so this last rule is an approximation. The pick and the renderer share the rule (`SpriteDrawSort.Compare`).
- A translucent sprite writes no depth: the translucent sprites in front of the first opaque thing under the pointer are listed among themselves in the order of the renderer, whatever their distances.
- A static model or a skinned mesh of the `Background` render layer is drawn behind everything else, so it comes after everything else, the higher background priority first. The material drop follows the same rule.
- A disabled entity, or one under a disabled entity, is never taken, neither by its drawing, its marker nor its icon (decision of the author): it is not drawn, and it is chosen in the Hierarchy. A hidden entity stays clickable while the view shows it.
- A gizmo axis keeps priority over the pick, then a component handle.
- A plain click selects the first of the list, or nothing. A plain click repeated at the same place, with an unchanged view, selects the next one behind, then the first again.
- Ctrl or Shift + click only adds: the first of the list that is not selected yet.
- Alt + click, in the 2D views, removes the nearest selected object of the list and never adds.
- The pick leaves the gizmo tool for the editor: `Gizmo.SelectEntities` and `Gizmo.PickObject` are removed, without an `[Obsolete]` period. The gizmo keeps the selection and gives the ray of the pointer (`GetPointerRay`).

Refused by the author: Ctrl + click removing a selected object, as Stride does. A click with Ctrl on a selected object adding the one behind it is not a defect.

## Consequences

- A sprite, above all turned, and a tile map take the clicks on their empty corners and cells, and a tile map in front of other objects hides them from a plain click.
- A one-sided model seen from behind is not taken, as it is not drawn.
- A scene component added later needs a rule: a test walks every kind and fails on one that a click cannot take.
- A click reads the world: a few milliseconds at 10 000 entities.
