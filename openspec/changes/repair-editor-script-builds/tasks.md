Branche `fix/repair-editor-script-builds`, depuis `main`, worktree séparé, en parallèle possible des autres changements. Plan approuvé par l'auteur le 2026-12-31 (« d'accord partout, lance le plan de correction des bugs »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord ; `CasaEngine.Editor.MonoGame.sln` compile ; tests `Scripting.` et `EditorServices.EditorGameplayProjectScaffolder` verts ; documents, index, couverture et ce fichier dans le commit.

## 1. Compiler

- [x] ✅ 1.1 Rendre un échec quand `dotnet` ne démarre pas (S07-D3, D1).
  Fichiers : `EditorScriptBuildService.cs`. Test rouge : `EditorScriptBuildServiceTests`, exécutable introuvable. Docs : `docs/editor/scripting-and-coroutines-editor.md`. Commit : `fix(scripting): report a compiler that cannot be started`.
- [x] ✅ 1.2 Supprimer les anciennes compilations et copies (S07-D4, D2).
  Fichiers : `EditorScriptReloadCoordinator.cs`, `EditorScriptAssemblyService.cs`. Test rouge : `EditorScriptReloadCoordinatorTests`, `EditorScriptAssemblyServiceTests` (dossier étranger, fichier verrouillé, autre processus). Docs : même page, `docs/architecture/scripting-and-coroutines.md`, ADR-0578 et index. Commit : `fix(scripting): remove the old script builds and shadow copies`.
- [x] ✅ 1.3 Voir un script ajouté, renommé ou supprimé (S07-D11, D3), plugins compris.
  Fichiers : `EditorScriptReloadCoordinator.cs`, `EditorPluginBuildService.cs`, `EditorPluginModuleLoader.cs`. Test rouge : `EditorScriptReloadCoordinatorTests`, et un cas de plugin. Docs : même page, `docs/editor/editor-plugins.md`. Commit : `fix(scripting): rebuild when a source file was removed`.

## 2. Nouveau projet

- [x] ✅ 2.1 Textes en anglais (S07-D9).
  Fichiers : `EditorGameplayProjectScaffolder.cs`. Test rouge : `EditorGameplayProjectScaffolderTests`, texte attendu. Docs : `docs/editor/gameplay-csproj-scaffolding.md`. Commit : `fix(scaffolding): write the build messages in English`.
- [x] ✅ 2.2 Chemin échappé (S07-D10, D4).
  Fichiers : le même. Test rouge : le même, dossiers avec `&`, `'` et accent. Docs : aucune. Commit : `fix(scaffolding): escape the engine path in the build file`.

## Corrections de la relecture

- [x] ✅ R1 M3 : un échec de démarrage de `dotnet` ouvre de nouveau la fenêtre dans un projet à plugins.
- [x] ✅ R2 M1, M2, mineur 7 : liste des sources dans `.casaeditor/script-build`, datée et gardée en mémoire ; `.gitignore`.
- [x] ✅ R3 Mineurs 6 et 9 : le filtre `bin`/`obj` porte sur le chemin dans le projet ; test d'une compilation ratée puis relancée.
- [x] ✅ R4 Mineurs 4 et 5 : un dossier dont la compilation tourne porte un marqueur et reste ; test et ADR exacts sur le dossier verrouillé.
- [x] ✅ R5 Mineur 1 : sans ligne d'erreur, le message reprend ce que `dotnet` a écrit.
- [x] ✅ R6 Mineurs 2 et 3 : caractères MSBuild dans le chemin du moteur (`%`, `$`, `@`) et dans celui du projet (`%`, `;`). `%` suivi de deux chiffres hexadécimaux reste impossible pour MSBuild, même par un `dotnet build` seul : le projet est refusé avec un message ; pour le dossier de l'éditeur, limite documentée.
- [x] ✅ R7 Mineur 8 : couverture de S07 à jour.

## 3. Fin

- [x] ✅ 3.1 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the script builds`.
  Fait : relecture indépendante (corrections ci-dessous) ; intégration des deux lots (`integration/documents-scripts`, `2f958a377`) le 2026-12-31 : les deux solutions et le build sans outils réussis ; suite complète par groupes 23147 réussis, 0 échec, 0 ignoré (`Diagnostics` vide, connu) ; `openspec validate --all` 91/91 ; `check_docs.py --strict` sans violation.
- [ ] ⏳ 3.2 🧪 Essai de l'auteur, dix minutes, sur un projet neuf : Play ; ajouter un script, Play ; le supprimer, Play ; compter les dossiers de `.casaeditor/script-build`.
  Au 2026-12-31, les gestes 8 et 9 (projet neuf, ajout puis suppression d'un script, Play) sont OK ; le comptage des dossiers de `.casaeditor/script-build` n'a pas été demandé à l'auteur, la tâche reste ouverte.

## Points ouverts

- S07-D2, compiler les scripts sans figer l'éditeur : accepté par l'auteur le 2026-12-31, mais plus tard et dans un changement à part. Reste ouvert ; aucune tâche ici.
