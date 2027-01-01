# Tasks

Une tâche = un commit atomique et buildable, qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked.

**Builds** : `dotnet build CasaEngine.MonoGame.sln` (« jeu ») et `dotnet build CasaEngine.Editor.MonoGame.sln` (« éditeur »). **Tests** : ciblés, selon `AGENTS.md` §6.

**Première tâche : 1.1.** Ce changement ne dépend d'aucun autre et peut avancer en même temps que `replace-microsoft-fonts`. Vérifier d'abord que le numéro ADR-0601 est toujours libre.

## 1. Journal

- [x] ✅ 1.1 Protéger `FileLogger` : création, écriture et lignes simultanées. Tests rouges d'abord : dossier absent, fichier déjà pris, écriture après échec, deux fils d'exécution.
  - Dépend de : rien.
  - Fichiers : `CasaEngine/Core/Logging/FileLogger.cs`, tests dans `CasaEngine.Tests/Log/`.
  - Validation : tests ciblés `Log` et `Architecture.RuntimeWriteRuleTests` ; build jeu.
  - Commit : `fix(logging): never let the log file stop the game`
- [x] ✅ 1.2 Écrire le journal du launcher dans le dossier de l'utilisateur, avec `CASAENGINE_LOG_FILE` et le niveau « Info » sans outils de débogage. Tests rouges d'abord sur le choix du chemin : nom normal, nom absent, nom interdit par Windows, variable définie.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine.Launcher/Program.cs`, `ProjectSettingsHelper.cs`, `SaveGameFileStorage.cs` (règle du nom extraite), `Tools/publish-launcher.sh`, `RuntimeWriteRuleTests.cs`, ADR-0601 et son index, `docs/engine/application-and-game-loop.md`, `docs/engine/demos-and-samples.md`.
  - Validation : tests ciblés `Application`, `SaveGames`, `Architecture` ; `Tools/publish-launcher.sh` réussit ; launcher lancé une fois depuis un dossier en lecture seule.
  - Commit : `feat(launcher): write the log in the user's folder`

## 2. Démarrage

- [x] ✅ 2.1 Trouver `Game/project.json` à côté de l'exécutable et transmettre tous les arguments au jeu. Tests rouges d'abord sur la fonction pure : avec et sans dossier `Game`, avec et sans argument, dossier courant différent.
  - Dépend de : 1.2 (même fichier `Program.cs`).
  - Fichiers : `CasaEngine.Launcher/`, `docs/engine/launch-arguments.md`, `docs/architecture/application-and-game-loop.md`.
  - Validation : tests ciblés ; VideoSample copié dans `Game` à côté d'un launcher publié, puis ouvert sans argument ; lancement habituel d'un sample inchangé.
  - Commit : `feat(launcher): start the project placed beside the executable`
- [x] ✅ 2.2 Lire le nom et l'icône du jeu dans deux propriétés MSBuild du launcher. Contrôle rouge d'abord dans `Tools/publish-launcher.sh` : publier avec un nom qui contient une espace.
  - Dépend de : 2.1.
  - Fichiers : `CasaEngine.Launcher/CasaEngine.Launcher.csproj`, `Tools/publish-launcher.sh`.
  - Validation : la publication contient `Mon Jeu.exe` avec l'icône donnée, `CasaEngine.dll` garde son nom, le jeu démarre ; publication sans les propriétés inchangée.
  - Commit : `feat(launcher): let a publication set the name and the icon`

## 3. Chemins liés à une machine

- [x] ✅ 3.1 Avertir quand un écran désigne un XAML par un chemin absolu, et retirer la clé `ProjectFileOpened` d'`empty.json`. Tests rouges d'abord : avertissement émis ; aucun fichier de projet du dépôt ne contient de chemin absolu.
  - Dépend de : rien.
  - Fichiers : `UIScreenLoader.cs`, `Projects/EmptyProject/empty.json`, tests `UI`, ligne S01 de `docs/documentation-coverage.md`.
  - Validation : tests ciblés `UI` ; builds jeu et éditeur ; `python -I Tools/check_docs.py --strict`.
  - Commit : `fix(assets): report the paths that belong to one machine`

## 4. Essai de l'auteur (2 minutes)

- [x] ✅ 4.1 Donner à l'auteur un dossier prêt : double-clic sur `Mon Jeu.exe`, puis ouverture du dossier du journal.
  - Dépend de : 2.2.
  - Attendu : le jeu s'ouvre avec son nom et son icône ; aucun fichier n'apparaît à côté de l'exécutable.
  - Commit : `docs(launcher): record the author's check of a renamed game`
  - 2027-01-01 : essai joué par l'agent à la place de l'auteur, absent ; lancement sans argument, nom, icône et dossier du journal contrôlés (`essai-launcher-*`). Captures jugées et acceptées par l'auteur le 2027-01-01. Le double-clic à la souris n'a pas été fait : l'exécutable a été lancé sans argument. Le dossier d'essai a été supprimé ensuite.
