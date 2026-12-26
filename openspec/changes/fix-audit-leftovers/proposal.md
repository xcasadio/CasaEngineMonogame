## Why

Les relectures du code ont laissé des défauts majeurs signalés mais non corrigés. Les vingt défauts de la liste ont été relus sur le code de `56f758009` : dix-neuf sont encore présents, un est déjà corrigé (S31-D1, par `c6b72594e`, `FileOperationService.cs:521-578`). Ce changement ne planifie que les dix-neuf présents.

Tout ce qui suit est lu dans le code. Rien n'a été buildé, testé ni lancé pour ce plan : les effets visibles sont déduits du code.

## What Changes

| Défaut | Fait vérifié | Ce qui change |
|---|---|---|
| S01-D1 | `GameManager.cs:833-845` : `SetWorldToLoad(World)` n'oublie pas le nom de monde en attente | le dernier monde demandé est le seul chargé |
| S03-D1 | `ViewManager.cs:96-101` : `rects[4]` avec plus de quatre vues en écran partagé | exception claire, avant de toucher une vue |
| S03-D2 | `RenderPipeline.cs:396, 1447-1472` : la cible déjà réduite sert de base à la réduction suivante | la taille demandée reste la base |
| S04-D1 | `InputRouter.cs:215-250` : l'état de molette de la cible quittée est gardé | pas de saut de zoom au retour sur une vue |
| S05-D1 | `HeightGridCollisionField.cs:153-192` : le signe de l'axe vertical est ignoré | un axe négatif donne un sol du bon côté |
| S09-D2 | `AssetCatalog.cs`, `RemoveInternal` et `RenameInternal` : la clé du nom est retirée sans vérifier à qui elle est | un homonyme reste trouvable par son nom |
| S11-D14 | `EnvironmentResolver.cs:72-74` : deux drapeaux calculés, jamais affectés | un ciel HDR linéaire est traité comme linéaire |
| S14-D1 | `AnimationController.cs:362-377, 403-433` : couches figées sous un graphe et par `Advance` | les couches avancent |
| S14-D2 | `AnimationController.cs:93-95, 481` : le fondu ignore la pause | la pause arrête le fondu |
| S14-D3 | `AnimationClipPreviewPanel.cs:861` : l'aperçu joue par un graphe, qui n'émet aucun événement | l'aperçu montre les événements franchis |
| S14-D4 | `AnimationClipPreviewPanel.cs:571, 900` : déplacement racine non tourné | le personnage avance dans le sens où il regarde |
| S15-D1 | `EditorSpriteOverlayRenderer.cs:188-190` : le rayon manque au centre du cercle | le cercle dessiné est à la place du corps |
| S15-D27 | `SpriteCollisionHelper.cs:280-288` : profil inconnu, exception | avertissement et repli sur `Trigger` |
| S17-D2 | `TileCollisionManager.cs:78` : seul le premier tileset est lu | la tuile est cherchée dans son tileset |
| S17-D3 | `TileMapComponent.cs:722`, `AutoTile.cs:151-156` : exception à chaque dessin | plus d'exception (voir Points ouverts) |
| S28-D3 | `GameEditor.cs:4221-4233` : l'historique du document `Animation2d` survit à l'onglet | l'historique est retiré à la fermeture |
| S28-D5 | `EditorDiagnosticsBuffer.cs:11`, `GameEditor.cs:9588-9589` : le code de sortie se lit dans un tampon de 256 lignes | l'échec est mémorisé hors du tampon |
| S32-D1 | `EditorAutomationOutcome.cs:18-24` : quatre préfixes d'échec seulement | tout échec d'une étape demandée donne le code 1 |
| S32-D2 | `GameEditor.DocumentUndoSmoke.cs:97-104, 238-242` : pas de copie du fichier d'un son | le fichier est rendu à l'octet près |

**Hors périmètre**

- S31-D1, déjà corrigé.
- S09-D2, seconde partie : chercher un asset par nom et type (nouvelle API).
- Événements émis par un graphe d'animation au runtime : ADR-0444 dit qu'il n'y en a pas.
- Grille d'écran partagé de plus de quatre vues.
- Code d'IA sans appelant : changement `remove-unused-ai-code`.

## Capabilities

### New Capabilities

- `world-loading` : monde en attente de chargement.
- `camera-views` : disposition des vues et échelle de rendu.
- `input-routing` : molette et changement de cible.
- `collision-volumes` : grille de hauteurs, profil et dessin des volumes de sprite.
- `asset-catalog` : recherche par nom avec des homonymes.
- `environment-lighting` : espace de couleur des cubemaps.
- `skeletal-animation-playback` : couches et pause.
- `animation-preview` : aperçu d'un clip dans l'éditeur.
- `tile-map-collisions` : tuile cassable de plusieurs tilesets.
- `tilemap-rendering` : tuile automatique dans un calque à tri dynamique.
- `editor-documents` : historique d'un document fermé.
- `editor-automation` : code de sortie et fichiers rendus.

Quatre de ces capacités (`collision-volumes`, `tile-map-collisions`, `tilemap-rendering`, `editor-documents`) sont aussi ajoutées par d'autres changements non archivés. Les exigences d'ici portent des noms différents.

### Modified Capabilities

Aucune.

## Impact

- Runtime (`CasaEngine`) : `GameManager`, `ViewManager`, `RenderPipeline`, `RenderTargetSurface`, `RenderTargetHost`, `InputRouter`, `HeightGridCollisionField`, `SpriteCollisionHelper`, `AssetCatalog`, `EnvironmentResolver`, `AnimationController`, `AnimationLayer`, `TileCollisionManager`, `TileMapComponent`.
- Éditeur : `EditorSpriteOverlayRenderer`, `AnimationClipPreviewPanel`, `GameEditor` et ses fichiers partiels, `EditorAutomationOutcome`.
- Aucun format d'asset modifié. Aucun membre public retiré ni renommé.
- Comportement public changé : type de l'exception de S03-D1 ; code de sortie de l'éditeur en automatisation (S32-D1), qui peut faire échouer un script jusque-là vert à tort.
- Risque de fusion : une branche d'union non fusionnée modifie aussi `GameEditor.cs`, `GameManager.cs` et `EnvironmentResolver.cs`.

## Documentation Impact

- Engine : `application-and-game-loop.md`, `cameras-and-views.md`, `input.md`, `physics-and-collision.md`, `assets.md`, `environment-and-sky.md`, `skeletal-animation.md`, `tilemaps.md` (dans `docs/engine/`) : retirer la limite connue corrigée, décrire la règle.
- Editor : `skeletal-animation-editor.md`, `sprites-editor.md`, `editor-shell.md`, `editor-remote-control.md` (dans `docs/editor/`).
- Architecture : `cameras-and-views.md`, `input.md`, `physics-and-collision.md`, `skeletal-animation.md`, `sprites.md`, `editor-shell.md`, `remote-control-and-automation.md` (dans `docs/architecture/`).
- Tutorials : aucun, aucun parcours ne dépend de ces défauts d'après les limites relevées ; à revérifier sur le diff réel de chaque tâche.
- ADR : un, pour la règle du code de sortie de l'automatisation (prolonge ADR-0232, P5).
- Screenshots : aucune à refaire prévue ; à revérifier pour S15-D1 si une image montre le cercle.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, lignes S01, S03, S04, S05, S09, S11, S14, S15, S17, S28 et S32 de `docs/documentation-coverage.md`.
