# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

Plan approuvé par l'auteur le 2026-12-23. Ordre des chantiers : ce changement commence après la fusion de `fix/editor-camera-near-plane` dans `main`, puis `fix-shadow-casters-and-content`, puis `fix-child-entity-world-pose`.

Validation commune, non répétée : `dotnet build CasaEngine.Editor.MonoGame.sln` (et `CasaEngine.MonoGame.sln` quand le runtime est touché), les tests ciblés cités par `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`, et `python -I Tools/check_docs.py --strict` quand un document change. Chaque test nouveau est lancé une fois **avant** le correctif, et son échec est noté sous la tâche.

Documents : « Docs » donne les pages à corriger dans le même commit, avec leur index et la ligne du système dans `docs/documentation-coverage.md`.

## 1. Éditeur d'écrans

- [x] ✅ 1.1 S24-D27 : ne plus écrire une propriété absente (design, décision 1). Commit : `fix(screen-editor): do not write absent properties as empty attributes`.
  - Fichiers : `UIScreenXamlSerializer.cs`, `UIScreenSemanticSnapshot.cs`.
  - Test, dans `UIScreenXamlLosslessRoundTripTests` : poser `Width` sur un nœud qui ne l'a pas, annuler, sérialiser ; le résultat est identique octet pour octet à l'original. Un second test couvre un nœud ajouté dans l'éditeur, un troisième garde une chaîne vide saisie.
  - Docs : `docs/editor/ui-screen-editor/xaml-support-matrix.md:32`.
  - Échec avant correctif (2026-12-23) : `UndoneFirstAssignment_SerializesByteIdenticalToTheOriginal` et `..._OnANodeAddedInTheEditor_WritesNoAttribute` rouges (`Width=""` écrit) ; `TypedEmptyString_IsStillWritten` est un garde-fou, vert avant et après. Après : 140/140 sur `CasaEngine.Tests.ScreenEditor`.
  - Relecture (2026-12-23) : `UIScreenSemanticSnapshotTests` couvre l'instantané ; rouge sans la modification de l'instantané, vert avec.
- [x] ✅ 1.2 S24-D27 : garder le document quand l'aperçu échoue, et signaler l'enregistrement d'un document sans racine (décision 2). Commit : `fix(screen-editor): keep the document when its preview fails`.
  - Fichiers : `UIScreenPreviewPanel.cs` (`LoadDocumentDirectly`, `LoadAsset`, `TrySaveDocument`).
  - Test, dans `UIScreenPreviewPanelTests` : un document dont l'aperçu échoue reste le document courant et s'enregistre ; un document sans racine rend un échec, sans exception.
  - Docs : `ui-screen-editor/architecture.md:87` et `:139`.
  - Échec avant correctif (2026-12-23) : `LoadDocumentDirectly_WhenThePreviewFails…` (`Assert.Same`, document perdu), `LoadAsset_WhenOnlyThePreviewFails…` (`CurrentDocument` nul), `TrySaveDocument_WithoutRootNode…` (`InvalidOperationException`). Après : `UIScreenPreviewPanelTests` et `ScreenEditor.` 164/164.
- [ ] 🧪 1.3 N1 : refuser de supprimer ou de couper la racine (décision 3). Commit : `fix(screen-editor): refuse to delete or cut the root node`.
  - Fichiers : `RemoveNodeCommand.cs`, `UIScreenHierarchyPanel.cs`, `GameEditor.cs` (`ExecuteCut`).
  - Test, dans `UIScreenDocumentModelTests` : `CanRemove` est faux pour la racine, vrai pour un enfant. À la main : Suppr et Ctrl+X sur la racine affichent un message, et le presse-papiers ne change pas.
  - Docs : `docs/editor/ui-screens-editor.md`, `ui-screen-editor/screen-authoring-conventions.md`.
  - Échec avant correctif (2026-12-23) : `CanRemove_RefusesTheRoot_AndAllowsAChild` (`Assert.False`, avec un `CanRemove` qui acceptait tout). Après : `UIScreenDocumentModelTests` vert, build de la solution éditeur sans erreur.
  - 🧪 À la main : l'éditeur d'écrans n'a pas de touche Suppr ; vérifier sur la racine le bouton ✕ de la hiérarchie, « Delete » du menu contextuel et Ctrl+X (message, presse-papiers inchangé).
