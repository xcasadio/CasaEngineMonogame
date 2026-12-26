# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked.

Contenu approuvé par l'auteur le 2026-12-23. Branche `xcasadio/screen-editor-bindings`, partie de `fix/editor-data-loss` (`d18aec37e`).

Validation commune : `dotnet build CasaEngine.Editor.MonoGame.sln`, tests ciblés par classe, chaque test nouveau lancé une fois avant le correctif et son échec noté sous la tâche.

- [x] ✅ 1. Bindings. Commit : `fix(screen-editor): clear and restore property bindings`.
  - Fichiers : `UIScreenPropertyValue.cs`, `UIScreenNode.cs`, `SetPropertyCommand.cs`, `ApplyConstraintCommand.cs` (même défaut : annuler une contrainte perdait une taille liée), `UIScreenInspectorPanel.cs`.
  - Échec avant correctif (2026-12-23) : 5 tests de `UIScreenBindingPropertyTests` et `ABoundProperty_…` de `UIScreenInspectorPanelInspectorTests` rouges ; `Undo_OfAConstraint_…` rouge avec l'ancien `ApplyConstraintCommand` seul. `ADataBindingMarkup_StaysText` est un garde-fou. Après : 170/170 sur `ScreenEditor.` et les deux classes d'inspecteur, `UIScreenBindingPropertyTests` 7/7.
- [ ] 🧪 2. Historique d'un écran rechargé. Commit : `fix(screen-editor): forget the history of a reloaded screen`.
  - Fichiers : `UIScreenPreviewPanel.cs` (`LoadAsset` signale le remplacement ; `GameEditor` y branche déjà `ForgetScreenHistory`).
  - Échec avant correctif (2026-12-23) : `LoadAsset_OfAScreenAlreadyShown_…` rouge. Après : `UIScreenPreviewPanelTests` 50/50.
  - 🧪 À la main : modifier un écran, enregistrer, le rouvrir depuis le Content Browser ; Ctrl+Z ne fait rien et l'onglet n'a pas d'astérisque.
- [ ] 🧪 3. Commentaires à l'enveloppe de la racine. Commit : `fix(screen-editor): keep xaml comments when the root is wrapped`.
  - Fichiers : `UIScreenXamlSerializer.cs` (design, décision 3).
  - Échec avant correctif (2026-12-23) : 5 cas de `UIScreenRootWrapperCommentsTests` sur 5 rouges. L'ajout sous une racine feuille écrivait en plus un `TextBlock` racine portant les attributs et les enfants de l'enveloppe. Après : 970/970 sur `ScreenEditor.`, `UIScreen*`, `UI.` et `InspectorPendingEditTests`, hors `Graphics` ; build de `CasaEngine.Editor.MonoGame.sln` sans erreur.
  - 🧪 À la main : dupliquer la racine `StackPanel` d'un écran commenté, enregistrer, relire le fichier et rouvrir l'écran.

Ajoutées avec l'accord de l'auteur le 2026-12-23, après la fusion de `fix/editor-data-loss` (documents corrigés).

- [ ] 🧪 4. Sprite restauré sous un nom libre. Commit : `fix(editor): save an open sprite to its current path after a restore`.
  - Fichiers : `OpenAssetFile.cs` (nouveau) ; les inspecteurs sprite, animation 2D, cutscene, entité, matériau, particule, son, texture, modèle statique et effet visuel (défaut partagé, quelques lignes chacun).
  - Non corrigés alors (chemin gardé) : mixeur audio (corrigé par la tâche 6), écran d'UI (écrit le XAML chargé ; il ne demande que si un autre contenu occupe ce chemin). Les éditeurs de tilemap et d'animation clip n'ont pas cette écriture.
  - Échec avant correctif (2026-12-24) : 3 tests de `SpriteAssetInspectorPanelTests` rouges. Après : 2193/2193 sur `CasaEngine.Tests.Editor.`, `*AssetInspectorPanel*` et `*DocumentPanel*`, hors `Graphics`. Huit des neuf autres panneaux sont testés par la tâche 9.
  - 🧪 À la main : modifier un sprite, le supprimer, en créer un du même nom, annuler, Ctrl+S.
- [ ] 🧪 5. Message « Project saved ». Commit : `fix(editor): log project saved only when everything was saved`.
  - Fichiers : `ModifiedDocuments.cs` (`DescribeProjectSave`), `GameEditor.cs` (`SaveCurrentProjectCore`). Le résultat de `SaveCurrentProject` et de `project.save` ne change pas.
  - Échec avant correctif (2026-12-24) : `DescribeProjectSave_WithADocumentLeftModified_…` rouge avec la fonction rendant l'ancien message. Après : 2547/2547 sur `Editor.`, `ScreenEditor.` et `UIScreen*`, hors `Graphics`.
  - 🧪 À la main : un `.xaml` en lecture seule, écran modifié, Ctrl+S : l'avertissement le nomme, sans « Project saved ».

