# Proposal

## Why

Deux besoins portent sur la texture d'un `mesh` d'effet.

- **La faire défiler.** Un flux d'énergie, une onde ou un rideau de lumière déplacent leurs coordonnées de texture au rythme de l'effet. Le défilement existe dans le matériau (`uv_scroll_velocity`, ADR-0324), à l'horloge du monde : il ignore l'horloge de l'effet, ses clés, son départ et sa fin. De plus, l'effet remplace le matériau par le sien (`StaticModelEffectDraw.Resolve`), dont la transformation ne porte que la case du flipbook (`StaticModelEffectDraw.cs:109`, `VisualEffectRuntime.ApplyFlipbook`).
- **La recevoir à l'exécution.** Un effet qui soulève ou ondule une image de la scène a besoin d'une texture qui n'existe pas dans le projet : elle est produite pendant le jeu. `Resolve` prend toujours la texture du matériau (`StaticModelEffectDraw.cs:148-167`) : aucun code du moteur ne peut lui en donner une autre.

Équivalents modernes : `uv1_offset` d'un matériau de Godot ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)), le `Panner` d'Unreal et `Material.SetTextureOffset` d'Unity (sources citées par l'ADR-0324) ; un paramètre de texture posé pendant le jeu.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Piste `uv_offset`** d'un `mesh` : clés `{ "x", "y" }` en tailles de texture, avec les lois, le `scale_by`, `min` et `max` de toutes les pistes.
- **`StaticModelEffectDraw.TextureOverride`** : une `Texture2D`, nulle par défaut, lue au dessin et substituée à la texture de tous les emplacements du modèle. C'est la seule entrée ; aucune clé de `.vfx` ne la nomme ici.
- La piste entre dans la version 12 de `.vfx`.
- Éditeur : la piste dans Tracks et dans la timeline.

### Faits vérifiés

- Le shader applique déjà `EffectUvTransform` (échelle et décalage) à chaque technique d'effet (`StaticEffectMaterial.Bind`) : aucun shader ne change.
- Les valeurs de dessin d'un effet sont affichées par pas, sans interpolation, sur une horloge de rendu (`EffectElementRenderState.cs`, ADR-0378).
- `EffectTrackKind` n'a pas de vecteur à deux nombres (`EffectTrack.cs:6-22`).

### Hors périmètre

- **La capture et ses clés** `captures`, `texture_capture` et `surface` : le chantier des captures (ADR-0413) les possède et les définit. Ce changement donne seulement l'entrée qui reçoit l'image.
- La rotation et l'échelle animées des coordonnées, une transformation par texture.
- `uv_offset` sur `bound_meshes`, `particles` et `trail`.

## Coordination

- **Contrat avec le chantier des captures** : il pose `TextureOverride`, reste propriétaire de la texture et la garde vivante tant que l'effet est dessiné. Son `surface: opaque` conserve `TextureOverride` et `uv_offset`.
- Fichiers partagés avec le chantier des particules : ceux que cite `add-effect-mesh-background-layer`. Avec le chantier des captures : `StaticModelEffectDraw.cs`, `StaticEffectMaterial.cs`.

## Capabilities

### New Capabilities

- `effect-mesh-texture-inputs` : décalage animé et texture d'exécution d'un maillage d'effet.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `EffectTrack.cs`, `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `EffectElementRenderState.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `StaticModelEffectDraw.cs`.
- **Éditeur** : `VisualEffectAssetEditing.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectTimelineProjection.cs`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/EditorServices/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (piste, `TextureOverride`, limites).
- **Editor** : la rubrique « Editor » du même document.
- **Architecture** : aucun changement.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0414](../../../docs/decisions/0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md), `Proposed`.
- **Screenshots** : une capture du sample.
- **Examples** : `Projects/SkinnedAnimationSample/Effects/TextureFlow.vfx`. La texture d'exécution est montrée par le sample du chantier des captures.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check-docs.sh`.
