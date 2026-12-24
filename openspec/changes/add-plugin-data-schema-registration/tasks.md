# Tasks

Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Une tâche = un commit qui inclut ce fichier. Branche `xcasadio/plugin-data-schemas-plan`, plan approuvé le 2026-12-23.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés avec `--filter`, selon `AGENTS.md` §6.

## 1. Déclaration par le plugin

- [x] ✅ 1.1 Placer le registre dans `EngineRuntimeContext`, le montrer par `AssetContentManager`, et refuser un contexte donné après un enregistrement (D1). Validation : `TypedDataAssetTests` reste vert sans modification ; nouveaux tests pour deux contextes, une copie de contexte, un gestionnaire sans contexte et le refus. Les deux builds passent. Commit : `feat(assets): own typed data schemas in the runtime context`.
- [x] ✅ 1.2 Ajouter `PluginContext.TypedDataSchemas`, le suivi des schémas du plugin, leur retrait et l'annulation en cas d'échec (D2, D3), y compris pour un projet sans DLL et un projet créé.
  - Tests avec de vraies DLL compilées par `ScriptAssemblyCompiler` : déclaration puis chargement d'un document, plugin chargé deux fois, doublon, exception puis correction, schéma abandonné, schéma d'un hôte conservé, projet suivant sans DLL, avertissement de `Load(string)`.
  - `LaunchArgumentsTests` reste vert sans modification.
  - Documentation dans le même commit : ADR et son index, `docs/engine/asset-handles-and-bitmap-fonts.md`, `launch-arguments.md`, `application-and-game-loop.md`, `docs/architecture/assets.md`, lignes S01 et S09 du suivi de couverture. `bash Tools/check-docs.sh --strict` passe.
  - Les deux builds passent. Commit : `feat(plugins): let the gameplay plugin declare its data schemas`.
  - Fait le 2026-12-23 : ADR-0481 (numéro provisoire). Lignes S01 et S09 du suivi de couverture relues et restées exactes, donc non modifiées. `check-docs.sh` est trop lent ici : contrôle ciblé des liens, ancres et index des fichiers touchés.

## 2. Rechargement dans l'éditeur

- [x] ✅ 2.1 Chercher le schéma au moment de la lecture (D5), puis mesurer si l'ancienne DLL est libérée et appliquer D6 si besoin.
  - Tests dans la collection `ProjectEnvironmentCollection`, sur le modèle de `AssemblyManagerRegistrationTests` : document tenu puis relu avec la nouvelle classe, schéma retiré, ancienne DLL libérée après une lecture et après une écriture par `TypedDataAssetSerializer`.
  - Noter sous la tâche le résultat mesuré avant et après D6. Si la DLL reste retenue après D6 : ⚠️ et arrêt.
  - Les deux builds passent. Commit : `fix(assets): resolve typed data schemas when a document is read`.
  - Mesure du 2026-12-23 (.NET 9.0.23), ancienne DLL après un rechargement :

    | État | Document tenu relu | Sans document chargé | Avec un document chargé |
    |---|---|---|---|
    | Avant D5 | non | non mesuré | retenue |
    | D5 seul | oui | libérée | retenue |
    | D5 et D6 | oui | libérée | retenue, puis libérée à la première lecture faite au moins 1,5 s plus tard |

    Dans un programme isolé, avec les options par défaut (sans D6), elle reste retenue même après cette lecture. La cause restante est probablement un cache interne de `System.Text.Json` (`ReflectionEmitCachingMemberAccessor`), qui semble ne retirer ses vieilles entrées que lors d'un accès suivant.
  - Décision de l'auteur, le 2026-12-23 (« OK DLL ») : la libération différée est acceptée, au plus tard à la lecture suivante d'un document. Écrite dans la spec, D6 et l'ADR-0481. Vider ce cache tout de suite demanderait d'appeler du code interne de .NET par réflexion, ce qui est écarté.
  - Sans session de Play, cinq rechargements de suite avec une lecture à chaque fois laissent 0 ancienne version s'ils sont espacés d'au moins 1,5 s, et 1 au plus sans pause.
