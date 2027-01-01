# Proposal

## Why

Un ruban relie ses échantillons par des segments droits, un échantillon par pas de logique (ADR-0380 : « No smoothing, subdivision or live head between two samples »). Derrière une lame rapide, la logique ne donne que quelques poses : l'arc devient une ligne brisée, avec des angles bien visibles.

Équivalents modernes, lus dans la documentation officielle : le Ribbon Renderer de Niagara a un mode de tessellation réglable ([UNiagaraRibbonRendererProperties](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/NiagaraRibbonRendererProperties)) et un réglage `Curve Tension` ([How to Create a Beam Effect](https://dev.epicgames.com/documentation/unreal-engine/how-to-create-a-beam-effect-in-niagara-for-unreal-engine)).

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Un réglage `smoothing`**, facultatif, pour les trois rubans : élément `trail` en mode `band`, en mode `line`, et module `trail` d'un émetteur.
- Le ruban suit alors une **courbe lisse qui passe par chaque échantillon**, découpée pour qu'aucun segment ne dépasse une longueur donnée.
- **Formats** : les mêmes versions que `add-particle-ribbons-and-stretch`, `.particle` 8 et la nouvelle version de `.vfx`.
- **Éditeur** : le réglage dans les deux inspecteurs, avec annulation, sauvegarde et aperçu.
- **Démonstration** : le même arc rapide avec et sans lissage, dans `ParticleModulesDemo` pour une particule et dans `EffectAssetDemo` pour un effet.

Sans ce réglage, aucun ruban ne change.

### Faits vérifiés

- L'anneau d'un `trail` garde `max_samples + 1` échantillons et le dessin fait un paquet par segment (`EffectTrailSamples.cs`, `EffectTrailComponent.cs`, ADR-0380).
- Un échantillon est pris à chaque pas de l'horloge de l'effet (ADR-0380).

### Hors périmètre

- Relire la pose de l'animation entre deux pas de logique : la courbe est une approximation (design, « Risks »).
- Lisser un faisceau : sa ligne brisée est voulue.

## Capabilities

### New Capabilities

- `particle-ribbons` et `visual-effect-trails` : ce changement y ajoute le lissage (elles sont créées par `add-particle-ribbons-and-stretch`).

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : la géométrie de ruban d'`add-particle-ribbons-and-stretch`, `EffectTrailComponent.cs`, `VisualEffectElements.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `ParticleEmitterDefinition.cs`, `ParticleEffectAssetJsonSerializer.cs`.
- **Éditeur** : `ParticleAssetInspectorPanel.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`.
- **Tests** : `CasaEngine.Tests/Particles/`, `CasaEngine.Tests/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md`, `docs/engine/particle-system-features.md`.
- **Editor** : `docs/editor/particles-editor.md`.
- **Architecture** : `docs/architecture/particles.md` (courbe faite au dessin).
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0418](../../../docs/decisions/0418-smoothed-trails.md), `Proposed`, qui amende l'ADR-0380.
- **Screenshots** : l'arc avec et sans lissage.
- **Examples** : `ParticleModulesDemo`, `Projects/SampleProject/Particles`, `EffectAssetDemo`, `Projects/SkinnedAnimationSample/Effects`.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check_docs.py`.
