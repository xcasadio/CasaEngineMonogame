# Plan agent IA — Fond opaque des boîtes de message

Note de plan d'un correctif court, demandé par l'auteur le 2026-12-01 après sa recette de l'éditeur. La base de la
branche (`main` = `32760651`) a été choisie par l'auteur le 2026-12-01.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Les boîtes de message de l'éditeur (`EditorMessageBoxes` : messages « OK », questions « Yes / No », question
« Save / Don't Save / Cancel » de la sortie, de la fermeture d'un écran et de l'ouverture d'un monde) ont un fond
transparent : la vue 3D se voit au travers. Elles doivent avoir un fond plein et opaque.

## État vérifié du dépôt (2026-12-01)

- Toutes les boîtes de l'éditeur passent par `EditorMessageBoxes` (`CasaEngine.Editor/Controls/EditorMessageBoxes.cs`),
  qui appelle `MGMessageBox.Show` (MGUI, `MGUI.Core/UI/MGMessageBox.cs`). La question « Quit » vient de
  `GameEditor.cs` (`AskSave("Quit", ...)`).
- `MGMessageBox` pose son contenu dans un `MGOverlay` (`MGOverlayHost.AddOverlay`) sans lui donner de fond.
- `MGOverlay` n'a pas de fond par défaut : le thème `Dark` de l'éditeur ne définit pas de fond pour l'élément
  `Overlay` (`MGUI.Core/UI/Themes/BuiltInThemes.xaml`), et le sample MGUI `Overlays.xaml` le note. Seul le voile de
  l'hôte (`MGOverlayHost.DefaultOverlayBackground`, noir × 0.35) est dessiné sous la boîte.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Le correctif est dans MGUI : `MGMessageBox` remplit son overlay avec le fond de fenêtre du thème (`MGTheme.GetBackgroundBrush(MGElementType.Window)`), opaque dans les thèmes intégrés. Les autres overlays MGUI gardent leur comportement. |
| D2 | Branche `chantier/message-box-background` dans MGUI (depuis `develop` = `2fca26fe`) et dans le moteur (depuis `main` = `32760651`), dans des worktrees séparés pour ne pas toucher l'extraction partagée. Rien n'est poussé ni fusionné. |

## Règles d'exécution pour l'agent

Celles de `ai-agent/plan-template.md` : une tâche à la fois, un commit par tâche, `git add` fichier par fichier, ne
jamais pousser.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj`.
- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- Recette de l'auteur : quitter l'éditeur avec un document modifié ; la boîte « Quit » a un fond plein, la vue 3D ne
  se voit plus au travers. Même chose pour un message « OK » et une question « Yes / No ».

---

### 🧪 T1 — Fond opaque de `MGMessageBox` et pointeur MGUI

- Objectif : D1, puis mise à jour du pointeur MGUI du moteur.
- Fichiers : `MGUI/MGUI.Core/UI/MGMessageBox.cs`, `MGUI/MGUI.Tests/MessageBox/MGMessageBoxTests.cs` (commit MGUI) ;
  `MGUI` (pointeur), ce plan, `ai-agent/README.md` (commit moteur).
- Validation (2026-12-01) : nouveau test `TheBox_IsFilledWithTheThemeWindowBackground_SoTheDesktopDoesNotShowThrough`
  (thème par défaut et thème `Dark`), en échec sans le correctif (2/2) ; `MGUI.Tests` 5305/5305 ;
  `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` sans erreur ; `CasaEngine.Tests` 9493/9493.
  Commit MGUI `466b7c7a`. Reste 🧪 : recette de l'auteur dans l'éditeur (voir « Validation globale »).
- Commits : `fix(message-box): fill the box with the theme window background` (MGUI),
  `fix(editor): opaque background for the message boxes` (moteur).
