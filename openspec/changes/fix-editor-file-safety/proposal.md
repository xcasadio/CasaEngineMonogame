## Why

Dix défauts majeurs de l'éditeur peuvent faire perdre un fichier, un réglage ou un geste. C'est le changement à faire en premier parmi ceux issus de la relecture du 2026-12-25.

Tout ce qui suit est lu dans le code de `56f758009`. Rien n'a été buildé, testé ni lancé pour ce plan : les effets visibles sont déduits du code.

## What Changes

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S09-D26 | `EditorAssetImportService.cs:197-203, 208-213` : `.tileset` et `.tileMap` écrits sans regarder si le fichier existe ; `CreateTileSetFileName` (`:397-405`) ne connaît que les noms de l'import en cours | un nom pris est numéroté ; un fichier de même contenu est réutilisé |
| S09-D27 | même fichier, `:659-672` puis `WriteAllBytes` (`:1001-1007`) : l'image intégrée d'un modèle est traitée comme déjà en place. `:103-113` : `.staticModel` suit le même chemin | même règle pour l'image et pour le `.staticModel` |
| S31-D3 | `UIScreenPreviewPanel.cs:421-456` écrit au chemin mémorisé (`:68`) ; il n'utilise pas `OpenAssetFile.TryFollow`, contrairement aux autres documents | l'écran ouvert suit son fichier renommé ou déplacé |
| S31-D4 | `ThumbnailCache.cs:389-422` libère une image encore tenue par `item.Thumbnail` (`ContentBrowserPanel.cs:938-949`) ; limite de 500 (`:300-304`) | l'image retirée n'est plus affichée |
| S31-D5 | `FileOperationService.cs:1342-1362, 1386-1405` : un échec au milieu laisse les éléments déjà déplacés ou copiés | tout est fait, ou rien |
| S31-D9 | `ThumbnailCache.cs:267-270`, `SpriteSceneThumbnailRenderer.cs:203-206`, `FileSystemScanner.cs:87, 105`, `ContentBrowserPanel.cs:1079, 1311-1314` : erreurs avalées | un avertissement par fichier |
| S31-D21 | `ContentBrowserPanel.cs:1345-1348` : Suppr sur la racine pose la question de suppression | Suppr est ignorée sur la racine |
| S31-D24 | `ContentBrowserPanel.cs:740, 971-990`, `DetailView.cs:68` : en vue Details, le clic droit agit sur la ligne déjà choisie | il agit sur la ligne pointée |
| S13-D16 | `EditorEntityJsonSerializer.cs:1028-1037` n'écrit pas `skinning_mode_selection`, que `SkinnedMeshComponent.cs:916-933` lit | le réglage est enregistré |
| S25-D15 | `EditorEntityJsonSerializer.cs:476-480` n'écrit que `id`, `name` et `type` des composants d'obstacle, de mur et d'agent | leurs réglages sont enregistrés |
| Ajout à S25-D15 | `EditorPropertyRules.cs:37-49` n'accepte ni `Vector2` ni objet : l'inspecteur cache les extrémités d'un mur et les réglages d'un agent. Le rayon d'un obstacle, un `float`, y est déjà | ces champs s'affichent, s'annulent et s'enregistrent |

Plan approuvé par l'auteur le 2026-12-25. Ses réponses :

- nom pris à l'import : numéroter, ou réutiliser le fichier si son contenu est identique ;
- obstacles, murs et agents : enregistrer leurs réglages, et ajouter à l'inspecteur les champs qui y manquent ;
- supprimer un fichier ouvert ne ferme pas son onglet ;
- donnée fausse : avertir une fois.

**Hors périmètre**

- La grille de navigation, les comportements de déplacement et la destination d'un agent : ils se règlent par le code.
- `RootMotionMode`, réglage voisin de S13-D16.
- `TileMapEditorPanel` : il mémorise un chemin (`:247`) mais n'écrit jamais dedans, donc aucune perte.
- Les événements `FileDeleted`, `FileRenamed` et `FileMoved`, sans abonné : suivre l'identifiant suffit.
- La réparation des fichiers déjà écrasés ou enregistrés sans leurs réglages.

## Capabilities

### New Capabilities

- `asset-import` : noms des fichiers créés par un import.
- `content-browser` : déplacement, copie, vignettes, clavier et clic droit.
- `editor-documents` : fichier d'un écran ouvert.
- `entity-serialization` : réglages de composants enregistrés.
- `component-inspector` : champs d'un mur et d'un agent dans l'inspecteur.

Les trois premières sont aussi ajoutées par `fix-editor-data-loss` ou `fix-audit-leftovers`, non archivés. Les exigences d'ici portent des noms différents.

### Modified Capabilities

Aucune.

## Impact

- Éditeur : `EditorAssetImportService`, `EditorEntityJsonSerializer`, `FileOperationService`, `ThumbnailCache`, `SpriteSceneThumbnailRenderer`, `FileSystemScanner`, `ContentBrowserPanel`, `DetailView`, `UIScreenPreviewPanel`, `EditorPropertyRules`, `ComponentEditorRegistry`, `EditorRemoteValidation`, `EditorRemoteWorldModel`.
- Runtime : les sept composants de `CasaEngine/Framework/AI/Navigation/`, pour la lecture seulement.
- Commande à distance : elle partage la règle de l'inspecteur, donc elle lit et écrit aussi les `Vector2`.
- Format : clés ajoutées, toutes facultatives. Un fichier existant se charge comme avant. Aucun membre public retiré.
- Comportement changé pour un outil qui appelle l'import par code : s'il réimporte sans vider son dossier et que le contenu a changé, il obtient un fichier numéroté au lieu d'un remplacement.

## Documentation Impact

- Engine : `ai-navigation.md`, `models.md`, `component-persistence.md` (dans `docs/engine/`).
- Editor : `assets-editor.md`, `content-browser.md`, `ui-screens-editor.md`, `tilemaps-editor.md`, `editor-inspector.md`, `editor-remote-control.md` (dans `docs/editor/`).
- Architecture : `assets.md`, `ai-navigation.md`, `models.md` (dans `docs/architecture/`).
- Tutorials : aucun prévu ; relire `tile-map.md` après 1.1.
- ADR : un, pour les clés des composants de déplacement (prolonge ADR-0118).
- Screenshots : aucune prévue ; à revoir après 3.3, qui ajoute des champs à l'inspecteur.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, lignes S09, S13, S25 et S31 de `docs/documentation-coverage.md`.
