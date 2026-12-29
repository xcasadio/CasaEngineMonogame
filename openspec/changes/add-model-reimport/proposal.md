## Why

L'auteur modifie `hero.glb` dans son logiciel 3D. Glisser à nouveau le fichier dans l'éditeur crée « hero (1) », et son monde garde l'ancien modèle. Il veut un clic droit « Réimporter » qui met à jour le modèle sans perdre son identifiant, ses liens avec les mondes ni ses matières retouchées.

Faits lus dans `integration/audit-majors` (`34e10cce8`). Rien n'a été buildé, testé ni lancé pour ce plan.

## What Changes

- **Reimport** au clic droit sur un modèle ou sa source copiée, et **Reimport From...** pour désigner un autre fichier.
- L'éditeur retient d'où vient un modèle et quels fichiers l'import a produits, dans deux nouveaux fichiers. Aucun format existant ne change.
- Le modèle garde ses fichiers et ses identifiants. Les matières, choix de matières, événements de clips et réglages de texture retouchés sont gardés. Aucun fichier n'est supprimé.
- Tout est écrit, ou rien. Une seule annulation remet tout.
- Le monde ouvert et les aperçus montrent le nouveau modèle sans redémarrer.
- Glisser un modèle du même nom propose **Replace**, **Keep Both** ou **Cancel**.
- Commande à distance et MCP `asset.reimport`.
- Ensuite, en tâches séparées : image, son, carte Tiled.

### Ce que l'import garde de sa source

`ImportFile` = `CasaEngine.EditorServices/EditorAssetImportService.cs` ; `FOS` = `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs`.

| Type | Chemin d'origine et options | Fichiers produits, chacun avec un identifiant à garder |
|---|---|---|
| Tous | aucun : la source est copiée (`FOS:500-502`), puis le chemin est oublié. Le catalogue n'a que `id`, `name`, `file_name`, `asset_type` (`EditorJsonSaveHelper.cs:17-25`) | la copie de la source (`ImportFile:46`) |
| Modèle statique | rien. La géométrie est dans le `.staticModel`. Seule option : le type de matière (`EditorAssetImportOptions.cs:17-21`), non enregistré | `.staticModel` (`:91-122`), `.material` (`:803-845`), images et `.texture` (`:973-1084`) |
| Modèle animé | la géométrie copiée est désignée par `geometry_asset_id` (`:592-597`) ; une source non glTF laisse aussi un `.glb` converti (`:544-548`, ADR-0094) | `.model`, `.skeleton`, un `.skeletonAnim` par clip (`:561-610`) |
| Carte Tiled | rien d'autre que la copie du `.tmx` ou `.tmj` | `.tileMap`, `.tileset`, images, `.texture` (`:172-239`) |
| Image seule | rien | l'image ; aucun `.texture` |
| Son | rien | le fichier audio. Le `.sound` est créé à part et le désigne (`SoundAsset.cs:52`) |

### Ce que l'auteur peut avoir retouché

| Retouche | Où elle vit |
|---|---|
| Couleurs, textures, états d'une matière | `.material` |
| Matière choisie pour une partie du modèle | `material_asset_id` du `.staticModel` (`StaticModelAssetDocumentPanel.cs:28-36`) |
| Matière choisie dans un monde | le monde, par nom puis par numéro de partie (`StaticModelMaterialSlot.cs:108-137`) |
| Événements ajoutés à un clip | `animation_events` du `.model`, par nom de clip (ADR-0445) ; `events` d'un `.skeletonAnim` |
| Filtrage d'une texture | `.texture` |
| Réglages d'un son | `.sound` |
| Collisions et tuiles cassables | `.tileset` ; aucun écran de l'éditeur ne les écrit, elles se changent à la main |

### Ce qui peut être ouvert ou affiché

- Le monde : `StaticModelComponent.cs:311` et `SkinnedMeshComponent.cs:627` tiennent le modèle chargé. Les particules aussi (`ParticleMeshResources.cs:36`), et les effets, qui créent des `StaticModelComponent` (`VisualEffectRuntime.cs:572`).
- Les documents : modèle statique, clip (`AnimationClipPreviewPanel.cs:527, 698, 789`), matière, texture, entité ; l'aperçu d'un `.glb`.
- Le Play joue une copie du monde (`EditorWorldPlaySnapshot.cs:38-42`).
- L'enregistrement d'un asset recharge à chaud les matières, sprites et particules, jamais un modèle (`GameEditor.cs:863-914`).

**Hors périmètre**

- Réimport automatique quand la source change sur le disque.
- Correspondance devinée entre un ancien et un nouveau nom d'os, de clip ou de matière.
- Modèle qui passe de statique à animé, ou l'inverse : refusé avec un message.
- Choix des options d'import dans l'éditeur, import d'un dossier.
- L'import d'un `.gltf` animé qui cite d'autres fichiers : corrigé par `fix/gltf-missing-buffer` (ADR-0517). Le réimport suit la même règle et répare les modèles importés avant.

## Capabilities

### New Capabilities

- `asset-reimport` : mise à jour d'un asset importé depuis sa source, sans perdre ses identifiants ni les retouches.

### Modified Capabilities

Aucune. `asset-import`, ajoutée par des changements non archivés, garde ses règles : un import simple n'écrase toujours rien.

## Impact

- Services : `EditorAssetImportService` (calcul séparé de l'écriture), nouveaux services de suivi et de remplacement.
- Éditeur : `FileOperationService`, `ContentBrowserPanel`, `ContentContextMenu`, `GameEditor`, `GameEditor.Remote`, `EditorRemoteAssetCommands`.
- Runtime : `CasaEngineGame`, une méthode ajoutée à côté de `ReloadMaterialAsset`.
- Formats : deux fichiers ajoutés, `ImportSources.json` et `.casaeditor/import-sources.editor.json`. Un ancien éditeur les ignore.
- Dépend de `integration/audit-majors` : à commencer après sa fusion dans `main`. Les tâches 2.1 et 2.2 attendent aussi `fix/gltf-missing-buffer`.

## Documentation Impact

- Engine : `docs/engine/models.md` (réimport, noms de parties, clips absents).
- Editor : `docs/editor/assets-editor.md`, `content-browser.md`, `models-editor.md`, `editor-remote-control.md` ; pour la suite, `tilemaps-editor.md` et `audio-editor.md`.
- Architecture : `docs/architecture/assets.md`, `models.md`, `remote-control-and-automation.md`.
- Tutorials : `docs/tutorials/skinned-character.md`, une étape « modifier puis réimporter ».
- ADR : 0513 (suivi des sources), 0514 (ce qui suit la source, ce qui est gardé), 0515 (rechargement d'un modèle en place).
- Screenshots : le menu et la question du glisser, à prendre par l'auteur.
- Examples : `Projects/SkinnedAnimationSample`, utilisé en copie pour l'essai ; le projet n'est pas modifié.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, lignes S09, S13, S14 et S31 de `docs/documentation-coverage.md`, relecture par `doc-verifier`.
