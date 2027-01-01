Branche `fix/everyday-editor-annoyances`, depuis `fix/drop-on-surface-and-sample` (qui porte la tâche 4.4), worktree séparé. Plan approuvé par l'auteur (2027-01-01). ADR : numéros 0627 à 0629. ▶ : faisable tout de suite, seule, sans décision.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire les points sur le `main` du jour ; un test rouge par point ; `CasaEngine.Editor.MonoGame.sln` compile ; tests `Editor.` et `ContentBrowser.` du sujet verts ; documents cités, ligne de couverture et ce fichier dans le commit.

## 1. Travail perdu

- [x] ✅ 1.1 ▶ Limiter copier, couper, coller et dupliquer au document actif (S28-D23, D1).
  Fichiers : `GameEditor.cs`. Docs : `editor-shell.md`. Commit : `fix(editor): keep the clipboard shortcuts in the active document`.
- [x] ✅ 1.2 Relire ou demander quand un fichier a changé ailleurs (S02-D22, S31-D16, D2, Q2).
  Fichiers : `EntityAssetEditorPanel.cs`, `AssetPreviewPanel.cs`, `GameEditor.cs`. Docs : `asset-documents.md`, ADR et index. Commit : `fix(editor): ask before overwriting an asset changed outside`.
- [x] ✅ 1.3 Importer un dossier déposé (S09-D22, D3, Q1). 200 images importées en 1,5 s.
  Fichiers : `FileOperationService.cs`. Test rouge : `FileOperationServiceTests`, sous-dossier, nom déjà pris, fichier inconnu. Docs : `content-browser.md`. Commit : `feat(content-browser): import the files of a dropped folder`.
- [x] ✅ 1.4 ▶ Une seule annulation par nom saisi (S29-D10, D4).
  Fichiers : `EntityDetailsPanel.cs`. Docs : `editor-history.md`. Commit : `fix(editor): record one undo for a typed entity name`.

## 2. Lenteurs

- [x] ✅ 2.1 ▶ Ne plus relire tout le projet après une suppression (S31-D6, D5).
  Fichiers : `FileOperationService.cs`. Test rouge : nombre de relectures après une suppression. Commit : `fix(content-browser): delete a file without rescanning the project`.
- [x] ✅ 2.2 ▶ Activer l'onglet d'une carte déjà ouverte (S17-D23, D6).
  Fichiers : `GameEditor.cs`. Commit : `fix(tilemap): activate the open tile map instead of reloading it`.
- [x] ✅ 2.3 Redessiner une carte seulement quand elle change (S17-D17, D6).
  Fichiers : `TileMapEditorPanel.cs`. Test rouge : nombre de dessins en une seconde simulée. Docs : `tilemaps-editor.md`. Commit : `perf(tilemap): redraw the editor only when a tile changes`.

## 3. Menus et fenêtres

- [x] ✅ 3.1 Menus du projet, About et fermeture du lanceur (S28-D12, S28-D9, S28-D10, D7, Q3).
  Fichiers : `GameEditor.cs`, `ProjectLauncherWindow.cs`. Docs : `editor-shell.md`. Commit : `fix(editor): make the project and about menus work`.
- [x] ✅ 3.2 Retrouver la vue du monde sans disposition (S15-D31).
  Fichiers : `GameEditor.cs`. Commit : `fix(editor): restore the world view without a saved layout`.
- [x] ✅ 3.3 Journal (S28-D21, D8).
  Fichiers : `LogsPanel.cs`. Test rouge : filtre et position de la liste. Commit : `fix(editor): keep the worse levels and the scroll position of the logs`.

## 4. Content Browser et documents

- [x] ✅ 4.1 ▶ Recherche sans dossiers cachés (S31-D7).
  Fichiers : `ContentBrowserItemQuery.cs`. Test rouge : `ContentBrowserItemQueryTests`. Commit : `fix(content-browser): keep the trash out of the search`.
- [x] ✅ 4.2 Renommage, infobulles et dimensions (S31-D11, S31-D20, S31-D23).
  Fichiers : `FileOperationService.cs`, `ContentBrowserPanel.cs`. Docs : `content-browser.md`. Commit : `fix(content-browser): explain a refused rename and allow a case change`.
