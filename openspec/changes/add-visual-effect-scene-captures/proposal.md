# Proposal

## Why

Un effet doit parfois soulever, creuser ou faire onduler le sol sur lequel il est joué, quel que soit ce sol. Il lui faut un maillage à lui, qui porte l'image du sol courant. Aujourd'hui un élément `mesh` d'un `.vfx` montre seulement la texture de son modèle : il faudrait un effet par décor, ou du code de jeu.

Un effet doit aussi couper une entité en deux : son image, telle que le joueur la voit, est figée sur deux panneaux qui se séparent en une demi-seconde environ. Il lui faut l'image de l'entité seule, par la caméra de la vue, sans son décor.

Un effet doit enfin reprendre un groupe de personnages sur une surface en mouvement, figé ou vivant, et le nombre de ses membres peut changer d'une partie à l'autre.

Équivalents modernes : `SceneCaptureComponent2D` d'Unreal avec sa liste `show_only_actors` ([API](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/SceneCaptureComponent2D)), une caméra d'Unity ou un `SubViewport` de Godot rendus dans une texture.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

### Faits vérifiés (`8741947ee`)

- Avant ce change, aucune capture de scène n'existait ; la passe (partie 1 des tâches) est sur `feat/effect-captures`. Le précédent le plus proche est `TileMapSurfaceComponent` : une carte de tuiles peinte dans une cible par une passe orthographique, avant les vues (`TileMapSurfaceComponent.DrawToTexture`, appelé par `RenderPipeline.Render`).
- `StaticModelEffectDraw.TextureOverride` (ADR-0414) remplace la texture de tous les emplacements d'un modèle. Seul du code la pose : aucun `.vfx` ne sait en choisir une.
- Un `mesh` a déjà `morph`, des pistes de pose et d'UV, `facing`, une ancre de caméra et un trajet entre deux ancres (ADR-0396, 0410 à 0412, 0414).
- Un groupe de rendu existe (`RenderGroupComponent`, ADR-0436) ; il ne porte qu'une teinte.
- `StaticEffectMaterial` est toujours dans la file transparente et n'écrit jamais la profondeur (`StaticEffectMaterial.cs:33-36`). Cette file se trie par le centre des maillages (`StaticMeshRendererComponent.FlushForeground`, `DefaultViewPipeline.cs:225`).
- `RenderPipeline.Render` exécute déjà des demandes avant toute vue : textures d'éclairage, interfaces du monde, cartes de tuiles.
- `UnlitTexture.fx:190` décode le texel d'un effet comme une couleur d'affichage.
- Les shaders éclairés écrivent l'alpha de la texture, même pour un matériau opaque (`LitForward.fx`, `LitPbr.fx`) : l'alpha d'une image rendue n'est pas une couverture.
- Chaque moteur de rendu vide toutes ses soumissions à la fin de son dessin (`StaticMeshRendererComponent.Flush`, `SkinnedMeshRendererComponent.Flush`, `SpriteRendererComponent.FlushCore`, `ParticleRendererComponent.Flush`) : sans isolation, une passe hors écran perdrait celles du jeu.
- `RenderTargetPool` ne libère rien de lui-même ; seules les clés suivies par `RenderPipeline.ReleaseUnusedHdrTargets` le sont (`RenderPipeline.cs:1080`).
- Le format `.vfx` est en version 12 (`VisualEffectAsset.cs:19`).

## What Changes

- **`captures` dans le `.vfx`** : des images nommées. La source `entities` rend des entités désignées par une caméra orthographique déclarée.
- **`update`** : `once` (défaut), figée à un instant, ou `every_frame`, redessinée à chaque rendu.
- **`group`** à la place de `targets` : les membres d'un groupe de rendu existant.
- **Deux choix explicites** par image : la caméra, `declared` (défaut) ou `view` ; le fond, opaque (défaut) ou transparent (`transparent: true`).
- **`anchor: { "capture": … }` sur un `mesh`** : un panneau posé exactement là où la vue montrait l'entité.
- **`texture_capture` sur un `mesh`** : le maillage montre cette image à la place de sa texture, pendant toute sa vie.
- **`surface: opaque` sur un `mesh`** : le maillage écrit la profondeur, comme le décor qu'il remplace.
- **Éditeur** : liste des captures, caméra, choix sur le `mesh`, vignette de l'image, annulation, enregistrement, aperçu.
- **Démo, documentation et ADR-0413** (`Proposed`, commun avec `add-view-captures-and-post-process`).

Aucun changement incompatible : un fichier sans ces clés garde sa version, ses octets et son image.

