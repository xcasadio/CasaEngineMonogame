# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

Validation commune, non répétée : `dotnet build CasaEngine.Editor.MonoGame.sln` (et `CasaEngine.MonoGame.sln` quand le runtime est touché), les tests ciblés cités par `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`, et `bash Tools/check-docs.sh --strict` quand un document change. Chaque test nouveau est lancé une fois **avant** le correctif, et son échec est noté sous la tâche.

Documents : « Docs » donne les pages à corriger dans le même commit, avec leur index et la ligne du système dans `docs/documentation-coverage.md`.

## 1. Éditeur d'écrans

- [ ] ⏳ 1.1 S24-D27 : ne plus écrire une propriété absente (design, décision 1). Commit : `fix(screen-editor): do not write absent properties as empty attributes`.
  - Fichiers : `UIScreenXamlSerializer.cs`, `UIScreenSemanticSnapshot.cs`.
  - Test, dans `UIScreenXamlLosslessRoundTripTests` : poser `Width` sur un nœud qui ne l'a pas, annuler, sérialiser ; le résultat est identique octet pour octet à l'original. Un second test couvre un nœud ajouté dans l'éditeur, un troisième garde une chaîne vide saisie.
  - Docs : `docs/editor/ui-screen-editor/xaml-support-matrix.md:32`.
- [ ] ⏳ 1.2 S24-D27 : garder le document quand l'aperçu échoue, et signaler l'enregistrement d'un document sans racine (décision 2). Commit : `fix(screen-editor): keep the document when its preview fails`.
  - Fichiers : `UIScreenPreviewPanel.cs` (`LoadDocumentDirectly`, `LoadAsset`, `TrySaveDocument`).
  - Test, dans `UIScreenPreviewPanelTests` : un document dont l'aperçu échoue reste le document courant et s'enregistre ; un document sans racine rend un échec, sans exception.
  - Docs : `ui-screen-editor/architecture.md:87` et `:139`.
- [ ] ⏳ 1.3 N1 : refuser de supprimer ou de couper la racine (décision 3). Commit : `fix(screen-editor): refuse to delete or cut the root node`.
  - Fichiers : `RemoveNodeCommand.cs`, `UIScreenHierarchyPanel.cs`, `GameEditor.cs` (`ExecuteCut`).
  - Test, dans `UIScreenDocumentModelTests` : `CanRemove` est faux pour la racine, vrai pour un enfant. À la main : Suppr et Ctrl+X sur la racine affichent un message, et le presse-papiers ne change pas.
  - Docs : `docs/editor/ui-screens-editor.md`, `ui-screen-editor/screen-authoring-conventions.md`.
- [ ] ⏳ 1.4 S24-D29 : refuser l'ajout sans sélection dans une racine feuille (décision 3). Commit : `fix(screen-editor): refuse to add a control to a leaf root without a selection`.
  - Fichiers : `AddNodeCommand.cs`, `UIScreenNodeFactory.cs`, `GameEditor.cs` (`OnToolboxControlRequested`).
  - Test, dans `UIScreenRootWrapperTests` : `CanAdd` est faux pour une racine feuille sans parent donné, vrai pour un document vide, une racine conteneur, ou une racine feuille sélectionnée (enveloppe actuelle conservée).
  - Docs : `ui-screens-editor.md`.
- [ ] ⏳ 1.5 S24-D1 : rétablir remet les mêmes nœuds (décision 4). Commit : `fix(screen-editor): reinsert the same nodes on redo`.
  - Fichiers : `AddNodeCommand.cs`, `DuplicateNodeCommand.cs`, `PasteNodeCommand.cs`, `UIScreenNodeFactory.cs`.
  - Test, nouveau `CasaEngine.Tests/ScreenEditor/UIScreenRedoIdentityTests.cs` : pour l'ajout, la duplication et le collage, avec et sans enveloppe de racine, poser une propriété sur le nœud créé, tout annuler, tout rétablir ; l'identifiant est le même et la propriété est là.
  - Docs : `docs/architecture/ui-screens.md`, si elle décrit le défaut.
