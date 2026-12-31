Branche `fix/protect-editor-documents`, depuis `main`, worktree séparé. Plan approuvé par l'auteur le 2026-12-31 (« d'accord partout, lance le plan de correction des bugs »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : le test est écrit d'abord et doit être rouge ; `CasaEngine.Editor.MonoGame.sln` compile ; les tests cités sont verts ; les documents cités, leur index et la ligne du système dans `docs/documentation-coverage.md` sont dans le commit, avec ce fichier.

## 1. Disposition et documents

- [x] ✅ 1.1 Retrouver un document flottant ou masqué (S28-D6, D1).
  Fichiers : `CasaEngine.Editor/GameEditor.cs`. Test rouge : nouveau `CasaEngine.Tests/Editor/DetachedDocumentTests.cs` (rouvrir ne double pas, titre « * »). Docs : `docs/editor/editor-shell.md`. Commit : `fix(editor): find a detached document before opening it again`.
- [x] ✅ 1.2 Rendre leur contenu à toutes les sortes de documents au chargement de la disposition (S28-D7, D2).
  Fichiers : `GameEditor.cs` (`GetPanelContentFactory`). Test rouge : `CasaEngine.Tests/Editor/DocumentLayoutTests.cs`, une ligne par sorte de document, et un fichier disparu. Docs : `docs/editor/editor-workspace-layouts.md`. Commit : `fix(editor): restore every kind of document with the layout`.
- [x] ✅ 1.3 Garder les documents ouverts à la réinitialisation (S28-D8, D2).
  Fichiers : `GameEditor.cs` (`ResetDockLayoutToDefault`). Test rouge : `DocumentLayoutTests`, document docké, flottant, modifié. Docs : même page, ADR-0576 et index. Commit : `fix(editor): keep the open documents when the layout is reset`.

## 2. Fichiers de l'éditeur

- [x] ✅ 2.1 Écriture sûre des préférences, de la disposition et de l'état des vues ; copie d'un fichier illisible (S28-D18, D3).
  Fichiers : `EditorPreferencesStore.cs`, `GameEditor.cs`, `SafeFileWrite.cs` (accès seulement). Test rouge : `EditorPreferencesTests` (copie, écriture interrompue), `EditorViewportViewStateSerializerTests`. Docs : `docs/editor/editor-preferences.md`. Commit : `fix(editor): write the editor files safely and keep an unreadable one`.
- [x] ✅ 2.2 Ne pas remettre une image changée par l'auteur (S28-D17, D4).
  Fichiers : `GameEditor.cs` (`RestoreAutomationEditedFilesIfNeeded`). Test rouge : `EditorAutomationOutcomeTests`. Docs : `docs/editor/editor-shell.md` si elle décrit la remise. Commit : `fix(automation): keep a binary file changed during the run`.
- [x] ✅ 2.3 Montrer toute erreur de sauvegarde (D5).
  Fichiers : `GameEditor.cs` (`TryPersistWorld`). Test rouge : `SaveErrorNamesTheFileTests`, erreur d'un type non prévu. Docs : `docs/editor/asset-documents.md`. Commit : `fix(editor): report any error raised by a save`.
- [x] ✅ 2.4 Demander avant Reload dans cinq panneaux (S20-D17, D8).
  Fichiers : `SoundAssetInspectorPanel.cs`, `AnimationClipPreviewPanel.cs`, `StaticModelAssetDocumentPanel.cs`, `TextureAssetDocumentPanel.cs`, `VisualEffectAssetInspectorPanel.cs`. Test rouge : nouveau `CasaEngine.Tests/Editor/ReloadQuestionTests.cs`, un cas par panneau. Docs : `docs/editor/asset-documents.md`, `audio-editor.md`. Commit : `fix(editor): ask before a reload discards unsaved changes`.

## 3. Catalogue et Content Browser

- [x] ✅ 3.1 Lire le catalogue en entier ou pas du tout, avec une erreur nommée (S09-D3, D6).
  Fichiers : `AssetCatalog.cs`. Test rouge : `Assets/AssetCatalogTests`. Docs : `docs/engine/assets.md`. Commit : `fix(assets): name the unreadable catalog entry and keep the catalog whole`.
- [x] ✅ 3.2 Garder trouvable la seconde entrée d'un même fichier (S09-D20, D6).
  Fichiers : `AssetCatalog.cs`. Test rouge : `AssetCatalogTests`. Docs : aucune (règle interne). Commit : `fix(assets): hand the file index to the remaining entry`.
- [x] ✅ 3.3 Enregistrer le catalogue avec un monde créé à distance (S32-D3).
  Fichiers : `GameEditor.Remote.cs`. Test rouge : `CasaEngine.Tests/Editor/Remote`, relecture du fichier du catalogue. Docs : `docs/editor/editor-remote-control.md`. Commit : `fix(remote): save the catalog with a created world`.
- [x] ✅ 3.4 Viser le dossier cliqué dans l'arbre (S31-D15).
  Fichiers : `ContentBrowserPanel.cs`. Test rouge : `ContentBrowserPanelWiringTests`, chaque commande du menu. Docs : `docs/editor/content-browser.md`. Commit : `fix(content-browser): act on the folder that was right-clicked`.
