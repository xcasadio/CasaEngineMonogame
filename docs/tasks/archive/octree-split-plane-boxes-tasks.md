# Plan terminé — Boîtes posées sur un plan de coupe de l'octree

- **Sujet** : en Debug, une boîte d'épaisseur nulle posée sur un plan de coupe de l'octree tenait dans plusieurs enfants et déclenchait une assertion de `SplitChildren`.
- **Dates** : plan proposé et exécuté le 2026-12-22 ; archivé le 2026-12-31.
- **Branche** : `chantier/octree-split-plane-boxes`, fusion locale dans `main` demandée par l'auteur (D4).
- **Commits** : `ef21f46e4` (tests), `8691f14c9` (placement déterministe), `451c6bd27` (repli sur le premier enfant), `cb9fffa40` et `7b7875cdf` (validation).
- **ADR** : aucune (D2).

## Résultat

L'enfant d'une boîte était choisi par son centre, côté « supérieur ou égal », avec repli sur le premier enfant qui la contient quand les faces arrondies ne tombaient pas sur le centre. Build sans erreur, suite de tests verte, démos et monde qui reproduisait le cas chargés sans assertion.

Depuis le 2026-12-31, l'octree n'existe plus : le monde range ses entités dans un tableau plat ([ADR-0574](../../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)), et le correctif comme ses tests sont supprimés avec lui.

## Restes et points ouverts

Aucun : O1, O2 et O3 ont été résolus le 2026-12-22.

## Version complète

`git show b37ef66b1:docs/tasks/octree-split-plane-boxes-tasks.md`
