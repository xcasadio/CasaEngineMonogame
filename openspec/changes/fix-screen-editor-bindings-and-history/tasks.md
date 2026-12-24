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
  - Échec avant correctif (2026-12-24) : 3 tests de `SpriteAssetInspectorPanelTests` rouges. Après : 2193/2193 sur `CasaEngine.Tests.Editor.`, `*AssetInspectorPanel*` et `*DocumentPanel*`, hors `Graphics`. Les neuf autres panneaux n'ont pas de test propre à ce défaut.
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

## Points ouverts

Aucun.
