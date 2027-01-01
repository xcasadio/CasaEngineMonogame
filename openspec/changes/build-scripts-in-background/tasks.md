Branche `feat/build-scripts-in-background`, depuis `main`, worktree séparé. Plan approuvé par l'auteur le 2027-01-01.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord ; `CasaEngine.Editor.MonoGame.sln` compile ; tests `Scripting.` et `Plugins.` verts ; documents, index, couverture S07 et ce fichier dans le commit.

## 1. Services

- [ ] ⏳ 1.1 Borner l'attente des derniers messages (D6).
  Dépend de : rien ; ne change aucun choix de l'auteur.
  Fichiers : `EditorScriptBuildService.cs`, `EditorScriptBuildServiceTests.cs`, `docs/architecture/scripting-and-coroutines.md`.
  Validation : un faux compilateur sort en laissant un enfant qui garde la sortie ; les erreurs d'un build normal restent complètes ; tests `EditorServices.Publishing.` verts.
  Commit : `fix(scripting): stop waiting for the output of a build that has ended`
- [ ] ⏳ 1.2 Séparer préparation, compilation et chargement (D1, D4), sans changer l'éditeur.
  Dépend de : 1.1.
  Fichiers : `EditorScriptReloadCoordinator.cs`, `EditorPluginReloadCoordinator.cs`, nouvelle classe `BackgroundScriptBuild` dans `CasaEngine.EditorServices/Scripting/`, leurs tests.
  Validation : aucun réglage global lu en arrière-plan ; résultat rendu une fois ; abandon ; deux demandes de suite ; échec du compilateur.
  Commit : `refactor(scripting): split a script rebuild into prepare, build and load`

## 2. Éditeur

- [ ] ⏳ 2.1 Build Scripts et Play en arrière-plan, sans plugin (D2, D3, D5).
  Dépend de : 1.2.
  Fichiers : `GameEditor.cs`, barre de la vue du monde, `EditorRemoteViewCommands.cs`, tests de l'éditeur et de la commande distante, guides, ADR et son index.
  Validation : scénarios de la spec avec un faux compilateur lent ; `--play-smoke` réussi sur une copie de projet ; `play.start` répond une fois Play démarré.
  Commit : `feat(editor): build the scripts without freezing the editor`
- [ ] ⏳ 2.2 La même chose pour un projet à plugins (D3).
  Dépend de : 2.1.
  Fichiers : `GameEditor.Plugins.cs`, tests, `docs/editor/editor-plugins.md`.
  Validation : document de plugin modifié pendant la compilation, chargement refusé avec son nom ; module qui ne compile pas, plugins actuels gardés.
  Commit : `feat(editor): build the plugins without freezing the editor`

## 3. Fin

- [ ] ⏳ 3.1 Essai joué par l'agent et validation.
  Dépend de : 2.2.
  Fichiers : ce fichier, capture du guide.
  Validation : éditeur lancé avec `--remote` sur une copie d'un projet neuf : script modifié, Play, entité déplacée pendant la compilation ; captures pendant et après ; plus longue image notée avant et après ; erreur de code ; relecture indépendante ; `openspec validate --all` ; `check_docs.py --strict`. L'auteur reçoit les captures et décide.
  Commit : `docs(openspec): record the validation of the background script builds`

## Points ouverts

- **Q1.** Play démarre-t-il seul après la compilation ? Conseil : oui, comme aujourd'hui, et un second clic retire la demande. **Réponse de l'auteur du 2027-01-01 : oui.**
- **Q2.** Peut-on modifier le monde pendant la compilation ? Conseil : oui, Play prend le monde tel qu'il est à la fin. **Réponse du 2027-01-01 : oui.**
- **Q3.** La première compilation d'un nouveau projet fige aussi la fenêtre de création. L'ajouter ici ? Conseil : non, elle n'arrive qu'une fois par projet ; à faire plus tard si elle gêne. **Réponse du 2027-01-01 : non.**