- [ ] ⏳ 1.6 S24-D2 : garder les modifications non enregistrées devant un changement externe, et avertir (décision 5). Commit : `fix(screen-editor): keep unsaved edits when the file changes on disk`.
  - Fichiers : `UIScreenPreviewPanel.cs`, `GameEditor.cs`.
  - Test, dans `UIScreenPreviewPanelTests` : la règle pure rend « garder et avertir » pour un écran modifié, « recharger » sinon, et n'avertit qu'une fois par version ; une lecture en échec garde le document. À la main : modifier le `.xaml` dans un autre éditeur, avec puis sans modification en cours.
  - Docs : `screen-authoring-conventions.md:300`, `ui-screens-editor.md`.
- [ ] ⏳ 1.7 S24-D2 : avertir avant d'écraser la version externe (décision 5). **Attend la réponse à P1.** Commit : `fix(screen-editor): warn before a save overwrites an external change`.
  - Fichiers : `UIScreenPreviewPanel.cs`, `GameEditor.cs`, et la fermeture d'écran modifié si P1 la touche.
  - Test : la règle de conflit compare les octets du `.xaml` et du `.uiscreen` ; un refus laisse le fichier externe intact et l'écran modifié ; un accord écrit et efface le conflit.
  - Docs : les mêmes pages que 1.6.

## 2. Édition du monde

- [ ] ⏳ 2.1 S29-D4 : une suppression par appui, avec le focus de la vue (décision 6). Commit : `fix(editor): delete the selection once per Delete key press`.
  - Fichiers : `GizmoTool/Gizmo.cs`, `EditorViewportGizmoInput.cs`, `EditorViewportGizmoController.cs`.
  - Test, dans `EditorViewportGizmoInputTests` : touche tenue sur trois mises à jour, une seule demande ; sans focus, aucune ; relâchée puis appuyée, une deuxième. À la main : Suppr tenue sur une entité enfant, dans la vue du monde et dans l'éditeur d'entité ; le parent reste.
  - Docs : `docs/editor/world-editing.md:99`, `docs/architecture/world-editing.md:196`.
- [ ] ⏳ 2.2 S29-D26 : corriger `GetYawPitchRoll` sur place (décision 7), avec son ADR (statut `Proposed`, prochain numéro libre) et l'index `docs/decisions/README.md`. Commit : `fix(math): make GetYawPitchRoll the inverse of CreateFromYawPitchRoll`.
  - Fichiers : `QuaternionExtension.cs`, `TransformComponentEditor.cs` (valeur par défaut de la ligne Rotation), `ComponentEditorInspectorTests.cs` (commentaire devenu faux).
  - Test, nouveau `CasaEngine.Tests/Core/QuaternionExtensionTests.cs` : identité → zéro ; aller-retour sur une grille d'angles, comparé en rotation ; tangage de ±90° ; aucune valeur non finie. Un test de l'inspecteur : changer le lacet laisse le tangage et le roulis.
  - Builds : les deux solutions.
  - Docs : `docs/editor/editor-inspector.md:95`, `docs/editor/world-editing.md:153` et sa capture.

## 3. Documents et enregistrement

- [ ] ⏳ 3.1 S28-D2 : garder la révision évincée (décision 8). Commit : `fix(editor): keep the modified state past the history capacity`.
  - Fichiers : `EditorHistoryStack.cs`.
  - Test, dans `EditorDirtyStateServiceTests` : 101 commandes puis tout annuler laisse le document modifié ; un enregistrement fait à la révision évincée le rend non modifié ; `Clear` garde son comportement.
  - Docs : `docs/editor/editor-history.md`.
- [ ] ⏳ 3.2 S28-D1 : signaler une erreur de fichier à l'enregistrement du monde (décision 9). Commit : `fix(editor): report a file error when saving the world`.
  - Fichiers : `GameEditor.cs` (`TryPersistWorld`, `SaveCurrentProject`, `SaveDockLayout`).
  - Test, à côté des tests existants de `TryPersistWorld` : `IOException` et `UnauthorizedAccessException` rendent faux et sont rapportées ; une autre exception remonte. À la main : monde en lecture seule, Ctrl+S puis fermeture.
  - Docs : `docs/editor/editor-shell.md`, `docs/architecture/editor-shell.md`.
