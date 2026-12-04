# Particle System — Plan d'implementation IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/particle-system-implementation-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-09.md).

- **Sujet** : transformer la spécification `particle-system-features.md` en plan d'exécution V1 / V1.5 d'un système de particules CPU (authoring, runtime, composant, renderer, démo, éditeur MGUI).
- **Période** : notes de suivi du 2026-05-20 ; autres dates non précisées dans le plan.
- **Branche** : non précisée dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [particle-system-features.md](../../engine/particle-system-features.md) (spécification de départ) ; T08.01 met à jour la documentation des limites V1 et de la migration V2 (fichier non nommé dans le plan).

## Résultat

Les 29 tâches T00.01 à T08.02 sont ✅. Livrés : asset `.particle` (`ParticleEffectAsset`, `FloatRange`, `Vector2Range`, `FloatCurve`, `ColorGradient`, `ParticleEffectAssetLoader`), runtime CPU pooled (`ParticleRuntimeInstance`, `ParticleEmitterRuntime`, `Particle`), `ParticleSystemComponent`, `ParticleRendererComponent` (`IViewFlushableRenderer`, billboards 3D, alpha/additive, tri), statistiques de rendu, démo `ParticleSystemDemo`, tests sous `CasaEngine.Tests/Particles/`. Éditeur : `ParticleAssetInspectorPanel`, `ParticlePreviewViewport`, courbes et gradients, glisser-déposer, hot reload, undo/redo, gizmos, thumbnails et presets. V1.5 : flipbook, profilage détaillé. Aucune vérification chiffrée (nombre de tests) n'est écrite dans le plan.

## Décisions

- E1 à E3 : périmètre V1 (CPU, billboards 3D non éclairés), non-objectifs V1, V1.5 et V2+ ; sans ADR.
- E4, E5 : extension `.particle` (JSON) ; textures référencées par `Guid` d'asset, aucun objet MonoGame dans l'asset ; sans ADR.
- E6 : renderer dédié en `IViewFlushableRenderer`, simulation dans `Update`, pas de `SpriteBatch` ; sans ADR.
- E7 : éditeur MGUI sans WPF ; sans ADR.
- E8 à E12 : bounds et `AlwaysVisible`, points d'ancrage (audit T00.01), schéma versionné, `Validate()`, blend/profondeur/tri ; sans ADR.
- E13, E14 : hot reload V1 (reconstruction des composants, pas de conservation d'état), thumbnail issu d'un vrai rendu hors écran ; sans ADR.
- E15 à E20 : interfaces internes sans API publique, règles d'exécution, validation minimale, critères d'acceptation V1, backlog hors V1 ; sans ADR.

## Restes à faire et points ouverts

- Aucune tâche non ✅.
- Backlog explicitement hors V1 : collisions, sub-emitters, trails/ribbons, soft particles/distorsion/particules éclairées/ombres, mesh et decal particles, instancing GPU avancé et simulation GPU, vector fields/turbulence/attracteurs, LOD automatique, blackboard de paramètres.
