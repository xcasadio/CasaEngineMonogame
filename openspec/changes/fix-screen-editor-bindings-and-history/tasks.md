# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked.

Contenu approuvé par l'auteur le 2026-12-23. Branche `xcasadio/screen-editor-bindings`, partie de `fix/editor-data-loss` (`d18aec37e`).

Validation commune : `dotnet build CasaEngine.Editor.MonoGame.sln`, tests ciblés par classe, chaque test nouveau lancé une fois avant le correctif et son échec noté sous la tâche.

- [x] ✅ 1. Bindings. Commit : `fix(screen-editor): clear and restore property bindings`.
  - Fichiers : `UIScreenPropertyValue.cs`, `UIScreenNode.cs`, `SetPropertyCommand.cs`, `ApplyConstraintCommand.cs` (même défaut : annuler une contrainte perdait une taille liée), `UIScreenInspectorPanel.cs`.
  - Échec avant correctif (2026-12-23) : 5 tests de `UIScreenBindingPropertyTests` et `ABoundProperty_…` de `UIScreenInspectorPanelInspectorTests` rouges ; `Undo_OfAConstraint_…` rouge avec l'ancien `ApplyConstraintCommand` seul. `ADataBindingMarkup_StaysText` est un garde-fou. Après : 170/170 sur `ScreenEditor.` et les deux classes d'inspecteur, `UIScreenBindingPropertyTests` 7/7.
- [ ] ⏳ 2. Historique d'un écran rechargé. Commit : `fix(screen-editor): forget the history of a reloaded screen`.
- [ ] ⏳ 3. Commentaires à l'enveloppe de la racine. Commit : `fix(screen-editor): keep xaml comments when the root is wrapped`.

## Points ouverts

Aucun.
