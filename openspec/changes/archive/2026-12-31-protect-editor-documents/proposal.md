## Why

Dans l'éditeur, quinze points du bilan de la rétrodocumentation (`docs/audits/retrodoc-defects-status.md`, lot A) font perdre une donnée ou l'écrivent au mauvais endroit. L'auteur a accepté le lot le 2026-12-31.

## What Changes

Faits relus dans le code au `c8050e70e` :

- **Disposition** : rouvrir l'asset d'un document détaché ajoute un second onglet, et son titre ne montre pas « * » (S28-D6 : `CasaEngine.Editor/GameEditor.cs:6387` et une vingtaine d'appels à `FindPanelById`, qui ne voit pas les fenêtres flottantes). Charger une disposition rend vides les onglets des sprites, textures et sons (S28-D7, `GetPanelContentFactory`). La réinitialiser fait disparaître les documents ouverts (S28-D8, `ResetDockLayoutToDefault`).
- **Fichiers de l'éditeur** : un fichier de préférences abîmé est remplacé sans copie (S28-D18, `CasaEngine.Editor/Runtime/EditorPreferencesStore.cs`). Préférences, disposition et état des vues sont écrits sans l'écriture sûre du dépôt (`CasaEngine.EditorServices/SafeFileWrite.cs`). L'automation réécrit une image que l'auteur vient de changer (S28-D17, `RestoreAutomationEditedFilesIfNeeded`). La sauvegarde ne rattrape que trois types d'erreur (`GameEditor.cs`, `TryPersistWorld`).
- **Catalogue** : un identifiant illisible lève une erreur sans nom de fichier et laisse le catalogue à moitié lu (S09-D3, `CasaEngine/Framework/Assets/AssetCatalog.cs:156`). Supprimer une des deux entrées d'un même fichier rend l'autre introuvable (S09-D20, `:218`). Un monde créé à distance manque au catalogue (S32-D3, `CasaEngine.Editor/GameEditor.Remote.cs:337`).
- **Content Browser** : un clic droit dans l'arbre agit sur le dossier ouvert, pas sur le dossier cliqué (S31-D15, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1026`). Les chemins sont comparés sans normaliser `/` et `\` (S31-D17, `FileOperationService.cs:1516`).
- **Sprites** : une vignette remplace le sprite en cours d'édition par la version du disque (S15-D17, `SpriteSceneThumbnailRenderer.cs:290`). Enregistrer un sprite change aussi les entités d'un autre sprite de même nom (S15-D18, `StaticSpriteComponent.cs:789`).
- **Projet** : un projet qui n'écrit pas un réglage reçoit celui du projet ouvert avant (S01-D26, `ProjectSettingsHelper.cs:29`, huit clés).
- **Reload** demande avant d'effacer des réglages non enregistrés (S20-D17, décision de l'auteur du 2026-12-31). Même défaut dans quatre autres panneaux qui ont le même bouton direct : clip d'animation, modèle, texture, effet visuel.
- **Copie et déplacement** : la copie d'un sprite garde l'identifiant de l'original ; une police déplacée perd ses pages (S31-D18, `FileOperationService.cs`). Décision de l'auteur du 2026-12-31 : la copie a son propre identifiant, et la police emporte ses pages.

Hors périmètre : lot D ; le mixeur audio et les particules, qui refusent déjà de recharger un document modifié et ne perdent donc rien ; S05-D4, S02-D18 et S15-D32, traités par `repair-world-and-entity-state`.

Déjà fait ailleurs, à ne pas refaire : `fix-editor-data-loss` et `fix-editor-file-safety` sont dans `main` et ne couvrent aucun de ces points. `fix/entity-tree-rebuild` concerne l'arbre des entités, pas celui du Content Browser.

## Capabilities

### New Capabilities

- `editor-documents` : documents ouverts, disposition, fichiers de l'éditeur et rechargement.
- `asset-catalog` : lecture du catalogue, entrées d'un même fichier, copies et déplacements d'assets.

### Modified Capabilities

Aucune.

## Impact

- Code : `CasaEngine.Editor` (`GameEditor.cs`, `GameEditor.Remote.cs`, `ContentBrowserPanel`, `FileOperationService`, `SpriteSceneThumbnailRenderer`, `EditorPreferencesStore`, cinq panneaux), `CasaEngine` (`AssetCatalog`, `ProjectSettingsHelper`, `StaticSpriteComponent`).
- Formats : aucun changement. Aucun champ nouveau.
- Projets existants : un projet sans `VSyncEnabled`, `DebugWidth`, etc. prend toujours la valeur par défaut. Lancé seul, il ne change pas.
- Un seul des six changements issus du bilan touche `GameEditor.cs` : celui-ci.

## Documentation Impact

- Engine : `docs/engine/assets.md`, `docs/engine/sprites.md`, `docs/engine/application-and-game-loop.md`.
- Editor : `docs/editor/editor-shell.md`, `editor-workspace-layouts.md`, `editor-preferences.md`, `content-browser.md`, `audio-editor.md`, `asset-documents.md`, `editor-remote-control.md`.
- Architecture : `docs/architecture/editor-shell.md`, `docs/architecture/assets.md` si elles décrivent la règle changée.
- Tutorials : aucun.
- ADR : 0576 (disposition et documents ouverts) ; 0577 (identité d'une copie, pages d'une police déplacée).
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`, ligne de chaque système dans `docs/documentation-coverage.md`.

## Ordre des six changements issus du bilan

Les six changements n'ont aucun fichier de code commun, tests compris : ils peuvent avancer dans des worktrees séparés. Deux à la fois au plus, car la suite complète ne tourne que dans un worktree à la fois.

| Ordre | Changement | Points | Départ |
|---|---|---|---|
| 1 | `protect-editor-documents` | 15 | tout de suite |
| 1 | `repair-editor-script-builds` | 5 | tout de suite, en parallèle du premier |
| 2 | `repair-world-and-entity-state` | 13 | après la fusion de `feat/visibility-index` |
| 2 | `repair-character-motion-and-navigation` | 7 | tout de suite ; en parallèle du précédent |
| 3 | `repair-animation-and-layer-playback` | 6 | PingPong après `xcasadio/animation2d-event-at-zero` |
| 3 | `follow-elapsed-time-everywhere` | 7 et S05-D14 | tout de suite ; en dernier, car il change ce que le joueur ressent |

Des documents sont communs : `docs/documentation-coverage.md`, `docs/decisions/README.md` et quelques guides. Le changement fusionné en second reprend ces lignes. Les numéros d'ADR, 0576 à 0589, sont déjà répartis ; les revérifier avant chaque fusion.