- [x] ✅ 2.2 Passer le contexte d'exécution au rechargement des scripts (D4) et montrer la déclaration, en commentaire, dans le plugin généré.
  - Tests : rechargement par le chargeur de l'éditeur avec le registre du projet, trois sessions de Play de suite avec un document chargé à chaque fois, tests existants du projet généré.
  - Documentation dans le même commit : `docs/editor/gameplay-csproj-scaffolding.md`, `docs/editor/scripting-and-coroutines-editor.md`, `docs/architecture/scripting-and-coroutines.md`, ligne S07 du suivi de couverture.
  - Les deux builds passent. Commit : `feat(editor): give the project schemas to a reloaded plugin`.
  - Fait le 2026-12-23. Ligne S07 du suivi de couverture relue et restée exacte, donc non modifiée.

## 3. Exemple

- [ ] 🧪 3.1 Ajouter à RPGDemo les réglages du joueur en données typées (D7).
  - Tests : le fichier du projet se charge avec le schéma déclaré par le vrai plugin, et ses valeurs sont 120 et 1 seconde ; les tests `CasaEngine.Tests/RPGDemo` restent verts ; le délai d'attaque finit au même temps écoulé avec des pas de 1/30, 1/60 et 1/144 de seconde, à un pas près.
  - Lancer RPGDemo une fois avec le launcher, puis dans l'éditeur : Play deux fois, modification d'un script, Play de nouveau. Noter le résultat.
  - Documentation dans le même commit : renvoi vers l'exemple dans `asset-handles-and-bitmap-fonts.md`, ligne S33 du suivi de couverture.
  - Essai du 2026-12-23, sur une copie temporaire du projet qui démarre sur `DefaultWorld.world` : le launcher a tourné 20 s, puis l'éditeur a fait Play deux fois, une modification de `Plugin.cs`, et Play de nouveau. `player_settings.typeddata` est chargé à chaque fois, sans erreur, et le plugin modifié est bien celui qui tourne ensuite.
  - Limite vue pendant cet essai : après un Play, chaque rechargement écrit l'avertissement « Script assembly context is still alive after unload ». Le même avertissement sort quand le script de RPGDemo n'utilise aucune donnée typée. L'éditeur de `main` (`e1f4dbe54`) se comporte de la même façon : voir « Workflow follow-up ».
  - Reste 🧪 tant que l'auteur n'a pas vu l'exemple. Commit : `feat(rpgdemo): read the player settings from typed data`.

## 4. Intégration

- [ ] ⏳ 4.1 Lancer les deux builds, la suite de tests par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), `bash Tools/check-docs.sh --strict` et `openspec validate --all`, puis une revue indépendante. Validation : sorties et verdict notés sous la tâche. Commit : `docs(openspec): record the plugin data schema validation`.
  - État au 2026-12-23, après la fusion de `origin/main` `a7607c40b` (`eefb0900a`) : les deux builds passent, 277 tests ciblés réussis, `openspec validate --all` passe (14 sur 14), liens des documents touchés contrôlés. `check-docs.sh` n'a pas été lancé.
  - Reste à faire : la suite complète par groupes, jamais commencée (verrou occupé, puis redémarrage du PC), et la revue indépendante, à faire par le coordinateur.

## Workflow follow-up

- Défaut antérieur à ce changement, cause non cherchée : après un Play, l'éditeur ne libère pas l'ancienne DLL de scripts au rechargement. Mesure du 2026-12-23 sur une copie de RPGDemo, un premier Play puis cinq cycles « modification de `Plugin.cs`, rechargement, Play » : 5 anciennes versions vivantes sur 5 avec l'éditeur de `main` (`e1f4dbe54`), et 5 sur 5 avec cette branche (modules du processus et objets vivants d'un dump mémoire). Aucune n'est libérée pendant l'essai. Traité à part, dans le worktree `ce-script-unload`.
- Recette de l'auteur sur RPGDemo.
- Passage de l'ADR à `Accepted`.
- Archive du changement après la fusion.
- Dans dbz-legends-decomp : appeler `BattleData.Register(context.TypedDataSchemas)` dans le plugin, sans passer par un script.