Ajoutées après la relecture du 2026-12-24 (acceptée avec réserves, aucun bloquant), fusion de `main` `b15bc3589` faite avant (`c1ba8e02b`). La phrase périmée de `docs/architecture/editor-shell.md` sur « Project saved » est corrigée dans `6f9630d2e`.

- [x] ✅ 6. Mixeur audio. Commit : `fix(editor): save an open audio mixer to its current path`.
  - Fichiers : `AudioMixerDocument.cs` (`MoveTo`, ajout public), `AudioMixerPanel.cs`, `AudioMixerPanelTests.cs` ; spec `editor-documents`, `content-browser.md`.
  - Échec avant correctif (2026-12-24), suivi neutralisé dans le panneau : 3 tests sur 3 rouges (l'autre fichier écrasé, l'asset supprimé réécrit). Après : 1658/1658 sur `Editor.AudioMixer*` et `Audio`.
- [x] ✅ 7. Annulation sur un élément de propriété. Commit : `fix(screen-editor): restore a property element on undo`.
  - Fichiers : `UIScreenPropertyValue.cs` (`Restore` rend aussi `ValueType`), `SetPropertyCommand.cs`, `ApplyConstraintCommand.cs`, `UIScreenBindingPropertyTests.cs`.
  - Échec avant correctif (2026-12-24) : 2 cas sur 2 rouges. Après : 163/163 sur `ScreenEditor.`. Sans enregistrement intermédiaire le fichier est identique octet pour octet ; avec, l'élément est recréé (mise en forme non garantie).

- [x] ✅ 8. Spec et pièces OpenSpec après relecture. Commit : `docs(openspec): state the undo and save limits exactly`.
  - L'ordre des attributs n'est pas corrigé : tout attribut retiré puis réécrit après un enregistrement passe après les autres (`SetOrCreateAttribute`), ce n'est pas propre aux bindings ; garder la position demanderait de mémoriser l'ordre d'origine dans le modèle. La spec le dit.

- [x] ✅ 9. Tests de chemin des autres documents. Commit : `test(editor): cover the followed asset path of eight documents`.
  - Fichier : `OpenAssetPathFollowTests.cs` (asset déplacé et asset supprimé, pour animation 2D, cutscene, matériau, particule, son, modèle statique, texture, effet visuel). Sprite et mixeur ont leurs tests.
  - Ajoutés après le correctif : 16 cas sur 16 rouges avec `OpenAssetFile.TryFollow` neutralisé à la main (2026-12-24), 16 sur 16 verts avec.
  - Non couvert : le document d'entité. Son panneau exige le runtime hébergé de l'éditeur (`PreviewWorldDriver` refuse `null`) et son chargement construit un monde d'aperçu.

## Validation de la réunion

- Vérifié sur la réunion `integration/screen-editor-and-shadows` (`d80145737` : `954519ad7` et `59c852d13`, sans conflit, MGUI `3bb259bbb`, aucun numéro d'ADR en double), le 2026-12-24 : les deux solutions et `CasaEngine.Tests` buildent (0 erreur) ; suite complète par `run-test-groups.sh`, tests graphiques compris et en série, de 4 h 46 à 5 h 05 : **15 904 tests, 15 904 réussis**, 0 échec, 0 ignoré, aucun hôte arrêté (`Diagnostics` n'a pas de test, d'où le code 1 du script) ; pics de l'hôte de test 18 objets USER et 16 GDI ; `openspec validate --all` 15/15 (avertissements de longueur). Contrôle des docs `--strict` : 0 violation, par `check_docs_fast.py` (portage rapide hors dépôt, pas le script `Tools/check-docs.sh`).
- Restent les essais à la main des tâches 🧪.

## Points ouverts

Relevés par la relecture du 2026-12-24, laissés au choix de l'auteur, rien n'est modifié.

- **Réponse de `project.save`.** Elle répond `saved: true` quand un document autre qu'un écran n'a pas été écrit, asset supprimé et refusé compris, alors que la description de la commande annonce un échec. Piste de la relecture : construire l'erreur avec `GetModifiedDocumentTitles()` (`GameEditor.Remote.cs`), puis doc et spec.
- **Second enfant d'un parent à contenu unique** (`Window`, `Border`, `ScrollViewer`, `Expander`, `Button`, `CheckBox`, `RadioButton`, `GroupBox`) : coller, ajouter et dupliquer le permettent ; coller sans sélection ou avec `Window` sélectionnée enveloppe `Window` dans un `StackPanel`, que le chargeur refuse. D'après la relecture, non reproduit.
- **Défauts anciens ou mineurs non corrigés** (d'après la relecture, non reproduits) : hors sprite, la relecture d'un document (« Reload », rechargement à l'enregistrement d'un homonyme) ne suit pas toujours l'identifiant ; un asset ouvert hors catalogue puis ajouté sous le même chemin ne peut plus être enregistré ; glisser un élément dont `Margin`, `Width` ou `Height` est lié remplace le binding par un nombre.
- **ADR.** « Le chemin d'un document ouvert vient de son identifiant de catalogue » mériterait-elle une ADR ?
