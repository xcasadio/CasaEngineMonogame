## Why

La relecture des défauts majeurs des systèmes S12 à S19 (matériaux, modèles 3D, animation squelettique, sprites, animation 2D, cartes de tuiles, couches de fond, particules) a confirmé 35 défauts confiés à ce changement, lus sur `56f758009`. Le code n'a pas changé depuis. Les plus graves ferment le jeu pour une image ou un nom absent.

Tout ce qui suit est lu dans le code. Rien n'a été buildé, testé ni lancé pour ce plan : les effets visibles sont déduits du code.

## What Changes

32 défauts sont planifiés, 3 sont écartés (plus bas).

### Le jeu ne se ferme plus

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S18-D1 | `ScrollingLayerComponent.cs:144-156`, `CellularLayerComponent.cs:157-168` : une image absente lève depuis `Update` | la couche ou la cellule est sautée, avec un avertissement |
| S18-D2 | `ScrollingLayerService.cs:170-196, 249-258, 325-329` : sans `SetConfiguration`, division par zéro ; `GameSession.cs:177-184` remet la configuration à zéro en fin de partie | les couches attendent leur configuration, avec un avertissement |
| S16-D5 | `AnimatedSpriteComponent.cs:926-964` : un profil de collision inconnu lève depuis `Update` | repli sur `Trigger`, avec un avertissement |
| S19-D2 | `ParticleEffectAssetLoader` ne valide rien ; `ParticleEmitterRuntime.cs:132-135` lève quand l'entité entre dans le monde | avertissement au chargement ; un effet impossible à construire n'est pas affiché, le monde se charge |

### L'erreur est dite, une seule fois

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S14-D23 | `GameEditor.cs:8136-8176, 7016-7021` : un clip abîmé ne s'ouvre pas, sans message | l'éditeur dit le fichier et la cause |
| S12-D4 | `MaterialCompiler.cs:142-145` et résolutions de texture, `MaterialDependencyIndex.cs:170`, `GameEditor.cs:8095-8133` : texture, parent ou fichier fautif passé sous silence | avertissement avec le matériau et l'identifiant ; cause à l'ouverture |
| S15-D7 | `SpriteAssetInspectorPanel.cs:293-335` : même silence pour un sprite et sa vignette | fichier et cause |
| S16-D4 | `Animation2dAssetInspectorPanel.cs:587-625` : même silence pour une animation 2D | fichier et cause |
| S19-D4 | `ParticleAssetInspectorPanel.cs:480-521` : même silence pour un effet | fichier et cause |
| S19-D5 | `ParticleSceneThumbnailRenderer.cs:227-230, 329-335` : vignette absente sans raison | un avertissement |
| S14-D5 | `AnimationClipPreviewPanel.cs:691-730, 1028-1052` : un modèle abîmé est ignoré pendant la recherche | un avertissement par fichier illisible |
| S19-D3 | `ParticleRendererComponent.cs:586-600` : texture absente remplacée par un damier, sans message | un avertissement par texture |
| S12-D2 | `ShaderManager.cs:58-67`, `RenderShaderSelector.cs:76-83`, `ShaderVariantLibrary.cs:272-274` : un shader absent est recherché et signalé à chaque dessin | l'échec est mémorisé, oublié au rechargement |
| S16-D3 | `AnimatedSpriteComponent.cs:573-577` : une erreur par partie sans image et par image affichée | une partie sans image est normale ; une image inconnue est dite une fois |

### Les données fausses sont signalées

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S13-D3 | `GltfRiggedModelReader.cs:368, 427`, `RiggedModel.cs:55` : un personnage de 128 articulations ou plus échoue par un index hors limites | message qui donne le nombre et la limite, 127 |
| S13-D7 | `StaticModelMesh.cs:326-355, 433-487` : indices et plages non contrôlés ; l'erreur revient à chaque dessin | contrôle au chargement ; seul le maillage faux n'est pas dessiné |
| S14-D6 | `AnimationClipAsset.cs:239-243, 279-283`, `RetargetProfileAsset.cs:124-137`, `SkeletonAsset.cs:103` : valeur absente remplacée en silence, une échelle devient zéro | avertissement ; une clé sans valeur est ignorée |
| S15-D5 | `DepthSortable2DComponent.cs:158-216` : une faute dans `render_pass` ou `sort_mode` donne le défaut, sans message | avertissement avec la clé et la valeur |
| S15-D6 | `SpriteData.Load`, `Collision2d.Load`, `Socket.Load` : le fichier est nommé, pas le champ | le champ est nommé |
| S16-D6 | `Animation2dData.cs:319-347` : des clés en désordre donnent une mauvaise durée et de mauvaises images | clés triées au chargement, avec un avertissement |

### Le comportement est corrigé

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S13-D2 | `SkinnedMesh.cs:35-53, 105-189`, `RiggedModel.cs:825-878` : deux modèles qui partagent un fichier 3D partagent aussi squelette et animations ; le dernier chargé gagne | chaque modèle garde les siens |
| S12-D5, S13-D6, S15-D30 | `EditorShaderSourceHotReloadService.cs:273-297` compile pour DirectX un éditeur OpenGL ; `ShaderWrapper.ReplaceEffect`, `StaticMeshRendererComponent.cs:315-322` et `SpriteRendererComponent.cs:254-272` libèrent un shader qui appartient au `ContentManager` | compilation en `DesktopGL` ; seul ce que le moteur a créé est libéré |
| S12-D3 | `MaterialPreviewViewport.cs:201` : chaque réglage reprend les textures sans rendre les précédentes | l'aperçu les rend |
| S15-D2 | `EditorSpritePreviewComponent.cs:87-102` : même fuite pour les planches de sprites | l'aperçu les rend |
| S16-D2 | `Animation2dCompositionSampler.Update` compare avec `>` : la fin exacte est annoncée une image trop tard | `>=`, comme la spec et `Seek` |
| S17-D4 | `TiledMapImporter.cs:96, 103, 203, 218` : à partir de la onzième couche, le décalage atteint 1, le pas entre deux passes | le décalage reste sous 1 |
| S12-D1, S13-D4 | `ShaderVariantLibrary.cs:131-136, 353-361`, `StaticMeshRendererComponent.cs:180-181`, `StaticModelSubMeshComponent.cs:204` : petits objets créés à chaque dessin | plus d'allocation dans ces chemins |
| S15-D3 | `Renderer2DComponent.FlushQueues` : états GPU modifiés et non remis ; aucun effet trouvé | états remis |
| S15-D4 | `SpriteRendererComponent.cs:632-672` : `DrawDirectly` n'a aucun appelant | **BREAKING** : `DrawDirectly` est supprimé, sans `[Obsolete]` |