- [x] ✅ 4.3 Textes d'état, champs et aperçu (S16-D23, S09-D25, S15-D33, S29-D19, S24-D28). S09-D25 et S15-D33 : reproduire d'abord, retirer le point s'il n'est plus vrai.
  Fichiers : `Animation2dAssetInspectorPanel.cs`, `TextureAssetDocumentPanel.cs`, `SpriteAssetInspectorPanel.cs`, `CameraComponentEditor.cs`, `UIScreenPreviewBuilder.cs`. Commit : `fix(editor): show the state texts and refuse an inverted camera range`.
- [x] ✅ 4.4 Déplacer et recadrer la vue d'une texture (S09-D17).
  Fichiers : panneau de texture et vue partagée. À faire après la fusion de `fix/drop-on-surface-and-sample`, qui modifie `WorldViewportPanel.cs`. Docs : `asset-documents.md`. Commit : `feat(editor): pan and frame the texture view`.

- [x] ✅ 4.5 En vue 2D, poser côte à côte les assets déposés ensemble (S29-D25 ; toujours vrai après la pose sur la surface).
  Fichiers : `EditorDropPlacement.cs`, `WorldViewportPanel.cs`. Test rouge : `EditorDropPlacementTests`. Docs : `world-editing.md`. Commit : `fix(editor): space the assets dropped together in the 2D view by their size`.

- [x] ✅ 4.6 Ctrl+Z du Content Browser dès l'ouverture : l'historique suit le panneau où l'auteur appuie (ajout approuvé par l'auteur, 2027-01-01).
  Fichiers : `GameEditor.cs`. Test rouge : `PressedPanelHistoryTests`. Docs : `content-browser.md`, `editor-shell.md`. Commit : `fix(editor): undo in the panel the author presses in`.

## 5. Fin

- [ ] 🧪 5.1 Essai joué par l'agent, sur une copie de `Projects/SampleProject` dans `E:/temp-ai` : dossier déposé, entité changée par un autre programme puis enregistrée, Ctrl+X dans le monde, menus, recherche après suppression, carte rouverte. Une capture par geste.
  Joué (captures `essai-lotd-*.png`) : tous les gestes sauf le dossier déposé depuis Windows, que `input.replay` ne sait pas rejouer (couvert par les tests seulement). La carte rouverte vient d'une copie de `RPGDemo`, `SampleProject` n'en a pas. Deux modèles déposés ensemble en vue 2D : x = -214 et -213,23, invisibles au zoom de départ (lus par `entity.get`).
- [ ] 🧪 5.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the editor fixes`.
  Relecture faite, ses quatre défauts corrigés (79cdd264f, 121c833d2, 1ce51666b) et un de ses doutes confirmé puis corrigé (5c7cc7451). Tests `Editor.` et `ContentBrowser.` : 4584 verts. `openspec validate --all` : 115 sur 115. `check_docs.py --strict` : 0. Suite complète non lancée, à la demande du coordinateur.
  Seconde relecture : un lien dans un dossier déposé n'est plus suivi, et un enregistrement demandé pendant la saisie d'un nom écrit ce nom. `FileOperationServiceTests`, `EntityDetailsNameHistoryTests`, `ProjectSaveTypedNameTests` et `Editor.Remote.` : 789 verts.

## Points ouverts

Constatés pendant la validation, non traités :

- Dans un dossier déposé, une image identique à une image déjà présente n'est pas recopiée sous son nom : un fichier qui la cite par ce nom ne la trouve plus (le message le signale).
- Glisser une sélection multiple du Content Browser la réduit à l'élément pressé, sauf avec Ctrl maintenu sur un élément pas encore sélectionné.
- Ctrl+S dans un champ de texte y ajoute la lettre « s » : vu en rejeu seulement, pas vérifié au vrai clavier.

Réponses de l'auteur (2027-01-01), les conseils sont retenus :

- Q1. Dossier déposé depuis Windows : tous ses fichiers sont importés, sous-dossiers compris.
- Q2. Asset changé hors de l'éditeur : relu s'il n'est pas modifié ; sinon une question est posée avant d'écraser.
- Q3. Fermer le lanceur sans projet ouvert ferme l'éditeur.
- Q4. Copier et coller une entité dans le monde : plus tard, dans un changement à part.
