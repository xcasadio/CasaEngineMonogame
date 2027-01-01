## Why

Lot D du bilan de la rétrodocumentation : les petits défauts que l'auteur rencontre en se servant de l'éditeur. Quatre peuvent faire perdre du travail ; ils passent d'abord.

## What Changes

Faits relus au `d7474c7ac`.

Travail perdu ou modifié par erreur :

- Ctrl+X et Ctrl+C dans le monde agissent sur le dernier écran d'interface ouvert (S28-D23, `GameEditor.cs:2795-2840`) : couper retire un élément d'un écran que l'auteur ne regarde pas.
- Un asset d'entité modifié hors de l'éditeur garde son ancien contenu, et l'enregistrement suivant écrase la modification (S02-D22, `EntityAssetEditorPanel.ReloadFromDisk` n'est appelé nulle part ; `GameEditor.cs:7614`). Un aperçu d'asset rouvert montre aussi l'ancien contenu (S31-D16, `GameEditor.cs:7233`).
- Un dossier déposé depuis Windows est copié, mais ses fichiers ne sont pas importés (S09-D22, `FileOperationService.cs:654`).
- Renommer une entité crée une annulation par lettre tapée (S29-D10, `EntityDetailsPanel.cs:413,480`) : l'historique utile est vite repoussé.

Lenteurs :

- Supprimer un fichier relit tout le projet et refait toutes les vignettes (S31-D6, `FileOperationService.cs:1229,1296`).
- Rouvrir une carte déjà ouverte la recharge (S17-D23, `GameEditor.cs:7690`) ; une seule tuile animée fait tout redessiner à chaque image (S17-D17, `TileMapEditorPanel.cs:293`).

Actions sans effet ou sans explication :

- « About » ne fait rien ; « New Project » et « Open Project » ouvrent la même fenêtre (S28-D12, `GameEditor.cs:709`). Fermer le lanceur sans projet laisse une fenêtre vide (S28-D9). Un projet dont la création échoue figure parmi les récents (S28-D10, `ProjectLauncherWindow.cs:272`).
- Sans disposition enregistrée, le mode 2D et la position de vue sont oubliés (S15-D31, `GameEditor.cs:3937`).
- Content Browser : la recherche trouve les fichiers de la corbeille (S31-D7, `ContentBrowserItemQuery.cs:52`) ; la cause d'un renommage refusé est jetée, et `hero.png` ne peut pas devenir `Hero.png` (S31-D11) ; « loading... » reste pour toujours (S31-D23) ; des boutons n'ont pas d'infobulle (S31-D20).
- Journal : le filtre montre un seul niveau et la liste redescend toujours en bas (S28-D21, `LogsPanel.cs:379`).
- Le texte d'état de l'éditeur d'animation 2D n'est affiché nulle part (S16-D23) ; celui d'une texture dit « not saved » après une annulation (S09-D25) ; « Add Circle » est coupé dans un panneau étroit (S15-D33) ; un plan proche plus loin que le plan lointain est accepté (S29-D19) ; l'aperçu d'un écran montre « (btnPlay) » à la place du texte du bouton (S24-D28, `UIScreenPreviewBuilder.cs:238`).
- On zoome dans une texture sans pouvoir déplacer la vue ni la recadrer avec F (S09-D17).

Déjà corrigés, retirés du lot : S29-D11, S29-D12, S29-D21 (nouveau gizmo), S20-D15.

Hors périmètre : copier et coller une entité du monde (S29-D9), un changement à part ; la position d'un asset déposé en 2D (S29-D25), dans le fichier en cours de modification par `fix/drop-on-surface-and-sample`, à donner à cette branche. Abandon proposé : S29-D14 (le reste est une fonction nouvelle) et S29-D23 (le clic est corrigé, il ne reste qu'un cadre affiché).

## Capabilities

### New Capabilities

- `editor-daily-use` : gestes courants dans l'éditeur, hors documents et catalogue.

### Modified Capabilities

- `editor-documents` : fichier changé hors de l'éditeur.
- `asset-catalog` : dossier déposé depuis Windows.

## Impact

`GameEditor.cs` est partagé par les tâches 1.1, 1.2, 2.2, 3.1 et 3.2, et par plusieurs branches anciennes de l'auteur : ce changement ne se fait pas en même temps qu'un autre chantier de `GameEditor.cs`. Aucun format d'asset.

## Documentation Impact

- Engine : aucun.
- Editor : `docs/editor/editor-shell.md`, `content-browser.md`, `asset-documents.md`, `editor-history.md`, `tilemaps-editor.md`.
- Architecture : `docs/architecture/editor-shell.md`.
- Tutorials : aucun.
- ADR : une, numéro à attribuer (fichier changé hors de l'éditeur, règle commune à tous les documents).
- Screenshots : `docs/images/editor/`, menu d'aide et journal si une capture existante les montre.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