- [ ] 🧪 1.4 S24-D29 : refuser l'ajout sans sélection dans une racine feuille (décision 3). Commit : `fix(screen-editor): refuse to add a control to a leaf root without a selection`.
  - Fichiers : `AddNodeCommand.cs`, `UIScreenNodeFactory.cs`, `GameEditor.cs` (`OnToolboxControlRequested`).
  - Test, dans `UIScreenRootWrapperTests` : `CanAdd` est faux pour une racine feuille sans parent donné, vrai pour un document vide, une racine conteneur, ou une racine feuille sélectionnée (enveloppe actuelle conservée).
  - Docs : `ui-screens-editor.md`.
  - Échec avant correctif (2026-12-23) : `Add_WithoutSelection_IsRefused_OnlyWhenTheRootCannotHaveChildren` (`Assert.False`, avec un `CanAdd` qui acceptait tout). Après : `UIScreenRootWrapperTests` vert, build sans erreur.
  - 🧪 À la main : ajouter un contrôle sans sélection dans un écran à racine feuille affiche le message et n'ajoute rien.
- [x] ✅ 1.5 S24-D1 : rétablir remet les mêmes nœuds (décision 4). Commit : `fix(screen-editor): reinsert the same nodes on redo`.
  - Fichiers : `AddNodeCommand.cs`, `DuplicateNodeCommand.cs`, `PasteNodeCommand.cs`, `UIScreenNodeFactory.cs`.
  - Test, nouveau `CasaEngine.Tests/ScreenEditor/UIScreenRedoIdentityTests.cs` : pour l'ajout, la duplication et le collage, avec et sans enveloppe de racine, poser une propriété sur le nœud créé, tout annuler, tout rétablir ; l'identifiant est le même et la propriété est là.
  - Docs : `docs/architecture/ui-screens.md`, si elle décrit le défaut.
  - Échec avant correctif (2026-12-23) : 5 cas de `UIScreenRedoIdentityTests` sur 6 échouent sur le code de `HEAD` (le collage sans enveloppe réutilisait déjà son nœud). Après : `ScreenEditor.` 145/145. La fabrique n'a pas été découpée : la commande ne l'appelle qu'à la première exécution et replace ensuite ses propres nœuds. `docs/architecture/ui-screens.md` ne décrit pas le défaut.