- [x] ✅ 3.5 Comparer les chemins sans tenir compte du séparateur (S31-D17).
  Fichiers : `FileOperationService.cs`. Test rouge : `FileOperationServiceTests`. Docs : aucune. Commit : `fix(content-browser): compare paths whatever their separators`.

## 4. Sprites et projet

- [x] ✅ 4.1 Rendre une vignette sans toucher au sprite partagé (S15-D17, D7).
  Fichiers : `SpriteSceneThumbnailRenderer.cs`. Test rouge : nouveau `CasaEngine.Tests/ContentBrowser/SpriteThumbnailIsolationTests.cs`. Docs : `docs/editor/content-browser.md`. Commit : `fix(content-browser): render a sprite thumbnail from its own copy`.
- [x] ✅ 4.2 Mettre à jour les entités par l'identifiant du sprite (S15-D18).
  Fichiers : `StaticSpriteComponent.cs`. Test rouge : `StaticSpriteAssetSelectionTests`, deux sprites de même nom. Docs : `docs/engine/sprites.md`. Commit : `fix(sprites): reload only the entities of the saved sprite`.
- [x] ✅ 4.3 Valeur par défaut pour un réglage absent (S01-D26, D9).
  Fichiers : `ProjectSettingsHelper.cs`. Test rouge : nouveau `CasaEngine.Tests/Configuration/ProjectSettingsAbsentKeysTests.cs`, huit clés, et une option de lancement gardée. Docs : `docs/engine/application-and-game-loop.md`. Commit : `fix(project): use the default of a setting the file does not write`.
- [x] ✅ 4.4 Nouvel identifiant pour la copie d'un asset (S31-D18, D10).
  Fichiers : `FileOperationService.cs`. Test rouge : `FileOperationServiceTests`, copie d'un sprite puis de chaque sorte d'asset qui porte son identifiant. Docs : `docs/editor/content-browser.md`, ADR-0577 et index. Commit : `fix(content-browser): give a duplicated asset its own id`.
- [x] ✅ 4.5 Emporter les pages d'une police déplacée (S31-D18, D10).
  Fichiers : `FileOperationService.cs`. Test rouge : `FileOperationServiceTests`, pages propres à la police, page partagée. Docs : même page. Commit : `fix(content-browser): move the pages of a font with it`.

## 5. Fin

- [x] ✅ 5.1 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the editor documents`.
  Fait : relecture indépendante (corrections ci-dessous) ; intégration des deux lots (`integration/documents-scripts`, `2f958a377`) le 2026-12-31 : les deux solutions et le build sans outils réussis ; suite complète par groupes 23147 réussis, 0 échec, 0 ignoré (`Diagnostics` vide, connu) ; `openspec validate --all` 91/91 ; `check_docs.py --strict` sans violation.
- [x] ✅ 5.2 Essai de l'auteur, quinze minutes au plus, sur une copie d'un projet : détacher un son, le rouvrir, le modifier (« * »), réinitialiser la disposition ; Reload puis Cancel, puis Discard ; clic droit et Delete sur un dossier non ouvert ; dupliquer un sprite et regarder les vignettes ; ouvrir deux projets de suite.
  Essai fait. L'auteur a joué les 16 gestes du dossier d'essai le 2026-12-31 (moteur `c5570e411`) : « tout OK ». Couvert par les gestes 1, 2, 3, 4, 5 et 8.

## 6. Corrections de la relecture du 2026-12-31

Rapport : 0 bloquant, 1 majeur, 9 mineurs.

- [x] ✅ 6.1 M1 : la VSync des démos se coupe après la lecture du projet (`ce36cbe70`). Test par l'ordre des appels dans la source : le démarrage demande un périphérique graphique.
- [x] ✅ 6.2 Mineurs 1 et 2 : préférences d'une version plus récente copiées, fichier sain jamais copié (`7c76a078b`).
- [x] ✅ 6.3 Mineur 3 : la recherche d'un document saute les dossiers interdits, `.git` et `.casaeditor` (`4bb65d708`).
- [x] ✅ 6.4 Mineur 4 : Copy et Cut de l'arbre ne prennent que le dossier cliqué (`c6c4790ad`).
- [x] ✅ 6.5 Mineur 7 : une copie qui n'est pas en UTF-8 n'est pas réécrite (`8dc68feec`).
- [x] ✅ 6.6 Mineur 6 : un sprite rechargé est reconnu par son identifiant de catalogue seul (`88a921a18`).
- [x] ✅ 6.7 Mineurs 5 et 7 : limites écrites dans `content-browser.md` et ADR-0577 (`868ba093d`).
- [x] ✅ 6.8 Mineur 8 : un catalogue qui n'est pas en UTF-8 est nommé (`bba8e8567`).
- [x] ✅ 6.9 Mineur 9 : document corrompu, document dont l'ouverture lève une exception (défaut trouvé, corrigé), changement de projet, son rouvert et sa question de Reload (`e257a74dd`, `461a03f79`). Restent sans test d'ouverture ni de câblage les sortes qui demandent un périphérique graphique.

## Points ouverts

- Aucun. S31-D18 : accepté par l'auteur le 2026-12-31 (tâches 4.4 et 4.5).
