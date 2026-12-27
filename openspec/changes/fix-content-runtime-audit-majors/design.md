## Context

Trente-deux défauts de contenu et d'exécution, presque tous à correction locale. Le détail des faits est dans `proposal.md`.

## Goals / Non-Goals

**Goals:** un correctif minimal, un test rouge avant et une documentation juste par défaut. Les fermetures du jeu d'abord, les défauts sans effet trouvé en dernier.

**Non-Goals:** refactor, changement de format, optimisation générale, nouvelle API publique.

## Decisions

### Réponses de l'auteur (2026-12-25)

- Donnée fausse : avertir une fois, refuser seulement ce qui ne peut pas marcher (S13-D3, S13-D7, S14-D6, S15-D5, S15-D6, S16-D5, S16-D6, S19-D2).
- Valeur hors limites : corrigée comme aujourd'hui, avec un avertissement.
- Modèles qui partagent un fichier 3D : indépendants ; cela amende ADR-0445 (S13-D2).
- Rechargement à chaud des shaders : réparé en OpenGL (S12-D5, S13-D6, S15-D30). Son code reste dans le moteur pour l'instant.
- Aucun `[Obsolete]` : `DrawDirectly` est supprimé (S15-D4).
- Erreur de dessin : arrêter le Play, ailleurs continuer et l'écrire une seule fois. Un autre changement traite ce cas général ; S12-D2 et S13-D7 retirent ici deux de ses causes.

### Fonds et animation 2D

- **S18-D1** : attraper l'échec du chargeur dans `ResolveTextures` des deux composants, comme `EffectQuadComponent.ResolveTextures`. La règle de repli existante s'applique alors, et le message donne la cause. Cette méthode ne tourne qu'au changement des couches, donc l'avertissement ne se répète pas.
- **S18-D2** : tant que la largeur ou la hauteur du canevas est nulle ou négative, les couches ne sont ni avancées ni dessinées. Un avertissement, réarmé par `SetConfiguration`. Autre choix écarté : lever dans `SetLayers`, qui casserait un jeu qui configure après.
- **S16-D5** : `TryGetProfileId`, puis `Trigger`, même principe que S15-D27 dans `fix-audit-leftovers`. L'avertissement nomme l'animation et le profil et part à la création des corps, qui sont gardés ensuite.
- **S16-D3** : un identifiant vide est ignoré sans message. Un sprite inconnu est mémorisé dans un ensemble du composant, vidé au changement d'animation ; pas d'allocation une fois l'erreur dite.
- **S16-D6** : tri stable au chargement, seulement si l'ordre est faux, avec un avertissement par fichier. Un fichier correct ne change pas. La spec actuelle dit que ces clés ne sont pas triées : elle est modifiée.
- **S16-D2** : `>=`. La spec le dit déjà (« atteint sa durée »).

### Modèles et animation squelettique

- **S13-D2** : `SkinnedMesh` garde son squelette et ses animations quand le `.model` en déclare, ou quand il ajoute des événements ; sinon il lit ceux du `RiggedModel`. `SkinnedMeshAnimationRuntime` reçoit ce couple par un constructeur interne de plus ; l'actuel reste. `SkinnedMeshComponent` compare le squelette et les animations du `SkinnedMesh`, pas seulement leur nombre. Le contrôle des articulations de `OverrideRuntimeAnimationAssets` devient une méthode interne partagée, avec les mêmes messages. `OverrideRuntimeAnimationAssets` garde son effet : trois démos, beaucoup de tests et un jeu l'appellent sur un modèle sans animations propres. Autre choix écarté : copier tout le `RiggedModel`, qui dupliquerait la géométrie et la propriété des textures.
- **S13-D7** : contrôle à la fin de `StaticModelMesh.Load`, avec les règles de `GetDrawCenter`. Un maillage faux garde sa place et ses emplacements de matériau dans le modèle, mais n'est jamais soumis au dessin. Une erreur, avec le nom du maillage. Autre choix écarté : refuser tout le modèle.
- **S13-D3** : contrôle du nombre d'articulations avant l'écriture dans les tableaux, avec un message qui donne le fichier, le nombre et la limite. Le chargement échoue, comme aujourd'hui.
- **S14-D6** : une clé sans `value` est ignorée ; les autres valeurs absentes gardent leur défaut. Un avertissement par fichier, qui regroupe les champs. Pour le retargeting, seul le nom inconnu est signalé.
- **S14-D5** : un avertissement par modèle illisible et par ouverture de panneau. La recherche dans le catalogue ne change pas.