- [ ] 🧪 1.6 S24-D2 : garder les modifications non enregistrées devant un changement externe, et avertir (décision 5). Commit : `fix(screen-editor): keep unsaved edits when the file changes on disk`.
  - Fichiers : `UIScreenPreviewPanel.cs`, `GameEditor.cs`.
  - Test, dans `UIScreenPreviewPanelTests` : la règle pure rend « garder et avertir » pour un écran modifié, « recharger » sinon, et n'avertit qu'une fois par version ; une lecture en échec garde le document. À la main : modifier le `.xaml` dans un autre éditeur, avec puis sans modification en cours.
  - Docs : `screen-authoring-conventions.md:300`, `ui-screens-editor.md`.
  - Échec avant correctif (2026-12-23) : 8 cas sur 10 (règle limitée au comportement d'alors, `ReloadedFromDisk` jamais levé, document perdu sur XAML illisible). Après : `UIScreenPreviewPanelTests` et `ScreenEditor.` 182/182.
  - 🧪 À la main : modifier le `.xaml` dans un autre éditeur, avec puis sans modification en cours (message, puis rechargement et historique vide).
- [ ] 🧪 1.7 S24-D2 : avertir avant d'écraser la version externe (décision 5). Commit : `fix(screen-editor): warn before a save overwrites an external change`.
  - Fichiers : `UIScreenPreviewPanel.cs`, `GameEditor.cs`, `GameEditor.Remote.cs` (`SaveProject`), et les coordinateurs `ModifiedScreenCloseCoordinator.cs` et `ModifiedScreensExitCoordinator.cs` si la reprise de l'action passe par eux.
  - Test : la règle de conflit compare les octets du `.xaml` et du `.uiscreen` ; Non laisse le fichier externe intact, l'écran modifié et la fermeture annulée ; Oui écrit et efface le conflit ; un second changement externe repose la question ; sans personne devant l'écran, rien n'est écrit et l'erreur nomme l'écran. À la main : Ctrl+S, fermeture de l'onglet, sortie de l'éditeur et changement de projet avec un conflit ; `project.save` à distance.
  - Docs : les mêmes pages que 1.6, et `docs/editor/editor-remote-control.md` pour le refus de `project.save`.
  - Échec avant correctif (2026-12-23) : `IsExternalConflict_…` (2 cas `true`) et `TrySaveDocument_AfterAnExternalChange_…`, avec une règle qui ne voyait aucun conflit. Après : aperçu, `ScreenEditor.` et coordinateurs 229/229. Les coordinateurs n'ont pas changé : la question est posée avant de leur rendre la réponse « Save », et un « Non » fait échouer l'enregistrement, ce qui annule la fermeture. La question couvre aussi « Open World ».
  - Après relecture (2026-12-23) : l'accord porte sur le contenu lu quand la question est posée, et la question revient s'il a changé ; un fichier illisible n'est jamais écrasé ; les octets écrits sont gardés sans relecture ; `project.save` échoue dès qu'un écran reste modifié et le nomme ; l'enchaînement des questions est dans `ScreenOverwriteQuestions`. Tests rouges avant : 6 sur 49 (`ScreenOverwriteQuestionsTests`, `UIScreenPreviewPanelTests`). Après : `Controls.`, `Editor.` et `ScreenEditor.` sans la catégorie `Graphics`, 2342/2342. Le câblage de `GameEditor` (boîte et `project.save`) n'a pas de test.
  - Mineurs de la relecture : la question et l'avertissement nomment le ou les fichiers changés ; « No » est la réponse d'Entrée et d'Échap ; une version revenue après un enregistrement est annoncée de nouveau ; sous automation, journal seulement. Tests rouges avant : 3 sur 49. Limites écrites dans le guide : `.uiscreen` non rechargé après Oui, double lecture au chargement.
  - Guides corrigés après relecture : `editor-shell.md`, `editor-workspace-layouts.md` et `editor-message-boxes.md` (erreurs d'enregistrement, sprite rouvert, nouvelle question).
  - 🧪 À la main : Ctrl+S, File > Save, fermeture de l'onglet, sortie, changement de projet, ouverture d'un monde, avec un conflit (Oui puis Non) ; `project.save` à distance.

## 2. Édition du monde

- [ ] 🧪 2.1 S29-D4 : une suppression par appui, avec le focus de la vue (décision 6). Commit : `fix(editor): delete the selection once per Delete key press`.
  - Fichiers : `GizmoTool/Gizmo.cs`, `EditorViewportGizmoInput.cs`, `EditorViewportGizmoController.cs`, et `TransformGizmoComponent.cs` si l'événement change.
  - Test, dans `EditorViewportGizmoInputTests` : touche tenue sur trois mises à jour, une seule demande ; sans focus, aucune ; relâchée puis appuyée, une deuxième. À la main : Suppr tenue sur une entité enfant dans la vue du monde, le parent reste ; dans la vue de l'éditeur d'entité, Suppr ne supprime rien (aperçu).
  - Docs : `docs/editor/world-editing.md:99`, `docs/architecture/world-editing.md:196`.
  - Fait : `EditorViewportGizmoInput.ReadDeleteKey` ; le gizmo ne lit plus la touche et expose `RequestDeleteSelection` (l’événement `DeleteSelectionEvent` ne change pas). Avant le correctif (ancienne règle « touche tenue »), 3 tests sur 24 échouaient : 3 demandes au lieu d’une, 2 sans focus au lieu de 0, 4 au lieu de 2. Après : 42/42 avec `HiddenEntitiesViewTests`, build de la solution éditeur, `check-docs --strict` 0 violation.
  - Après relecture : Suppr est ignorée tant que le bouton gauche tient une poignée (sinon la sélection passait au parent, que le glissement déplaçait sans historique ni état modifié), et l’état du clavier est suivi aussi pendant le Play, le pilotage de caméra et un aperçu sans gizmo. Rouge avant : Suppr acceptée pendant le glissement ; `GizmoDeleteKeyTests` avec l’ancienne lecture remise dans `Gizmo.Update` (1 suppression au lieu de 0). Le suivi pendant le Play n’a pas de test : sans gizmo, donc sans carte graphique, le contrôleur ne le rend pas observable. Après : 59/59, build de la solution éditeur.
  - À la réunion des lots : Suppr sur l’image exacte du relâchement supprimait l’entité et perdait l’entrée « Move » ; le glissement est maintenant enregistré avant la suppression (`GizmoDeleteOnReleaseTests`, rouge avant, vert après).
  - Constat : la vue de l’éditeur d’entité montre un monde d’aperçu, où `WorldViewportPanel` coupe déjà la suppression (`AllowDeleteSelection = !HasWorldOverride`) ; Suppr n’y supprime rien, avant comme après.
  - Reste à vérifier à la main : dans la vue du monde, tenir Suppr sur une entité enfant (l’enfant part, le parent reste) ; taper Suppr dans un champ de texte avec le pointeur sur la vue (rien n’est supprimé) ; presser Suppr pendant le glissement d’une poignée sur une entité enfant (rien n’est supprimé, ni au relâchement) ; arrêter le Play en tenant Suppr (rien n’est supprimé). La vue de l’éditeur d’entité ne supprime rien.
- [x] ✅ 2.2 S29-D26 : corriger `GetYawPitchRoll` sur place (décision 7), avec son ADR (statut `Proposed`, prochain numéro libre) et l'index `docs/decisions/README.md`. Commit : `fix(math): make GetYawPitchRoll the inverse of CreateFromYawPitchRoll`.
  - Fichiers : `QuaternionExtension.cs`, `TransformComponentEditor.cs` (valeur par défaut de la ligne Rotation), `ComponentEditorInspectorTests.cs` (commentaire devenu faux).
  - Test, nouveau `CasaEngine.Tests/Core/QuaternionExtensionTests.cs` : identité → zéro ; aller-retour sur une grille d'angles, comparé en rotation ; tangage de ±90° ; aucune valeur non finie. Un test de l'inspecteur : changer le lacet laisse le tangage et le roulis.
  - Builds : les deux solutions.
  - Docs : `docs/editor/editor-inspector.md:95`, `docs/editor/world-editing.md:153` et sa capture.
  - Fait : angles tirés de la matrice du quaternion (tangage dans [-π/2 ; π/2], roulis 0 au blocage de cardan), ADR-0403 (`Accepted`, approuvé par l’auteur le 2026-12-23 ; 0399 à 0402 sont pris sur d’autres branches locales), bouton de remise à zéro de la ligne Rotation. Avant le correctif, 5 tests échouaient sur 12 : identité lue (1,571 ; 0 ; 1,571), aller-retour faux sur la grille et à ±90°, changer le lacet tournait aussi les autres axes. Après : 36/36 avec `EditorViewportGizmoInputTests`, build des deux solutions, `check-docs --strict` 0 violation.
  - Captures refaites sur une copie temporaire de `Projects/EmptyProject` : `world-editing-component-transform.png` et `world-editing-camera-preview.png` (elle montrait aussi la rotation fausse).

## 3. Documents et enregistrement

- [x] ✅ 3.1 S28-D2 : garder la révision évincée (décision 8). Commit : `fix(editor): keep the modified state past the history capacity`.
  - Fichiers : `EditorHistoryStack.cs`.
  - Test, dans `EditorDirtyStateServiceTests` : 101 commandes puis tout annuler laisse le document modifié ; un enregistrement fait à la révision évincée le rend non modifié ; `Clear` garde son comportement.
  - Docs : `docs/editor/editor-history.md`.
  - Échec avant correctif (2026-12-23) : les tests « tout annuler reste modifié » et « enregistrement à la révision évincée » rouges ; le test de `Clear` est un garde-fou, vert avant et après. Après : 22/22 (`EditorDirtyStateServiceTests`, `ModifiedDocumentsTests`, `AssetDocumentHistoryContextTests`).
- [ ] 🧪 3.2 S28-D1 : signaler une erreur de fichier à l'enregistrement du monde (décision 9). Commit : `fix(editor): report a file error when saving the world`.
  - Fichiers : `GameEditor.cs` (`TryPersistWorld`, `SaveCurrentProject`, `SaveDockLayout`).
  - Test, à côté des tests existants de `TryPersistWorld` : `IOException` et `UnauthorizedAccessException` rendent faux et sont rapportées ; une autre exception remonte. À la main : monde en lecture seule, Ctrl+S puis fermeture.
  - Docs : `docs/editor/editor-shell.md`, `docs/architecture/editor-shell.md`.
  - Échec avant correctif (2026-12-23) : `TryPersistWorld_ReportsAFileError_…` (les deux exceptions remontaient). Après : `EditorWorldWriterTests` vert.
  - 🧪 À la main : monde en lecture seule, Ctrl+S puis fermeture.
- [ ] 🧪 3.3 S28-D4 : l'onglet d'un sprite active son document. Commit : `fix(editor): activate the sprite document from its tab`.
  - Fichiers : `GameEditor.cs` (`SyncActiveEditorDocumentFromDockState` : branche `TryGetSpriteAssetInspectorPanel` vers `ActivateSpriteDocument`).
  - Test : pas de test unitaire, la méthode dépend de l'éditeur entier ; à la main, deux onglets (monde, sprite), modifier les deux, passer de l'un à l'autre, Ctrl+Z et Ctrl+S sur chacun.
  - Docs : `docs/editor/sprites-editor.md`, `docs/editor/editor-shell.md`.
  - Pas de test unitaire (prévu par la tâche) ; build sans erreur. `sprites-editor.md` ne décrivait pas le défaut : inchangé.
  - 🧪 À la main : deux onglets (monde, sprite), modifier les deux, passer de l'un à l'autre, Ctrl+Z et Ctrl+S sur chacun ; aussi après Load Layout, Reset Layout et la fermeture de l'onglet voisin.
- [x] ✅ 3.4 S15-D24 : rouvrir un sprite modifié garde ses modifications. Commit : `fix(editor): keep unsaved sprite edits when the sprite is opened again`.
  - Fichiers : `GameEditor.cs:6557` (`IsModified` au lieu de `IsDirty`), avec une règle pure extraite.
  - Test, dans `SpriteAssetInspectorPanelTests` : après une modification passée par l'historique, la règle refuse le rechargement ; après enregistrement, elle l'accepte.
  - Docs : `sprites-editor.md`, `docs/architecture/sprites.md`.
  - Échec avant correctif (2026-12-23) : `Opening_A_Sprite_Again_Reads_Its_File_Only_When_It_Is_Not_Modified` (`Assert.False`, avec la règle sur `IsDirty`). Après : `SpriteAssetInspectorPanelTests` vert. `docs/architecture/sprites.md` ne décrit pas le défaut : inchangé.

## 4. Fichiers et projets

- [ ] 🧪 4.1 S31-D2 : ne rien écraser à la restauration depuis la corbeille (décision 10). Commits : `fix(content-browser): refuse to restore over an existing file`, puis `fix(content-browser): restore under a free name when the destination is taken` (décision de l'auteur du 2026-12-23), puis `fix(content-browser): keep a restored screen on its own xaml`.
  - Fichiers : `ContentBrowserTrashService.cs`, `FileOperationService.cs`, `ContentBrowserPanel.cs` (`ExecutedContentBrowserCommand`).
  - Test, dans `FileOperationServiceTests`, avec un vrai `EditorHistoryStack` : fichier puis dossier recréé, restauré sous un nom libre ; nouveau fichier renommé dans l'éditeur entre-temps ; plusieurs éléments dont un occupé ; annuler, rétablir, annuler.
  - Docs : `docs/editor/content-browser.md:122` et `:226`.
  - Échec avant correctif (2026-12-23) : 4 des 7 tests de `FileOperationServiceTests` rouges (fichier, dossier, deux éléments : annulation acceptée ; commande : le nouveau fichier part à la corbeille au rétablissement) ; 7/7 après.
  - Relecture (2026-12-23) : un échec en cours de route laissait un état partiel. 4 tests rouges avant correctif (annulation, rétablissement, catalogue en lecture seule dans les deux sens), 11/11 après.
  - Restauration sous un nom libre : 5 tests rouges avant, 12/12 après.
  - Écran restauré avec son XAML : 4 tests rouges avant, 16/16 après.
  - Seconde relecture : `fix(content-browser): never move or erase a file the trash entry does not own` (7 tests rouges avant, 24/24 après), puis `fix(content-browser): undo a redone copy or import completely` (6 rouges, 30/30). D2 (les autres entrées de l'historique) : `fix(content-browser): refuse to undo onto a file that took the place` (6 tests rouges avant, 43/43 après).
  - 🧪 À la main : dans le navigateur de contenu, supprimer, recréer le même nom, annuler (message avec les deux noms, rien d'écrasé), rétablir, annuler.
- [ ] 🧪 4.2 S07-D14 : New Project refuse un dossier occupé (décision 11). Commit : `fix(editor): refuse to create a project over an existing one`.
  - Fichiers : `EditorProjectAuthoringService.cs`, `ProjectLauncherWindow.cs`, `GameEditor.cs` (`QueueProjectCreate`).
  - Test, dans `EditorProjectAuthoringServiceTests` : un cas par fichier témoin, et un projet d'un autre nom seul est accepté ; aucun octet du dossier ne change et le projet ouvert reste ouvert ; un dossier vide est accepté. À la main : le lanceur affiche le refus et reste ouvert.
  - Docs : `gameplay-csproj-scaffolding.md:138`, `scripting-and-coroutines-editor.md:117`, `docs/architecture/scripting-and-coroutines.md:225`, `editor-shell.md:45` ; relire `docs/tutorials/first-world-in-the-editor.md`.
  - Échec avant correctif (2026-12-23) : `CreateProject_InAFolderThatHoldsAProject_IsRefused_AndChangesNothing`, 3 cas (`Assert.Throws` sans exception). Après : `EditorProjectAuthoringServiceTests` 19/19. Le tutoriel ne parle pas de New Project : inchangé.
  - 🧪 À la main : dans le lanceur, New Project sur un dossier qui contient un projet affiche le refus et le lanceur reste ouvert.
- [x] ✅ 4.3 S09-D24 : ne plus réécrire le `.texture` d'une autre image (décision 12). Commit : `fix(import): do not overwrite the texture asset of another image`.
  - Fichiers : `EditorAssetImportService.cs`.
  - Test, dans `EditorAssetImportServiceTests` : `wood.png` et son `.texture` présents, importer `wood.jpg` ; l'ancien `.texture` est inchangé et le nouveau désigne l'image importée (`wood_2.jpg` quand elle vient d'ailleurs, `wood.jpg` quand elle est déjà dans le dossier). Deux images de même nom de base dans un seul import. Réimporter la même image n'ajoute pas de fichier.
  - Image seule (Import File), seconde relecture : `fix(import): reuse an identical image in a direct file import` (4 tests rouges avant, 82/82 après avec les tests d'import et Tiled).
  - Docs : `docs/architecture/assets.md:184` et `:191`, `docs/editor/assets-editor.md:71`.
  - Échec avant correctif (2026-12-23) : « autre extension, même nom de base » et « deux images du même import » rouges ; « réimport de la même image » est un garde-fou, vert avant et après. Après : 22/22 (`EditorAssetImportServiceTests`, `FileOperationServiceTests`). La nouvelle image prend le nom suivant de la suite (`wood_2.jpg`, `wood_2.texture`), comme le dit la décision 12.
  - Relecture (2026-12-23) : une image déjà dans le dossier avec un nom de base pris gagnait une copie à chaque import. 2 tests rouges avant correctif, 17/17 après.
  - Décision de l'auteur (2026-12-23) : une image identique déjà importée est réutilisée, commit `fix(import): reuse an already imported identical image`. 2 tests rouges avant (contenu identique, contenu différent importé deux fois), 19/19 après.

## 5. Intégration

- [x] ✅ 5.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), `openspec validate --all`, `bash Tools/check-docs.sh --strict`. Faire relire le code par un agent `general-purpose` sur opus et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the editor data loss fixes`.

  Sorties du 2026-12-23 sur `d18aec37e` (lots A à D réunis et les deux corrections de la troisième relecture), avant la relecture finale :

  - Builds de `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur.
  - Tests ciblés hors `Graphics` (`Editor`, `EditorServices`, `ScreenEditor`, `Core`, `ContentBrowser`, `Controls`) : 4348/4348.
  - `openspec validate --all` : 13 passés, 0 échec. `check-docs.sh --strict` : 0 violation.
  - Suite complète par groupes sous le chien de garde, un seul passage, aucun autre `testhost` au départ, tests graphiques compris : 15370 réussis, 0 échec, 0 ignoré, 37 groupes en `exit=0`. Pics : 18 objets USER, 17 GDI, aucune action du chien de garde. Le script rend 1 parce que le groupe `Diagnostics` est vide : ce dossier ne contient que le framework de test, sans aucun test.
  - Essais dans l'éditeur, sur une copie de `TimedScreenSample`, par la CLI `casa-editor` : `project.save` avec un écran en conflit refusé en nommant l'écran, fichier externe intact ; même refus avec un `.xaml` verrouillé ; monde en lecture seule, enregistrement en échec, fichier intact, éditeur vivant ; changement externe sur un écran modifié à distance, modification gardée et avertissement. Constat : « Project saved » est journalisé même quand un écran a échoué (défaut D1 de l'audit du shell, hors chantier). Pas quand le monde échoue : l'exception saute cette ligne, et le journal de l'essai s'arrête à l'erreur « Save Project ».
  - Non faits ici : les gestes à l'écran (recette de l'auteur, voir « Workflow follow-up »).

  Relecture finale du 2026-12-23 (`4b9e16de5..d18aec37e`, lecture seule) :

  - Code (opus) : fusionnable dans `main`, aucun défaut bloquant.
  - `doc-verifier` : REFUTED pour `architecture/world-editing.md`, `editor/assets-editor.md`, `editor/editor-history.md`, `editor/editor-message-boxes.md`, `editor/world-editing.md` et `tutorials/ui-screen.md` ; CONFIRMED pour les 20 autres documents du diff, sur les sujets du chantier.
  - Les points relevés et les mineurs de documentation sont corrigés ensuite ; ces corrections n'ont pas été repassées par `doc-verifier`.
  - Trois limites de croisement entre lots sont écrites dans les guides (sprite modifié restauré sous un autre nom, écran modifié dont le XAML est restauré sous un autre nom, échec d'enregistrement d'un écran sans boîte) ; la première est à traiter dans un chantier suivant.

## Exécution en parallèle

Demande de l'auteur du 2026-12-23. Règles communes :

- Au plus 4 workers à la fois, relecteurs compris, et un commit par tâche, fait par un seul worker après réunion des parties.
- Dans une tâche : fixer d'abord les signatures nouvelles, puis code et tests s'écrivent en même temps dans des fichiers différents. Le test tourne une fois sur le code d'avant, le correctif vient ensuite. Un seul build à la fois par worktree.
- La documentation se prépare pendant le code et se corrige sur le diff final. Build, tests verts, relecture du diff, puis commit restent dans cet ordre.
- `docs/decisions/README.md`, `docs/documentation-coverage.md` et ce `tasks.md` : un seul worker les écrit à la fois, juste avant son commit.
- Les tests graphiques passent en série sur la machine. La suite complète tourne une seule fois, dans la tâche d'intégration, jamais dans deux worktrees à la fois.

Dans chaque tâche :

| Tâche | En même temps | Pas en même temps |
|---|---|---|
| 1.1, 3.1 | Code et test, puis la page de doc pendant la relecture | Trop petites pour plus d'un worker de code |
| 1.2, 1.3, 1.4 | Test ; code ; doc | `UIScreenPreviewPanel.cs` ou `GameEditor.cs` : un seul worker de code |
| 1.5 | Test d'identité ; code ; doc | Les trois commandes dépendent de la fabrique découpée : elle d'abord |
| 1.6 | Règle pure et son test ; doc | Le branchement dans le panneau et `GameEditor.cs`, après la règle |
| 1.7 | Règle de conflit et son test ; réponse de `project.save` ; doc | Les quatre chemins d'enregistrement, tous dans `GameEditor.cs` |
| 2.1 | Règle d'appui et son test ; doc | `Gizmo.cs` et le contrôleur changent ensemble |
| 2.2 | Méthode et ses tests ; texte de l'ADR ; doc | L'inspecteur et la capture, après la méthode |
| 3.2 | Test ; code ; doc | - |
| 3.3, 3.4 | Rien d'utile : quelques lignes et une vérification à la main | - |
| 4.1 | Test ; code ; doc | Service et commande changent ensemble |
| 4.2 | Règle et son test ; doc | Lanceur et `GameEditor.cs`, après la règle |
| 4.3 | Test ; code ; doc | - |
| 5.1 | Relecture du code et des documents | Builds, puis suite complète, seuls sur la machine |

Lots possibles dans des worktrees distincts, sans fichier de code, de test ni de guide en commun (indication ; seuls les fichiers partagés ci-dessus se croisent) :

| Lot | Tâches, dans l'ordre | Fichiers de code |
|---|---|---|
| A | 1.2 à 1.7, 3.2, 3.3, 3.4, 4.2 | `GameEditor.cs`, `GameEditor.Remote.cs`, `UIScreenPreviewPanel.cs`, `UIScreenHierarchyPanel.cs`, commandes et fabrique d'écran, coordinateurs de fermeture, `EditorProjectAuthoringService.cs`, `ProjectLauncherWindow.cs` |
| B | 2.1, 2.2 | `Gizmo.cs`, `TransformGizmoComponent.cs`, `EditorViewportGizmoInput.cs`, `EditorViewportGizmoController.cs`, `QuaternionExtension.cs`, `TransformComponentEditor.cs` |
| C | 4.1 | `ContentBrowserTrashService.cs`, `FileOperationService.cs`, `ContentBrowserPanel.cs` |
| D | 1.1, 3.1, 4.3 | `UIScreenXamlSerializer.cs`, `UIScreenSemanticSnapshot.cs`, `EditorHistoryStack.cs`, `EditorAssetImportService.cs` |

- Le lot A ne se découpe pas : presque toutes ses tâches touchent `GameEditor.cs`, et les autres partagent leurs fichiers avec elles. Il fixe la durée du chantier.
- 2.1 et 2.2 n'ont pas de code commun, mais corrigent toutes deux `docs/editor/world-editing.md` : même lot.
- Quatre lots occupent les quatre workers : il n'en reste alors aucun pour paralléliser l'intérieur d'une tâche.
- 5.1 attend la réunion de tous les lots.

## Points ouverts

P1 et P2 ont été tranchées par l'auteur le 2026-12-23 (`design.md`, décisions 5 et 11).

- B1 (4.1), tranchée par l'auteur le 2026-12-23 : restauration sous un nom libre (`design.md`, décision 10).
- D2 (4.1), tranchée par l'auteur le 2026-12-23 : les chemins trouvés pris sont retenus et les entrées plus anciennes qui les visent sont refusées (`design.md`, décision 10).

## Workflow follow-up

- Recette de l'auteur sur les vérifications manuelles de 1.3, 1.4, 1.6, 1.7, 2.1, 3.2, 3.3, 4.1 et 4.2 (🧪 jusque-là).
- Chantier suivant : un sprite modifié qui garde l'ancien chemin après une restauration sous un nom libre écrit sur le nouveau fichier (`content-browser.md`, D3).
- `openspec archive fix-editor-data-loss` après la fusion.
