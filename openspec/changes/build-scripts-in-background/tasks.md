Branche `feat/build-scripts-in-background`, depuis `fix/publishing-and-textbox-leftovers`, worktree séparé. **Plan approuvé par l'auteur le 2027-01-01** (réponses dans « Décisions de l'auteur »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord ; `CasaEngine.Editor.MonoGame.sln` compile ; tests `Scripting.` et `Plugins.` verts ; documents, index, couverture S07 et ce fichier dans le commit.

## 1. Services

- [x] ✅ 1.1 Borner l'attente des derniers messages (D6).
  Dépend de : rien ; ne change aucun choix de l'auteur.
  Fichiers : `EditorScriptBuildService.cs`, `EditorScriptBuildServiceTests.cs`, `docs/architecture/scripting-and-coroutines.md`.
  Validation : un faux compilateur sort en laissant un enfant qui garde la sortie ; les erreurs d'un build normal restent complètes ; tests `EditorServices.Publishing.` verts.
  Commit : `fix(scripting): stop waiting for the output of a build that has ended`
- [x] ✅ 1.2 Séparer préparation, compilation et chargement (D1, D4), sans changer l'éditeur.
  Dépend de : 1.1.
  Fichiers : `EditorScriptReloadCoordinator.cs`, `EditorPluginReloadCoordinator.cs`, nouvelle classe `BackgroundScriptBuild` dans `CasaEngine.EditorServices/Scripting/`, leurs tests.
  Validation : aucun réglage global lu en arrière-plan ; résultat rendu une fois ; abandon ; deux demandes de suite ; échec du compilateur.
  Commit : `refactor(scripting): split a script rebuild into prepare, build and load`

## 2. Éditeur

- [x] ✅ 2.1 Build Scripts et Play en arrière-plan, sans plugin (D2, D3, D5).
  Dépend de : 1.2.
  Fichiers : `GameEditor.cs`, barre de la vue du monde, `EditorRemoteViewCommands.cs`, tests de l'éditeur et de la commande distante, guides, ADR et son index.
  Validation : scénarios de la spec avec un faux compilateur lent ; `--play-smoke` réussi sur une copie de projet ; `play.start` répond une fois Play démarré.
  Commit : `feat(editor): build the scripts without freezing the editor`
- [x] ✅ 2.2 La même chose pour un projet à plugins (D3).
  Dépend de : 2.1.
  Fichiers : `GameEditor.Plugins.cs`, tests, `docs/editor/editor-plugins.md`.
  Validation : document de plugin modifié pendant la compilation, chargement refusé avec son nom ; module qui ne compile pas, plugins actuels gardés.
  Commit : `feat(editor): build the plugins without freezing the editor`

## 3. Fin

- [x] ✅ 3.1 Essai joué par l'agent et validation.
  Dépend de : 2.2.
  Fichiers : ce fichier, capture du guide.
  Validation : éditeur lancé avec `--remote` sur une copie d'un projet neuf : script modifié, Play, entité déplacée pendant la compilation ; captures pendant et après ; plus longue image notée avant et après ; erreur de code ; relecture indépendante ; `openspec validate --all` ; `check_docs.py --strict`. L'auteur reçoit les captures et décide.
  Commit : `docs(openspec): record the validation of the background script builds`
  Résultats (2027-01-01) : essai sur une copie d'un projet neuf à la compilation ralentie, captures `essai-scripts-1` à `6`. Pendant environ 81 s de compilation, aucune image de plus de 250 ms ; une image de 629 ms au chargement à la fin. « Avant » n'a pas été remesuré : la compilation tenait dans une seule image, donc une image aussi longue qu'elle. Entité déplacée pendant la compilation et prise par Play ; erreur de code journalisée sans Play ; demande retirée par `play.stop` ; éditeur fermé pendant une compilation puis rouvert, `dotnet` a fini seul et le Play suivant l'a attendu. Le changement de projet pendant une compilation n'est vérifié que par les tests. Relecture indépendante (Opus) : 6 défauts, corrigés par `fix(scripting): keep a waiting Play from looping, stalling or crashing the editor`, le sixième (délai de `play.start` dépassé) seulement documenté. 583 tests ciblés verts, les deux solutions compilent, `--play-smoke` réussi, `openspec validate --all` et `check_docs.py --strict` sans défaut.
  Rejeu du 2027-01-01 par `input.replay` sur des copies, captures `essai-scripts-7` à `10` : F5 depuis Arguments, Play cliqué pendant Build Scripts avec une source datée dans le futur (une seule recompilation), changement de projet pendant une compilation, accents des erreurs. Fermeture pendant une compilation : le `dotnet` lancé est arrêté.

## Décisions de l'auteur (2027-01-01)

- Play démarre seul à la fin de la compilation ; un second clic retire la demande.
- Le monde peut être modifié pendant la compilation ; Play le prend tel qu'il est à la fin.
- La première compilation d'un nouveau projet n'est pas traitée ici.
- D4 est gardé : une compilation abandonnée par une fermeture ou un changement de projet finit seule, son résultat n'est jamais chargé et elle ne gêne ni une compilation voisine ni la suivante. Tant que l'éditeur vit, la limite de 180 s reste. Limite connue : éditeur fermé, une compilation bloquée n'est plus surveillée.
- Suite du 2027-01-01 (demande du coordinateur) : la fermeture de l'éditeur arrête désormais le `dotnet` qu'il a lancé ; le changement de projet reste comme ci-dessus.

## Points ouverts

Aucun.
