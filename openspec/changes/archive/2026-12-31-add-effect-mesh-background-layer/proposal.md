# Proposal

## Why

Un effet qui remplace le ciel, ouvre un tunnel ou pose un champ d'étoiles **derrière** les acteurs n'a pas de réglage pour le faire. La couche d'arrière-plan existe (`MeshRenderLayer.Background`, ADR-0367), avec une priorité par groupe, mais seulement sur les composants de modèle (`StaticModelComponent.cs:45-51`, `SkinnedMeshComponent.cs:65-71`). Un élément `mesh` d'un `.vfx` crée son propre `StaticModelComponent` et ne lui donne ni couche ni priorité : il reste dans la file transparente ordinaire, où un décor plus proche le cache et où il cache un acteur plus lointain.

Équivalent moderne : la file `Background` d'Unity, la priorité de tri des objets translucides d'Unreal, `render_priority` de Godot (sources citées par l'ADR-0367).

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- L'élément `mesh` accepte `render_layer` (`default` ou `background`) et `background_priority` (entier, 0 par défaut), avec le sens exact de l'ADR-0367.
- Le fondu passe par la piste `opacity`, qui existe : aucun réglage nouveau.
- Format `.vfx` version 12, **commune aux cinq changements** du chantier (voir « Coordination »).
- Éditeur : deux lignes dans le groupe « Rendering » de l'élément, annulables, avec aperçu.

### Faits vérifiés

- `AddMesh` accepte déjà ensemble un `effectDraw`, une couche et une priorité (`StaticMeshRendererComponent.cs:157-190`), et `StaticModelSubMeshComponent.Draw` transmet celles du modèle (`StaticModelSubMeshComponent.cs:93-114`).
- `BackgroundMeshPass.AddStatic` classe un matériau transparent dans la partie mélangée de son groupe (`BackgroundMeshPass.cs:80-87`).
- La passe lève une exception sur une vue sans tampon de profondeur (`BackgroundMeshPass.cs:74-77`, règle de l'ADR-0367).

### Hors périmètre

- La couche d'arrière-plan pour `particles` et `trail` : leur moteur de rendu ne connaît pas cette passe.
- Une piste de priorité.

## Coordination

- **Version 12 de `.vfx`** : ce changement est le **premier exécuté** ; il ajoute la constante, et les quatre autres y ajoutent leurs clés. La version 11 est celle du chantier de la scène, fusionné avant ; les particules prennent la 13, les captures la suivante.
- Fichiers partagés avec le chantier des particules : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `EffectElementRenderState.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`, `docs/engine/visual-effects.md`.
- **Ordre de fusion** fixé par le coordinateur : interface attachée au monde, scène et cutscenes, ce chantier, particules, captures. Le chantier de la scène ajoute un élément au `.vfx` : ses fichiers partagés sont les mêmes, et cette branche est rebasée ou fusionnée sur `main` après lui.

## Capabilities

### New Capabilities

- `effect-mesh-background-layer` : un maillage d'effet dessiné dans la couche d'arrière-plan.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`.
- **Éditeur** : `VisualEffectAssetEditing.cs`, `VisualEffectAssetInspectorPanel.cs`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/EditorServices/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (clés, version 12, limites).
- **Editor** : la rubrique « Editor » du même document.
- **Architecture** : aucun changement ; la passe est décrite par `docs/architecture/render-pipeline.md`.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0415](../../../docs/decisions/0415-effect-meshes-draw-in-the-background-layer.md), `Proposed`.
- **Screenshots** : une capture du sample.
- **Examples** : `Projects/SkinnedAnimationSample/Effects/BackgroundSky.vfx`.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check-docs.sh`.
