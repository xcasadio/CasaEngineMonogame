# Shader Files Analysis & Tasks — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/shader-files-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : analyse de `basicEffect.fx`, `skinEffect.fx`, `Lighting.fxh`, `Structures.fxh`, `Common.fxh`, `Macros.fxh` et `UnlitTexture.fx` (`CasaEngine/Content/Shaders/`), bugs trouvés et douze tâches de correction et de remise en ordre.
- **Période** : non précisée dans le plan.
- **Branche** : non précisée dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Dix tâches sont ✅ : retour de l'éclairage dans `skinEffect.fx` (1), technique pixel lighting avec couleurs de sommet corrigée (2), normales du skinning par `WorldInverseTranspose` (3), `skinEffect.fx` branché sur les includes partagés (4) et sur le modèle de trois lumières directionnelles (5), techniques `BasicEffect_PixelLighting_OneLight…` (6), suppression des restes du brouillard et fusion de `Common.fxh` dans `Lighting.fxh` (7), suppression des structs inutilisées de `Structures.fxh` (8), normal mapping (`VSInputNmTxTan`, `NormalTexture`, techniques `…_NormalMap`) (10), `ViewProjection` pré-multiplié dans `skinEffect.fx` (12). Deux tâches sont annulées (↩️), voir « Restes ».

## Décisions

- E1 à E3 : structure des sept fichiers de shader (7 vers 6), fusion de `Common.fxh` dans `Lighting.fxh`, suppression des structs mortes ; sans ADR.
- E4 à E6, E11 : `skinEffect.fx` sur les includes partagés, sur le modèle de lumières de `basicEffect.fx`, `WorldInverseTranspose`, `ViewProjection` ; sans ADR.
- E7, E9 : techniques à une lumière (sélection par `LitDiffuseMaterial` ou `ShaderFeature.OneLight`, non tranchée), normal mapping en espace tangent ; sans ADR.
- E8, E10 : tâches 9 (cbuffers séparés) et 11 (tableaux de lumières) annulées car MonoGame ne les gère pas de façon fiable ; sans ADR.
- E12, E13 : consigne de workflow (`git add -A`, commit par tâche) et ordre d'exécution recommandé ; sans ADR.

## Restes à faire et points ouverts

- Tâche 9 annulée (↩️) : séparation `cbPerFrame` / `cbPerObject` non faite (le système `Effect` de MonoGame ne gère pas de façon fiable plusieurs cbuffers ; repli évoqué : gestion manuelle de constant buffers).
- Tâche 11 annulée (↩️) : tableaux de lumières non faits (décalage de noms avec `Effect.Parameters`) ; le motif `float3x3(…)[i]` de `ComputeLights` (BUG-5) subsiste.
- Aucun point ouvert nommé dans le plan.
