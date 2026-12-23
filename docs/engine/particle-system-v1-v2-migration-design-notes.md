# Particle System V1 To V2 Migration: design notes

> **Status:** Design only
> **Verified against:** `2c6f8cae`
> **Verification:** code
> **Summary:** The proposed V2 modular particle pipeline, its V1-to-V2 module mapping, the migration rules and the transition plan; none of the public V2 module types or the `modules` JSON field exist yet.
> **Code:** none yet; the current V1 and the internal module seam are described in [particle-system-v1-v2-migration.md](particle-system-v1-v2-migration.md)

Aucun des types `RateOverTimeSpawnModule`, `BurstSpawnModule`, `ShapeSpawnModule`, `BillboardRenderModule` n'existe, et le JSON n'a pas de champ `modules`. Seule l'amorce interne decrite dans le document principal (interfaces `IParticleEmitterInitializeModule` et `IParticleEmitterUpdateModule`, implementees par `FixedParticleEmitterRuntimeModules`) est construite.

## Direction V2 modulaire

La V2 doit transformer les modules fixes V1 en pipeline interne plus explicite, sans casser l'UX V1 ni les assets existants.

Objectif de decoupage:
- Spawn: decide combien de particules naissent et quand
- Shape: produit position et direction de spawn
- Initialize: ecrit les valeurs initiales de lifetime, speed, size, color, rotation, custom data
- Update: modifie velocity, position, size, color, alpha, frame, forces et events pendant la vie
- Render: convertit l'etat particule en packets, materiaux ou draw data

Mapping V1 vers V2:
- `ParticleEmissionModule` -> `RateOverTimeSpawnModule` et `BurstSpawnModule`
- `ParticleShapeModule` -> `ShapeSpawnModule`
- `ParticleInitialModule` -> modules initialize lifetime, velocity, size, rotation et color
- `ParticleSimulationModule.Gravity` / `Drag` -> modules update force et drag
- `SizeOverLifetime`, `AlphaOverLifetime`, `VelocityOverLifetime`, `ColorOverLifetime` -> modules update curve/gradient
- `ParticleRendererModule` -> `BillboardRenderModule`
- `ParticleFlipbookModule` -> module render/update de frame sheet

## Regles de migration

Compatibilite:
- les assets V1 doivent continuer a loader sans champ `modules`
- les nouveaux champs restent optionnels avec defaults stables
- un bump de version doit conserver une migration deterministic et testee
- l'editeur ne doit pas reecrire massivement les assets si aucune edition utilisateur n'a lieu

Implementation runtime:
- commencer par des interfaces internes, pas une API publique de plugin
- garder les modules V1 comme facade authoring tant que l'UX n'est pas prete
- compiler les modules fixes V1 en une sequence runtime preallouee au rebuild de l'instance
- ne pas allouer dans Update/Draw: pas de LINQ, pas de closures, pas de List/Dictionary creee par frame
- conserver les pools de particules et les buffers de render packets existants

Implementation editeur:
- presenter d'abord les modules V1 comme sections stables de l'inspector actuel
- ajouter la stack de modules seulement quand l'ordre, l'undo/redo et la serialization sont clairs
- tout nouveau module visible doit avoir un preset ou un sample minimal
- les diagnostics automation doivent continuer a couvrir preview, hot reload, undo/redo et smoke render

Validation attendue:
- tests de round-trip JSON V1 -> courant
- tests d'equivalence entre modules fixes V1 et adapters V2
- tests de simulation sans allocations evitables dans les hot paths critiques
- build solution editor
- smoke preview sur un asset particule existant

## Plan de transition recommande

1. Ajouter des interfaces internes de module runtime et des adapters V1 sans changer le JSON public.
2. Compiler `ParticleEmitterDefinition` en pipeline runtime prealloue pendant `ParticleRuntimeInstance` rebuild.
3. Ajouter des tests d'equivalence module par module avec les comportements V1 actuels.
4. Introduire un champ JSON optionnel `modules` dans une version future, tout en conservant les champs fixes.
5. Faire lire l'editeur depuis les champs fixes ou `modules`, mais n'ecrire `modules` que pour les nouveaux assets opt-in.
6. Deplacer progressivement l'UX inspector vers une stack de modules, avec undo/redo et samples.
