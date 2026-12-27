# Proposal

## Why

Trois formes très courantes manquent aux effets :

- **un panneau étiré par la vitesse** : étincelles, pluie, traits de lumière qui convergent ou s'écartent, avec un dégradé d'un bout à l'autre. Un panneau garde aujourd'hui sa taille et tourne seulement dans le plan de l'écran ;
- **un ruban derrière chaque particule** : comète, filet de lumière, traînée de fumée ;
- **un ruban derrière un élément d'effet qui se déplace** : projectile, orbe, maillage en mouvement.

Le `trail` d'un `.vfx` existe (ADR-0380), mais il balaie une bande entre deux points d'un os. Il n'a ni largeur variable, ni mode face à la caméra, ni soustractif, et il ne suit ni un point libre, ni un autre élément. La documentation des particules note l'absence du reste : « No stretched or velocity-aligned billboards, ribbons » (`docs/engine/particle-system-features.md`, Limits).

Équivalents modernes, lus dans les documentations officielles :

- Unity, [Renderer](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRendererModule.html) : `Stretched Billboard`, `Speed Scale`, `Length Scale` ;
- Unity, [Trails](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysTrailsModule.html) : durée, distance minimale entre deux points, `Die With Particles`, largeur et couleur le long du ruban ;
- Unity, [Trail Renderer](https://docs.unity3d.com/6000.0/Documentation/Manual/class-TrailRenderer.html) : `Alignment : View`, le ruban fait face à la caméra ;
- Unreal Niagara, [ENiagaraRibbonFacingMode](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Plugins/Niagara/ENiagaraRibbonFacingMode) : face à l'écran, ou côté donné (`Custom Side Vector`) ;
- Godot : `RibbonTrailMesh` pour les traînées de particules.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Mode de rendu `StretchedBillboard`** d'un émetteur, avec `length_scale`, `speed_scale` et une couleur pour chaque bout.
- **Module `trail` d'un émetteur** : un ruban face à la caméra derrière chaque particule, avec durée, distance minimale entre points, largeur et couleur variables, texture propre, gigue latérale.
- **Mode `line` de l'élément `trail` d'un `.vfx`**, à côté du mode bande actuel. Il suit un point d'ancrage complet ou un autre élément du même effet, avec une largeur variable et la même gigue.
- **Largeur face à la caméra ou selon un axe donné**, pour les deux rubans : un ruban vertical qui s'amincit derrière un point en orbite, par exemple.
- **Mélange `subtractive`** autorisé pour un élément `trail`, dans les deux modes.
- **Formats** : `.particle` version 8, commune au chantier ; **une seule** nouvelle version de `.vfx`, commune à ce changement, à `add-smoothed-trails` et à `add-visual-effect-beam`, celle qui suit le dernier numéro du chantier des éléments d'effet (voir « Coordination »).
- **Éditeur** : tous les réglages dans les deux inspecteurs, avec annulation, sauvegarde et aperçu.
- **Démonstration** : `ParticleModulesDemo` et `EffectAssetDemo`.

Aucun changement incompatible : un `trail` existant se lit, se dessine et s'écrit à l'identique.

### Faits vérifiés

- Le moteur de rendu des particules dessine déjà des quads explicites, un paquet par segment (`EffectTrailComponent.cs`, ADR-0380).
- Son tri est une insertion stable, en O(n²) dans le pire cas (`ParticleRenderPacketSorter`) : un paquet par segment ne tient pas pour des centaines de rubans.
- Un quad explicite est dessiné avec le facteur de couleur 1 (`ParticleRendererComponent.HasUnitColorFactor`), donc sans intensité HDR.
- Le validateur refuse `subtractive` pour un `trail`, dans la clé `blend` et dans la piste (`VisualEffectValidator.cs:383-386` et `:771-775`).
- Un élément d'effet a un nom, facultatif et sans contrôle d'unicité (`VisualEffectElements.cs:432`).
- `EffectTrailComponent` ne redéfinit pas `OnEntityShifted`, alors que ses points sont en coordonnées du monde (ADR-0380).

### Hypothèse à lever

- Un décalage d'origine (`World.ShiftEntities`, ADR-0323) laisserait donc derrière lui un `trail` existant. La tâche 3.1 l'établit par un test avant de le corriger pour les deux modes.

### Hors périmètre

- Le lissage de la courbe : `add-smoothed-trails`. Un tube, un ruban qui relie des particules entre elles.
- Un ruban posé sur une entité hors d'un effet : un `.vfx` d'un seul élément `trail` le fait.

## Coordination

Un autre chantier modifie les éléments de `.vfx`. Fichiers partagés : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `EffectElementRenderState.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`, `docs/engine/visual-effects.md`. Ordre de fusion (décision du coordinateur du 2026-12-24) : scène et cinématiques, éléments d'effet, puis ce chantier. La partie 3 de ce changement se rebase donc sur les éléments d'effet et prend la version de `.vfx` qui suit leur dernier numéro ; ce numéro est lu dans le code à ce moment-là. Les parties 1 et 2 ne touchent pas à ces fichiers.

## Capabilities

### New Capabilities

- `particle-ribbons` : ruban derrière une particule.
- `visual-effect-trails` : mode `line` de l'élément `trail` et ses sources.
- `particle-rendering` : ce changement y ajoute le panneau étiré (la capacité est créée par `add-subtractive-particle-blend`).

### Modified Capabilities

Aucune.

## Impact

- **Runtime, particules** : `ParticleEnums.cs`, `Particle.cs`, `ParticleEmitterDefinition.cs`, `ParticleEmitterRuntime.cs`, `ParticleRuntimeInstance.cs`, `ParticleRenderPacket.cs`, `ParticleRenderPacketExtractor.cs`, `ParticleRenderSnapshot.cs`, `ParticleSystemComponent.cs`, `ParticleRendererComponent.cs`, `ParticleEffectAssetJsonSerializer.cs`, un nouveau fichier de géométrie de ruban.
- **Runtime, effets** : `EffectTrailComponent.cs`, `EffectTrailSamples.cs` et les fichiers cités dans « Coordination ».
- **Éditeur** : `ParticleAssetInspectorPanel.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`.
- **Tests** : `CasaEngine.Tests/Particles/`, `CasaEngine.Tests/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/particles.md`, `docs/engine/particle-system-features.md`, `docs/engine/visual-effects.md`.
- **Editor** : `docs/editor/particles-editor.md` et les rubriques d'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : `docs/architecture/particles.md` (rubans, paquet à plusieurs quads).
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0409](../../../docs/decisions/0409-particle-ribbons-and-stretched-billboards.md), `Proposed`, qui amende l'ADR-0380.
- **Screenshots** : panneau étiré, ruban de particule, ruban d'élément.
- **Examples** : `ParticleModulesDemo`, `EffectAssetDemo`, `Projects/SampleProject/Particles`, `Projects/SkinnedAnimationSample/Effects`.
- **Documentation validation** : `docs/documentation-coverage.md` (S19 et la ligne des effets visuels) et les contrôles de `Tools/check_docs.py`.
