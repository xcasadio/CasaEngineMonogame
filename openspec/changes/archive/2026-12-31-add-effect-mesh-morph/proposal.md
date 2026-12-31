# Proposal

## Why

Un `mesh` d'effet se déplace, tourne et change d'échelle, mais sa forme est figée. Une bulle qui se gonfle, un sol qui ondule, un cristal qui éclate en morceaux ou un rocher qui se brise ne peuvent pas être joués par un `.vfx`.

Le moteur sait déjà mélanger des cibles de morphing pour les modèles à squelette (`MorphTarget`, `MorphClip`, `MorphVertexApplicator`, `SkinnedMeshAnimationRuntime`, ADR-0026). Mais le lecteur glTF unique (`GltfRiggedModelReader`, ADR-0298) ne lit ni cible ni courbe de poids, le `.staticModel` n'a pas de place pour elles, et l'élément `mesh` ne les joue pas.

Les besoins connus demandent :

- une forme A qui devient une forme B, puis tient ;
- un éclatement ou une déformation calculés d'avance dans l'outil de création : une centaine de formes, une par clé, deux poids non nuls à la fois, jusqu'à 480 sommets environ ;
- une ondulation par deux cibles dont les poids suivent un sinus et un cosinus : des poids hors de [0, 1], négatifs compris ;
- la couleur des sommets animée en même temps que la position.

Équivalents modernes : les cibles de morphing et la propriété animée `weights` de [glTF 2.0](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/Specification.adoc), les `blend_shapes` de Godot ([MeshInstance3D](https://docs.godotengine.org/en/stable/classes/class_meshinstance3d.html)), les BlendShapes d'Unity, les Morph Targets et les Vertex Animation Textures d'Unreal.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Import** : les cibles (`POSITION`, `COLOR_0`) et les animations de poids d'un glTF sans squelette entrent dans le `.staticModel`. Un fichier dont les seules animations sont des poids s'importe en modèle statique, et non plus en modèle à squelette.
- **`.staticModel`** : données additives `morph` (par maillage) et `morph_clips` (par modèle).
- **`.vfx`** : l'élément `mesh` accepte `morph` : `clip`, `speed`, `loop`, `start_seconds`. Clés de la version 12.
- **Runtime** : mélange sur le processeur, dans un tampon de sommets propre à l'élément, sans allocation par image.
- **Éditeur** : clips listés dans le document du modèle, choix du clip dans l'inspecteur de l'effet, aperçu.

### Faits vérifiés

- glTF ne limite ni le nombre de cibles ni la valeur des poids, exige que chaque attribut d'une cible existe dans la primitive, et demande de borner `COLOR_0` à [0, 1] après mélange (spécification 2.0, « Morph Targets »).
- L'import classe en modèle à squelette tout fichier qui a une animation (`EditorAssetImportService.IsRig`, `:407-412`).
- Les techniques d'effet de `UnlitTexture.fx` lisent la position, les coordonnées de texture et la couleur, pas la normale.
- MonoGame DesktopGL 3.8.5.1, la version du moteur, déclare `SupportsVertexTextures = false` (« For now, until we implement vertex textures in OpenGL », `GraphicsCapabilities.OpenGL.cs:117`) : une texture d'animation de sommets n'y est pas lisible.

### Mesures

Prototype hors dépôt, .NET 9, un cœur de la machine de développement ; meilleur de sept passes :

| Sommets | Cibles | Actives | Position | Position et couleur |
|---:|---:|---:|---:|---:|
| 309 | 2 | 2 | 0,4 µs | 1,6 µs |
| 480 | 100 | 2 | 0,8 µs | 2,6 µs |
| 480 | 100 | 8 | 2,1 µs | 5,6 µs |
| 480 | 100 | 100 | 25 µs | 43 µs |
| 10 000 | 100 | 2 | 16 µs | 50 µs |

Le nombre de cibles ne coûte que de la mémoire ; seul le nombre de cibles **actives** coûte du temps. Le prototype n'alloue rien. L'envoi à la carte graphique (17 Kio par image pour 480 sommets) n'est pas mesuré.

### Hors périmètre

- Le morphing des modèles à squelette lu d'un glTF : le lecteur commun le rendra possible, mais son runtime n'est pas touché ici.
- Un modèle qui anime à la fois ses nœuds et ses poids ; le morphing d'un modèle statique éclairé, hors d'un effet.
- Un éclatement calculé pendant le jeu : le hasard est le même à chaque lecture.
- Un éditeur de cibles.

## Coordination

- Fichiers partagés avec le chantier des particules : ceux que cite `add-effect-mesh-background-layer`.
- Avec le chantier de la teinte du décor : `StaticModelComponent.cs` et `StaticModelSubMeshComponent.cs`. Le moteur de rendu (`StaticMeshRendererComponent.cs`) et les shaders ne changent pas.
- Avec le chantier des captures : la déformation est faite sur le processeur, dans le tampon de sommets. Un maillage opaque déformé est donc juste dans la passe de profondeur, sans changer `SceneDepth.fx`.

## Capabilities

### New Capabilities

- `effect-mesh-morph` : import, stockage et lecture des cibles de morphing d'un maillage d'effet.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `GltfRiggedModelReader.cs`, `RiggedModel.cs`, `StaticModel.cs`, `StaticModelMesh.cs`, `StaticModelComponent.cs`, `StaticModelSubMeshComponent.cs`, un nouveau mélangeur, les fichiers des effets.
- **Import et éditeur** : `EditorAssetImportService.cs`, `RiggedModelToStaticModelConverter.cs`, `EditorAssetJsonSerializer.cs`, `StaticModelAssetDocumentPanel.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`.
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/EditorServices/`, tests du lecteur glTF.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md`, `docs/engine/models.md` (format et import), `docs/engine/animation-deformer-support-policy.md` (les modèles statiques d'effet).
- **Editor** : `docs/editor/models-editor.md`.
- **Architecture** : `docs/architecture/models.md`.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0410](../../../docs/decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md), `Proposed`.
- **Screenshots** : une capture du sample.
- **Examples** : `Projects/SkinnedAnimationSample/Effects/MorphShapes.vfx` et ses glTF.
- **Documentation validation** : `docs/documentation-coverage.md` (S13 et les effets visuels) et les contrôles de `Tools/check-docs.sh`.