- [ ] ⏳ 3.3 S28-D4 : l'onglet d'un sprite active son document. Commit : `fix(editor): activate the sprite document from its tab`.
  - Fichiers : `GameEditor.cs` (`SyncActiveEditorDocumentFromDockState` : branche `TryGetSpriteAssetInspectorPanel` vers `ActivateSpriteDocument`).
  - Test : pas de test unitaire, la méthode dépend de l'éditeur entier ; à la main, deux onglets (monde, sprite), modifier les deux, passer de l'un à l'autre, Ctrl+Z et Ctrl+S sur chacun.
  - Docs : `docs/editor/sprites-editor.md`, `docs/editor/editor-shell.md`.
- [ ] ⏳ 3.4 S15-D24 : rouvrir un sprite modifié garde ses modifications. Commit : `fix(editor): keep unsaved sprite edits when the sprite is opened again`.
  - Fichiers : `GameEditor.cs:6557` (`IsModified` au lieu de `IsDirty`), avec une règle pure extraite.
  - Test, dans `SpriteAssetInspectorPanelTests` : après une modification passée par l'historique, la règle refuse le rechargement ; après enregistrement, elle l'accepte.
  - Docs : `sprites-editor.md`, `docs/architecture/sprites.md`.

## 4. Fichiers et projets

- [ ] ⏳ 4.1 S31-D2 : refuser une restauration sur une destination occupée (décision 10). Commit : `fix(content-browser): refuse to restore over an existing file`.
  - Fichiers : `ContentBrowserTrashService.cs`, `FileOperationService.cs`, `ContentBrowserPanel.cs` (`ExecutedContentBrowserCommand`).
  - Test, dans `FileOperationServiceTests` : fichier puis dossier recréé, contenu intact après l'annulation, élément toujours dans la corbeille ; deux éléments dont un occupé, aucun restauré ; annulation refusée puis rétablissement, aucun fichier touché ; destination libérée, la nouvelle annulation réussit.
  - Docs : `docs/editor/content-browser.md:122` et `:226`.
- [ ] ⏳ 4.2 S07-D14 : New Project refuse un dossier occupé (décision 11). **Attend la confirmation de P2.** Commit : `fix(editor): refuse to create a project over an existing one`.
  - Fichiers : `EditorProjectAuthoringService.cs`, `ProjectLauncherWindow.cs`, `GameEditor.cs` (`QueueProjectCreate`).
  - Test, dans `EditorProjectAuthoringServiceTests` : un cas par fichier témoin ; aucun octet du dossier ne change et le projet ouvert reste ouvert ; un dossier vide est accepté. À la main : le lanceur affiche le refus et reste ouvert.
  - Docs : `gameplay-csproj-scaffolding.md:138`, `scripting-and-coroutines-editor.md:117`, `docs/architecture/scripting-and-coroutines.md:225`, `editor-shell.md:45` ; relire `docs/tutorials/first-world-in-the-editor.md`.
- [ ] ⏳ 4.3 S09-D24 : ne plus réécrire le `.texture` d'une autre image (décision 12). Commit : `fix(import): do not overwrite the texture asset of another image`.
  - Fichiers : `EditorAssetImportService.cs`.
  - Test, dans `EditorAssetImportServiceTests` : `wood.png` et son `.texture` présents, importer `wood.jpg` ; l'ancien `.texture` est inchangé et le nouveau désigne `wood.jpg`. Deux images de même nom de base dans un seul import. Réimporter la même image n'ajoute pas de fichier.
  - Docs : `docs/architecture/assets.md:184` et `:191`, `docs/editor/assets-editor.md:71`.

## 5. Intégration

- [ ] ⏳ 5.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), `openspec validate --all`, `bash Tools/check-docs.sh --strict`. Faire relire le code par un agent `general-purpose` sur opus et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the editor data loss fixes`.

## Points ouverts

- P1 (forme de l'avertissement avant écrasement) bloque 1.7. P2 (ce qui compte comme un projet) bloque 4.2. Texte et propositions : `design.md`, Open Questions.

## Workflow follow-up

- Recette de l'auteur sur les vérifications manuelles de 1.3, 1.6, 1.7, 2.1, 3.2, 3.3 et 4.2 (🧪 jusque-là).
- Passage de l'ADR de `Proposed` à `Accepted`.
- `openspec archive fix-editor-data-loss` après la fusion.
