# Proposal

## Why

Un halo, un disque ou un bouclier modelés doivent faire face à la caméra ; un voile de lumière, un tunnel ou une image d'effet doivent rester devant elle, avec une taille en part de l'image. Seuls les panneaux de particules font face à la caméra aujourd'hui (`ParticleRendererComponent.cs:244-245`). Un jeu devrait donc recalculer la pose de ces éléments à chaque image, dans son propre code, et pour chaque vue.

Équivalents modernes : `Render Alignment` d'Unity, « View : Particles face the Camera plane » et « Facing : Particles face the direct position of the Camera » ([Renderer module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRendererModule.html)) ; `billboard_mode` de Godot ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)) ; un canevas « Screen Space - Camera » d'Unity, posé à une distance donnée devant une caméra ([Canvas](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/UICanvas.html)).

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **`facing`** d'un `mesh` : `none` (défaut), `camera_plane`, `camera_position` ou `camera_yaw`.
- **Ancre `camera`** d'un `mesh` ou d'un `particles` : une nouvelle source d'ancre, avec `distance` et `unit` (`meters`, `view_height` ou `view`).
- Le calcul se fait au dessin, pour chaque vue. Clés de la version 12.
- Éditeur : lignes dans l'inspecteur, aperçu avec la caméra de la fenêtre.

### Faits vérifiés

- `World.Draw` est appelé une fois par vue et expose sa caméra par `CurrentRenderFrame` (`World.cs:1524-1571`) ; `StaticModelSubMeshComponent.Draw` et `ParticleSystemComponent.Draw` s'exécutent à l'intérieur.
- Les entités dessinées sont celles que l'index spatial trouve dans la vue (`World.cs:1533-1545`). Aucun mécanisme ne garde une entité toujours visible : `AlwaysVisible` d'un émetteur n'est lu par aucun autre code du moteur.
- En simulation `Local`, une particule est placée au dessin par la matrice de l'émetteur, mais sa taille ne suit pas l'échelle de cette matrice (`ParticleRenderPacketExtractor.cs:46-90`). En `World`, elle garde une position absolue, commune à toutes les vues.

### Hors périmètre

- **Les particules en maillage face à la caméra** : `renderer.mesh_alignment` d'`add-mesh-particle-rotation`, dans le chantier des particules, avec la même loi. Un groupe de halos passe donc par un seul émetteur.
- Un ruban ou un trait face à la caméra : le même chantier.
- Une image par-dessus l'interface : les couches de l'écran (ADR-0391).

## Coordination

- **Une seule loi, une seule fonction** pour un maillage face à la caméra, accord des deux chantiers : le modèle prend l'orientation de la caméra, son avant (`Vector3.Forward`, −Z) dans le sens du regard, donc sa face +Z vers la caméra et son haut sur celui de la caméra. La fonction `CameraFacing.PlaneOrientation` est apportée par le premier fusionné, celui-ci selon l'ordre recommandé.
- Fichiers partagés : ceux que cite `add-effect-mesh-background-layer`, plus `ParticleSystemComponent.cs` (chantier des particules) et `StaticModelSubMeshComponent.cs` (chantier de la teinte du décor).
- Un `trail` qui suit un élément du même effet ne peut pas suivre un élément à ancre `camera` : sa position dépend de la vue. Le chantier des particules ajoute ce refus.

## Capabilities

### New Capabilities

- `effect-view-placement` : éléments d'effet orientés vers la caméra ou placés dans son repère.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : un nouveau `CameraFacing.cs`, `VisualEffectElements.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `StaticModelEffectDraw.cs`, `StaticModelSubMeshComponent.cs`, `ParticleSystemComponent.cs`, `World.cs`.
- **Éditeur** : `VisualEffectAssetEditing.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewViewport.cs`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/EditorServices/Effects/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md` (orientation, ancre, limites).
- **Editor** : la rubrique « Editor » du même document.
- **Architecture** : `docs/architecture/render-pipeline.md` (éléments ancrés à la vue, hors de l'index spatial).
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0412](../../../docs/decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md), `Proposed`.
- **Screenshots** : une capture à deux vues.
- **Examples** : `Projects/SkinnedAnimationSample/Effects/CameraFrame.vfx`.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check-docs.sh`.
