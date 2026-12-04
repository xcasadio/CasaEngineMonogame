# Plan agent IA — Sprites orientés par leur transformation — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/oriented-sprites-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : dessiner un sprite statique avec la transformation de monde complète de son composant (position, orientation, échelle, parents compris), pour qu'un sprite enfant d'une caméra la suive et lui fasse face.
- **Période** : 2026-11-21 (approbation, exécution, vérification et recette le même jour).
- **Branche** : `chantier/oriented-sprites` (depuis `main` `51ea3857`).
- **Fusion** : fusionné dans `main` le 2026-11-21 par avance rapide (rapport de tri) ; commit de fusion non précisé dans le plan.
- **ADR produites** : [ADR-0151](../../decisions/0151-a-sprite-is-drawn-with-the-world-transform-of-its-component.md), [ADR-0152](../../decisions/0152-the-bounds-of-an-entity-include-its-children.md).
- **Documents** : [oriented-sprites.md](../../engine/oriented-sprites.md), [perspective-camera-component.md](../../engine/perspective-camera-component.md).

## Résultat

`StaticSpriteComponent.Submit` passe `WorldMatrixWithScale` à deux nouvelles surcharges publiques de `SpriteRendererComponent.DrawSprite` ; `Entity.GetBoundingBox`, `World.IsBoundingBoxDirty` et `CameraComponent.GetBoundingBox` comptent les composants enfants hors physique et placent la boîte d'une caméra sur la caméra. Équivalence pour les sprites existants prouvée avant le changement (`StaticSpriteWorldTransformTests`, 1650 cas), tests `EntityBoundsWithChildrenTests`, deux tests GPU `OrientedSpriteGpuTests`. Sample `Projects/OrientedSpriteSample`. 8533 tests verts, deux solutions à 0 erreur ; vérification indépendante CONFIRMED ; recette de l'auteur OK.

## Décisions

- D1, D2, D4, D5 : sprite orientable, attache par la hiérarchie, dimensionnement par les données, périmètre `StaticSpriteComponent` : ADR-0151.
- D7 : la boîte d'une entité compte ses composants enfants, celle d'une caméra suit la caméra : ADR-0152.
- D3 (sample dédié) et D6 (mode AUTO, ni push ni fusion sans demande) : sans ADR (conduite de chantier).
- E2, E5, E7, E11, E12 : règle de comparaison, surcharges de `DrawSprite`, `Submit`, rotation par la physique, limites O2, O4, O5 : ADR-0151.
- E4, E10, E13 : portée des descendants, exclusion de la physique, entités enfants non traitées (O6) : ADR-0152.
- E6 : taille des formes de mise au point sous une transformation de monde : sans ADR (architecture/API).
- E1, E3, E8, E9 : règles d'exécution, recensement T0.1, montages de test, composition du sample : sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucune tâche non ✅.
- Hors périmètre : composant « image attachée à la caméra » ; `AnimatedSpriteComponent` et `VideoSpriteComponent` (O3) ; shader, tri par profondeur de vue, sprites à deux faces ; billboard ; changement de `Position`, `Orientation`, `Scale` ; attribut « toujours visible » ; boîte des entités enfants (O6) ; enfants d'un composant de scène ni racine ni `PrimitiveComponent`.
- Limites gardées : sprite vu de dos non dessiné ; tri des sprites mélangés sur le z du monde ; échelle qui ne suit pas un changement de champ de vision ; une caméra doit être racine de son entité.
- Reportés, à trancher par l'auteur : boîte calculée deux fois pour une racine `StaticModelComponent` ou `TransformComponent` (coût non mesuré) ; effet de la rotation par la physique sur `FallingBox` de `Projects/SpriteCutsceneSample/LiveWorld.world` non mesuré ; `ChildActorComponent` sans acteur tire la boîte vers l'origine ; mise au point d'un sprite en miroir placée autrement qu'avant.
- Non vérifié : les flèches du sample, l'éditeur, `CasaEngine.Demos`.
