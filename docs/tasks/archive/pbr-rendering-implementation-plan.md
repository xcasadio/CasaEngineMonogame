# Plan agent IA — Rendu PBR (metallic-roughness) dans CasaEngine — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/pbr-rendering-implementation-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : plan d'ajout d'un modèle d'éclairage PBR metallic-roughness (matériau `lit-pbr`, pipeline linéaire/HDR/tonemapping, BRDF GGX, IBL, import glTF fidèle) en complément de Blinn-Phong.
- **Période** : état du dépôt vérifié le 2026-08-09 ; archivé le 2026-11-14 sans exécution.
- **Branche** : non précisée dans le plan.
- **Fusion** : sans objet, aucune tâche exécutée ; remplacé par [pbr-rendering-tasks.md](../pbr-rendering-tasks.md).
- **ADR produites** : [ADR-0013](../../decisions/0013-pbr-rendering-decisions.md) (décisions verrouillées) ; amendée par [ADR-0103](../../decisions/0103-pbr-scope-extends-to-bloom-transparency-skinning-and-local-probes.md).
- **Documents** : aucun (la tâche PBR-603 prévoyait `docs/engine/pbr-rendering.md`, jamais exécutée par ce plan).

## Résultat

Aucune des 14 tâches (PBR-000, 101 à 105, 201 à 203, 301 à 303, 401 à 403, 501, 502, 601 à 603) n'a été exécutée : toutes sont restées ⏳. Le plan a servi à verrouiller, avec l'auteur, la portée du rendu PBR (ADR-0013), puis a été remplacé le 2026-11-14 par `pbr-rendering-tasks.md`. Fichiers prévus : `Pbr.fxh`, `LitPbr.fx`, `Tonemap.fx`, `LitPbrMaterial`, `ColorPipelineSettings`, `PbrMaterialDemo`.

## Décisions

- E1 à E8 : PBR par material, metallic-roughness, forward only, plafonds de lumières inchangés, pixel lighting seul, pipeline couleur par World (défaut `Legacy`), conventions de macros, skinning PBR hors V1 ; ADR-0013 (E3 et E8 amendées par ADR-0103).
- E9 à E14 : choix de phase 1 (HDR, tonemapping, sRGB), BRDF direct, convention de textures, flags `ShaderFeature` additifs et définition `lit-pbr`, chaîne IBL, import glTF ; sans ADR.
- E15 : règles d'exécution et baseline de captures ; sans ADR.
- E16 : plan archivé sans exécution et remplacé ; ADR-0103.

## Restes à faire et points ouverts

- Aucune tâche exécutée (14 tâches ⏳) ; le travail est repris par `pbr-rendering-tasks.md` (hors de ce plan).
- Extensions futures hors périmètre : skinning PBR, sondes de réflexion locales préfiltrées, transparents PBR avancés (transmission, clearcoat, sheen), exposition automatique et bloom HDR, cascades de shadow maps.