### Hors périmètre

- Une capture posée sur une entité hors d'un effet (écran de surveillance, miroir, minicarte), et la cadence réglable d'une image mise à jour.
- Une action de cutscene propre aux captures : `PlayEffect` suffit.
- Les ombres dynamiques et le ciel dans l'image ; le brouillard dans une image à caméra déclarée.
- La découpe d'un modèle en géométrie réelle : les panneaux sont plats.
- Une projection perspective déclarée.
- La déformation du maillage : chantier des éléments d'effet.
- Cacher le vrai sol : une cutscene le fait avec `SetVisible`.

## Coordination

Fichiers partagés avec les trois autres chantiers :

| Chantier | Partagé |
|---|---|
| Éléments d'effet (`vfx-mesh-morph-and-paths`) | les six fichiers `.vfx` ci-dessous, `StaticModelEffectDraw.cs`, `StaticEffectMaterial.cs`, `UnlitTexture.fx` |
| Scène et cutscenes (`scene-tint-and-cutscene-tracks`) | les six fichiers `.vfx`, `StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`, `VisualEffectPreviewViewport.cs` |
| Particules (`particle-forces-and-ribbons`) | les six fichiers `.vfx`, `ParticleRendererComponent.cs` |

Les six fichiers `.vfx` : `VisualEffectAsset.cs`, `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `VisualEffectAssetInspectorPanel.cs`. `EffectElementRenderState.cs` et `VisualEffectAssetEditing.cs` les accompagnent.

**Ordre de fusion recommandé** : ce chantier passe en dernier. Les autres (`world-attached-ui`, scène et cutscenes, éléments d'effet, particules) sont fusionnés dans `main` au 2026-12-25 ; ce chantier y est intégré par `feat/effect-captures`. Le rayon (`feat/visual-effect-beam`, ADR-0416) reste ouvert et touche les mêmes six fichiers. Versions du `.vfx`, réservées par le coordinateur : scène 11, éléments d'effet 12, ce chantier 14, pour ses deux changements ; le rayon prend la 13.

**Contrat avec le chantier des éléments d'effet** (son ADR-0414) : il expose `StaticModelEffectDraw.TextureOverride`, lue au dessin et substituée à la texture de tous les emplacements ; celui qui la pose garde la texture vivante. Ce chantier possède les clés `captures`, `texture_capture` et `surface`, et donne l'image elle-même au dessin, à la place de cette texture : elle dit si elle est linéaire et prémultipliée. L'ADR-0414 dit encore qu'une image capturée est toujours opaque : l'ADR-0413 l'amende sur ce point. L'ancre `capture` réutilise le dessin hors index et la matrice au dessin de l'ancre `camera` (ADR-0412). Ces chantiers sont fusionnés dans `main` ; la phrase de l'ADR-0414 s'aligne avec la tâche 3.4.

**Secousses de caméra** (ADR-0417) : fusionnées. Une capture à caméra déclarée ne tremble pas ; celle de la caméra de la vue suit l'image dessinée. Les deux plans le disent.

## Capabilities

### New Capabilities

- `visual-effect-captures` : images prises par un effet et montrées par ses maillages.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : nouveau dossier `CasaEngine/Framework/Rendering/Captures/`, `RenderPipeline.cs`, `CasaEngineGame.cs`, les quatre moteurs de rendu de composants et celui des lignes de débogage (soumissions isolées), un shader `CaptureCoverage.fx`, les fichiers de « Coordination ».
- **Éditeur** : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewViewport.cs`, `CasaEngine.EditorServices/Effects/`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/Rendering/Captures/`, `CasaEngine.Tests/EditorServices/Effects/`.
- `Entity.cs` et `CasaEngine/Framework/UI` ne sont pas modifiés. Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (captures, formules des UV, entité coupée en panneaux, limites), `docs/engine/render-pipeline.md`.
- **Editor** : la section de l'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : `docs/architecture/render-pipeline.md` (passe de capture, soumissions isolées).
- **Tutorials** : aucun ; la page moteur porte l'exemple.
- **ADR** : [ADR-0413](../../../docs/decisions/0413-an-effect-captures-the-scene-and-the-view-as-named-images.md), `Proposed`, et l'index.
- **Screenshots** : le sol avant, soulevé, et la vignette dans l'inspecteur.
- **Examples** : `EffectAssetDemo`.
- **Documentation validation** : contrôles de `Tools/check-docs.sh` ; ligne S10 de `docs/documentation-coverage.md` et celle des effets visuels.