`DrawDirectly` a été cherché en lecture seule dans les cinq projets de jeu de l'auteur, sur toutes leurs branches locales et distantes : aucun appel. L'un d'eux garde une copie d'archive du fichier du moteur dans sa documentation ; elle n'appelle rien.

## Défauts écartés

Trois défauts confirmés dont le correctif coûte plus qu'il ne rapporte. L'auteur a approuvé le plan et ces trois mises à l'écart le 2026-12-25.

- **S15-D8**, volume rond non dessiné par `IsDrawCollisionsEnabled` : cet affichage n'est allumé nulle part, ni ici ni dans les projets de jeu lus ; les 2119 volumes des sprites du dépôt sont des rectangles ; l'affichage de la physique dessine déjà les sphères (`BepuPhysicsDebugRenderer.cs:198-201`).
- **S16-D18**, textes de la timeline 2D refaits à chaque image : éditeur seulement, aucun effet trouvé, coût non mesuré.
- **S19-D9**, chiffres de l'aperçu de particules refaits pendant la lecture : éditeur seulement, aucun effet trouvé, et une protection évite déjà le travail quand rien ne change.

## Hors périmètre

- S13-D16, confié à un autre changement. S20 et S21 : aucun défaut à traiter ici.
- Le retour ignoré par `OnContentBrowserFileOpened` et la clé manquante dans `JsonHelper` : autres changements, voir l'ordre dans `design.md`.
- Tout refactor. Le code de rechargement à chaud reste dans le moteur (réponse de l'auteur).

## Capabilities

### New Capabilities

- `backdrop-layers` : couches de fond sans image ou sans configuration.
- `model-assets` : modèles indépendants, limite d'articulations, maillage faux, clé d'animation sans valeur.
- `material-rendering` : shader, texture ou parent absent ; rechargement à chaud ; dessin sans allocation.
- `asset-documents` : ouverture d'un fichier illisible, mémoire des aperçus.
- `particle-effects` : effet invalide, texture absente.
- `tiled-import` : décalage de profondeur des couches importées.

### Modified Capabilities

- `animation2d` : les clés d'une piste sont triées au chargement ; profil inconnu et partie sans image.
- `sprite-rendering` : champs de tri faux signalés, états GPU remis.

## Impact

- Moteur : `Framework/Rendering`, `Framework/Materials`, `Framework/Assets`, `Framework/Particles`, `Framework/Application/Components`, `Framework/Scene/Entities/Components`.
- Éditeur et services : `GameEditor.cs`, panneaux et aperçus de matériau, clip, sprite, animation 2D et particules, `EditorShaderSourceHotReloadService`, `TiledMapImporter`.
- API publique : `SpriteRendererComponent.DrawDirectly` disparaît. Le reste est additif.
- Formats : aucun changement. Un fichier correct se charge comme avant.
- Jeux : `RiggedModel.OverrideRuntimeAnimationAssets` garde son effet ; un des jeux s'en sert dans ses tests, sur des modèles construits par code.

## Documentation Impact

### Engine documentation

- `docs/engine/backdrop-layers-and-screen-effects.md`, `scrolling-layers.md`, `cellular-layers.md`, `animation2d.md`, `animation2d-composed-format-v1.md`, `models.md`, `skeletal-animation.md`, `materials-and-shaders.md`, `material-hot-reload-flow.md`, `sprites.md`, `particles.md`, `tilemaps.md` : retirer la limite corrigée, décrire le nouveau comportement.

### Editor documentation

- `docs/editor/materials-and-shaders-editor.md`, `skeletal-animation-editor.md`, `sprites-editor.md`, `animation2d_editor_casaengine.md`, `particles-editor.md`, `tilemaps-editor.md` : même mise à jour.

### Architecture documentation

- `docs/architecture/backdrop-layers-and-screen-effects.md`, `animation2d.md`, `models.md`, `skeletal-animation.md`, `materials-and-shaders.md`, `sprites.md`, `particles.md`, `tilemaps.md` : même mise à jour.

### Tutorials

- None : aucun parcours ne passe par ces cas.

### ADR

- Une ADR pour S13-D2, qui amende ADR-0445 : squelette et animations appartiennent au modèle, la géométrie seule est partagée.
- Une ADR courte pour S15-D4 : suppression de `DrawDirectly`. ADR-0051 et ADR-0068, qui le citent, ne sont pas modifiées.

### Screenshots

- None : aucun écran ne change.

### Examples

- `Soldier.model` et `Soldier_GltfClips.model`, qui partagent déjà un fichier 3D, servent d'exemple pour S13-D2. Aucun nouveau sample.

### Documentation validation

- `python -I Tools/check_docs.py --strict`, puis une relecture indépendante des documents modifiés.
