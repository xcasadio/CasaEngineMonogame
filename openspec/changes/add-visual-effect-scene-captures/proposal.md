# Proposal

## Why

Un effet doit parfois soulever, creuser ou faire onduler le sol sur lequel il est joué, quel que soit ce sol. Il lui faut un maillage à lui, qui porte l'image du sol courant. Aujourd'hui un élément `mesh` d'un `.vfx` montre seulement la texture de son modèle : il faudrait un effet par décor, ou du code de jeu.

Équivalents modernes : `SceneCaptureComponent2D` d'Unreal avec sa liste `show_only_actors` ([API](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/SceneCaptureComponent2D)), une caméra d'Unity ou un `SubViewport` de Godot rendus dans une texture.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`b59012862`)

- Aucune capture de scène n'existe. Le précédent le plus proche est `TileMapSurfaceComponent` : une carte de tuiles peinte dans une cible par une passe orthographique, avant les vues (`CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs`, `World.DrawTileMapSurfacesToTextures`).
- `StaticModelEffectDraw.Resolve` copie la texture du matériau du modèle à chaque dessin (`CasaEngine/Framework/Rendering/Models/StaticModelEffectDraw.cs`). Rien ne permet de la remplacer.
- `StaticEffectMaterial` est toujours dans la file transparente et n'écrit jamais la profondeur (`CasaEngine/Framework/Materials/Runtime/StaticEffectMaterial.cs`).
- La file transparente se trie par le centre des maillages (`DefaultViewPipeline.FlushRenderers`, `ViewTransparentQueue`).
- `RenderPipeline.Render` exécute déjà des demandes avant toute vue : textures d'éclairage, interfaces du monde, cartes de tuiles.
- `UnlitTexture.fx` multiplie la couleur par l'alpha à la sortie et décode le texel comme une couleur d'affichage (`ShadeEffect`).
- Le format `.vfx` est en version 10.

### Hypothèses à lever par un test

- Les shaders éclairés écrivent un alpha de 1 pour une surface opaque (tâche 1.2). Sinon la capture force la couverture.
- Une soumission faite par le jeu avant le rendu, pendant sa mise à jour, serait vidée par une passe hors écran (tâche 1.2).

## What Changes

- **`captures` dans le `.vfx`** : des images nommées, prises une fois. La source `entities` rend un groupe d'entités par une caméra déclarée.
- **`texture_capture` sur un `mesh`** : le maillage montre cette image à la place de sa texture, pendant toute sa vie.
- **`surface: opaque` sur un `mesh`** : le maillage écrit la profondeur, comme le décor qu'il remplace.
- **Éditeur** : liste des captures, caméra, choix sur le `mesh`, vignette de l'image, annulation, enregistrement, aperçu.
- **Démo, documentation et ADR-0413** (`Proposed`, commun avec `add-view-captures-and-post-process`).

Aucun changement incompatible : un fichier sans ces clés garde sa version, ses octets et son image.

### Hors périmètre

- Une capture refaite à chaque image (écran de surveillance, miroir, minicarte) et une capture posée sur une entité hors d'un effet.
- Les ombres dynamiques, le brouillard et le ciel dans l'image.
- La déformation du maillage : chantier des éléments d'effet.
- Cacher le vrai sol : une cutscene le fait avec `SetVisible`.

## Coordination

Fichiers partagés avec les trois autres chantiers :

| Chantier | Partagé |
|---|---|
| Éléments d'effet (`vfx-mesh-morph-and-paths`) | les six fichiers `.vfx` ci-dessous, `StaticModelEffectDraw.cs`, `StaticEffectMaterial.cs`, `UnlitTexture.fx` |
| Scène et cutscenes (`scene-tint-and-cutscene-tracks`) | les six fichiers `.vfx`, `WorldRuntimeSystems.cs`, `StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`, `VisualEffectPreviewViewport.cs` |
| Particules (`particle-forces-and-ribbons`) | les six fichiers `.vfx`, `ParticleRendererComponent.cs` |

Les six fichiers `.vfx` : `VisualEffectAsset.cs`, `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `VisualEffectAssetInspectorPanel.cs`. `EffectElementRenderState.cs` et `VisualEffectAssetEditing.cs` les accompagnent.

**Ordre de fusion recommandé** : ce chantier passe en dernier, après l'ordre déjà fixé pour les autres (`world-attached-ui`, scène et cutscenes, éléments d'effet, particules). Il réutilise `RenderGroupComponent` et la déformation des maillages. Le `.vfx` de la scène est en version 11 ; ce chantier prend, pour ses deux changements, la version qui suit celle des particules, lue dans le code à ce moment-là.

**Contrat proposé au chantier des éléments d'effet** : il expose `StaticModelEffectDraw.TextureOverride` (`Texture2D`, nulle par défaut), lue au dessin et substituée à la texture de tous les slots. Ce chantier possède les clés `captures`, `texture_capture` et `surface`. Si le crochet n'existe pas à la fusion, la tâche 1.4 l'ajoute sous ce nom.

## Capabilities

### New Capabilities

- `visual-effect-captures` : images prises par un effet et montrées par ses maillages.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : nouveau dossier `CasaEngine/Framework/Rendering/Captures/`, `RenderPipeline.cs`, `WorldRuntimeSystems.cs`, les quatre moteurs de rendu de composants (soumissions isolées), les fichiers de « Coordination ».
- **Éditeur** : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewViewport.cs`, `CasaEngine.EditorServices/Effects/`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/Rendering/Captures/`, `CasaEngine.Tests/EditorServices/Effects/`.
- `Entity.cs` et `CasaEngine/Framework/UI` ne sont pas modifiés. Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (captures, formule des UV, limites), `docs/engine/render-pipeline.md`.
- **Editor** : la section de l'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : `docs/architecture/render-pipeline.md` (passe de capture, soumissions isolées).
- **Tutorials** : aucun ; la page moteur porte l'exemple.
- **ADR** : [ADR-0413](../../../docs/decisions/0413-an-effect-captures-the-scene-and-the-view-as-named-images.md), `Proposed`, et l'index.
- **Screenshots** : le sol avant, soulevé, et la vignette dans l'inspecteur.
- **Examples** : `EffectAssetDemo`.
- **Documentation validation** : contrôles de `Tools/check-docs.sh` ; ligne S10 de `docs/documentation-coverage.md` et celle des effets visuels.