### Matériaux et shaders

- **S12-D4** : `MaterialCompiler` avertit avec le nom du matériau, le rôle (texture ou parent), l'identifiant et la cause. L'instance retient les couples déjà signalés, car l'aperçu recompile à chaque réglage. `TryLoadMaterialAsset` et `MaterialDependencyIndex` disent le fichier et la cause.
- **S12-D2** : l'identifiant en échec est retenu dans `ShaderManager`, et oublié par `Invalidate`, `Clear`, le remplacement de l'effet dans `AssetContentManager` et son ajout au catalogue (relecture : un effet de projet réparé restait absent). L'objet garde le shader de secours.
- **S12-D3** : l'aperçu passe par une `MaterialCache` à lui. `RecompileRuntimeMaterial` rend déjà les prises précédentes et `Clear` rend le reste à la fermeture. Aucune API nouvelle. `MaterialDemo` n'est pas modifiée : elle compile une fois par matériau.
- **S12-D5, S13-D6** : `EditorShaderSourceHotReloadService` compile toujours en `DesktopGL`, comme `ProjectEffectSet`, et ne lit plus `/platform` dans `Content.mgcb`. `ShaderWrapper` ne libère que l'effet reçu par un `ReplaceEffect` précédent, jamais celui du constructeur. Le ciel clone son effet au chargement, comme `Line3dRendererComponent.cs:69`.
- **S15-D30** : `SpriteRendererComponent` clone aussi son effet au chargement. Cette tâche passe avant la précédente, qui rend le rechargement réellement actif.
- **S12-D1, S13-D4** : délégués gardés dans des champs, nom de technique mémorisé par clé, réserve de `MeshInfo` comme pour le skinné (`_freeMeshInfos`), boucle `for` indexée.

### Sprites, particules, Tiled

- **S15-D7, S16-D4, S19-D4, S19-D5** : le panneau écrit lui-même l'avertissement dans son `TryLoadAsset`. La signature ne change pas, `GameEditor.cs` n'est pas touché, et les vignettes et commandes distantes en profitent. `ThumbnailCache` retient déjà un échec, donc pas de répétition par image.
- **S15-D6** : le champ est contrôlé dans les trois `Load`, sans toucher à `JsonHelper`.
- **S15-D2** : rendre le sprite avant de le remplacer et dans `Detach`.
- **S15-D3** : sauver et remettre les états, comme `SpriteRendererComponent.Flush`.
- **S15-D4** : suppression de la méthode et de son test ; la fenêtre neutre reste testée sur les autres chemins de dessin.
- **S19-D2** : le chargeur appelle `Validate` et écrit une fois les problèmes avec le fichier. `ParticleSystemComponent` attrape l'échec de construction d'un effet venu d'un asset : une erreur, aucun effet affiché, prise rendue. Un effet donné par code continue de lever.
- **S19-D3** : un avertissement dans `TryAcquireTexture` ; l'échec est déjà mis en cache.
- **S17-D4** : le pas reste 0,1 jusqu'à dix couches ; au-delà, il devient 1 divisé par le nombre de couches. Même règle, séparément, pour les calques d'objets. Les cartes déjà importées ne changent pas.

### Parallélisme

Sept voies sans fichier de code, de test ni de document commun, puis une voie H.

| Voie | Tâches | Fichiers principaux |
|---|---|---|
| A | 1.1, 1.2 | `ScrollingLayerComponent`, `ScrollingLayerService`, `CellularLayerComponent` |
| B | 2.1 à 2.5 | `AnimatedSpriteComponent`, `Animation2dData`, `Animation2dCompositionSampler`, `Animation2dAssetInspectorPanel` |
| C | 3.1 à 3.5 | `SkinnedMesh`, `RiggedModel`, `SkinnedMeshComponent`, `SkinnedMeshAnimationRuntime`, `StaticModelMesh`, `StaticModelSubMeshComponent`, `GltfRiggedModelReader`, `AnimationClipAsset`, `AnimationClipPreviewPanel` |
| D | 4.1 à 4.5 | `MaterialCompiler`, `ShaderManager`, `ShaderVariantLibrary`, `ShaderWrapper`, `StaticMeshRendererComponent`, `MaterialPreviewViewport`, `GameEditor` |
| E | 5.1 à 5.7 | `SpriteRendererComponent`, `Renderer2DComponent`, `DepthSortable2DComponent`, `SpriteData`, `SpriteAssetInspectorPanel` |
| F | 6.1 à 6.3 | `ParticleSystemComponent`, `ParticleRendererComponent`, `ParticleAssetInspectorPanel` |
| G | 7.1 | `TiledMapImporter` |
| H | 8.1, 8.2 | `GameEditor`, `StaticMeshRendererComponent`, `StaticModelSubMeshComponent` : après C et D |

Une seule dépendance entre voies parallèles : 4.4 attend 5.1. `tasks.md`, `docs/documentation-coverage.md` et l'index des ADR sont écrits par plusieurs voies, sur des lignes distinctes. Les tests graphiques ne tournent jamais en même temps.

### Ordre avec les autres changements

- **`fix-audit-leftovers` passe d'abord.** Fichiers communs : `AnimationClipPreviewPanel` (ses 7.3 et 7.4, notre 3.5), `GameEditor.cs` (ses 9.x, nos 4.1 et 8.1), et les documents d'animation squelettique, de sprites et de cartes de tuiles. Notre 2.1 reprend le principe de sa 4.2.
- **Les changements issus des deux autres relectures** (S01 à S11, S22 et suivants) touchent aussi `GameEditor.cs`, `CasaEngineGame.Draw` et `JsonHelper`. La clé nommée par `JsonHelper` (S09-D1) passe avant notre 5.4, qui se réduit alors à ce qui manque encore. L'avertissement général de `OnContentBrowserFileOpened`, s'il est ajouté, passe avant 8.1 : ne pas écrire deux fois la même erreur.
- **`remove-unused-ai-code`** : aucun fichier commun connu.

## Risks / Trade-offs

- S13-D2 change quelles animations un modèle reçoit quand deux modèles partagent un fichier 3D → tests dans les deux ordres de chargement ; un jeu qui comptait sur le partage perdrait des animations, aucun cas trouvé.
- Un effet de particules impossible à construire devient invisible au lieu d'arrêter le chargement → erreur explicite avec le fichier.
- Le journal montre des avertissements nouveaux sur des données fausses mais tolérées → un seul par fichier ou par cause.
- S16-D6 trie des données jusque-là lues dans l'ordre du fichier → aucun des 393 `.anim2d` du dépôt n'est en désordre.
- Le rechargement à chaud n'a jamais été essayé en OpenGL → essai à la main par l'auteur, la tâche reste 🧪 jusque-là.
- `DrawDirectly` supprimé casse la compilation d'un projet inconnu qui l'appellerait → aucun appel dans les cinq projets lus.

## Migration Plan

Aucune migration de données. Une voie se retire en annulant ses commits, sauf 5.1 et 4.4, qui vont ensemble. Les jeux prennent le changement par leur référence du moteur, sans modification.

## Open Questions

Aucune question ne bloque. Les trois défauts écartés le restent (auteur, 2026-12-25). L'ordre commun aux quatre changements de la relecture est dans `openspec/changes/fix-editor-file-safety/ordre-execution.md`.
