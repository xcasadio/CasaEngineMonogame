# Plan agent IA — Effet de projet gardé en source `.fx`, compilé dans un cache dérivé

Plan écrit le 2026-12-09 pour un jeu qui fournit son propre effet plein écran (ADR-0288) et veut garder dans son projet le texte source `.fx` de l'effet, modifiable à la main, au lieu d'un `.mgfxc` compilé. Demande de l'auteur du 2026-12-09 : « le garder sous forme textuelle pour pouvoir le modifier plus facilement (et mettre la bonne extension) ». Choix de l'auteur, même jour, entre trois approches (compilation au chargement, deux fichiers côte à côte, source + cache) : **source + cache**, « comme Unity ou Unreal ». Les décisions D1 → D8 ci-dessous sont celles de l'agent dans ce cadre ; elles attendent l'approbation de l'auteur. **Approbation** : l'auteur a approuvé le plan le 2026-12-09 (« lance les taches en mode auto de ce plan dans une autre session ») ; O1 et O2 sont pris comme proposés.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un projet peut cataloguer un effet par son texte source `.fx`. L'outillage (éditeur, ou tout outil qui écrit un projet) compile ce texte avec `CasaEngine.Shaders.ShaderCompiler` dans un fichier dérivé, rangé dans un cache du projet et marqué de l'empreinte de ses sources. Le runtime charge ce fichier dérivé pour l'asset `.fx`, sans jamais compiler, et refuse un fichier absent ou périmé avec un message qui dit quoi faire. L'éditeur compile les effets périmés à l'ouverture du projet, recompile à chaque enregistrement d'un `.fx` ou d'un `.fxh` du projet, et remplace l'effet partagé dans le jeu en cours, pour que la prochaine acquisition prenne le nouveau.

Les `.mgfxc` catalogués aujourd'hui restent chargés comme avant.

Hors périmètre : voir la section en fin de plan.

## État vérifié du dépôt (2026-12-09, `main` = `80f5b44c`)

- Chargeur : `EffectLoader` n'accepte que `.mgfxc` (`CasaEngine/Framework/Assets/Loaders/EffectLoader.cs:7`) et construit `new Effect(device, octets)` avec tout le fichier (`:9-15`). Il est enregistré pour `typeof(Effect)` (`AssetLoaderRegistry.cs:34`). `AssetContentManager.LoadNew` choisit le chargeur par type, résout le chemin par `ResolveAssetPath(assetInfo.FileName)` et passe le chemin complet au chargeur (`AssetContentManager.cs:215-243`). L'extension ne sert qu'à `IsFileSupported` (`:50-53`).
- Racine du projet : `RuntimeContext.ProjectPath`, sinon `EngineEnvironment.ProjectPath` (`AssetContentManager.cs:294-306`, `ProjectRoot` privé). `CasaEngine.Launcher` la fixe au dossier du fichier projet (`CasaEngine.Launcher/Program.cs:11-25`).
- Catalogue : une entrée a `id`, `name`, `file_name`, `asset_type` (`AssetCatalog.cs:119-167`). Le type est déduit de l'extension en minuscules (`AssetInfo.cs:98-106`), donc `"fx"` pour un `.fx`.
- Remplacement : `AssetContentManager.Replace<T>(id, asset)` (`AssetContentManager.cs:124-140`, ADR-0037) remplace l'instance partagée. Les poignées existantes gardent l'ancienne instance, qui n'est pas libérée ; les acquisitions suivantes reçoivent la nouvelle. Aucun appelant dans `CasaEngine/`.
- Compilateur : `ShaderCompiler.Compile(source, defines, platform)` lance `dotnet mgfxc\mgfxc.dll` et renvoie `ByteCode`, `Logs` et `Dependencies`, lues sur les lignes `Dependency:` de la sortie (`CasaEngine.Shaders/ShaderCompiler.cs:19-53`). `CasaEngine.Shaders` cible `$(BaseTargetFramework)` et ne référence pas `CasaEngine` (`CasaEngine.Shaders.csproj`). Le runtime ne référence pas `CasaEngine.Shaders` (`CasaEngine/CasaEngine.csproj`). L'éditeur et les tests référencent les deux.
- Rechargement à chaud : `EditorShaderSourceHotReloadService` ne surveille que `CasaEngine/Content/Shaders` et les shaders intégrés (`CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs:37-67`, `:259`). Aucun service ne compile ni ne surveille un `.fx` d'un projet. Le navigateur de contenu classe déjà `.fx` comme shader (`CasaEngine.Editor/ContentBrowser/Models/ContentItem.cs:232`).
- Dossiers par projet : `.casaeditor/` contient l'état de l'éditeur (`GameEditor.cs:129`, `EditorScriptReloadCoordinator.cs:127`). Le runtime ne doit pas dépendre de données propres à l'éditeur (`AGENTS.md` §9.9). Aucun cache dérivé n'existe pour le runtime.
- ADR-0288, conséquences : « Compiling the game's `.fx` into `.mgfxc` is the game's concern; the engine only loads the asset. » (`docs/decisions/0288-a-game-effect-runs-as-a-full-screen-pass-with-a-history.md:55`). L'ADR nouvelle de ce plan la complète sans la réécrire.
- Doc : `docs/engine/screen-feedback-pass.md` ; `docs/engine/material-hot-reload-flow.md` décrit le rechargement des shaders intégrés.
- Arbre de travail : `main` propre, sauf deux dossiers `.casaeditor/` non suivis de l'auteur (`Projects/PixelUiSample`, `Projects/SpriteCutsceneSample`), jamais indexés. Le dernier ADR est 0296. Ce plan prend ADR-0297.

## Décisions (proposées par l'agent, à approuver)

| Réf | Décision |
|---|---|
| D1 | Un asset `Effect` peut être catalogué par son source `.fx` (`asset_type` `"fx"`). `EffectLoader` accepte `.mgfxc` (inchangé) et `.fx`. Pour un `.fx`, il ne lit jamais le texte comme du code compilé : il charge le fichier dérivé du cache. Changement additif ; rien de public n'est renommé ni retiré. |
| D2 | Emplacement du cache : `<racine du projet>/.cache/effects/<chemin relatif du .fx>.cfx`, par exemple `.cache/effects/fx/swirl.fx.cfx`. Le dossier `.cache/` est dérivé : on peut le supprimer, l'outillage le refait. Il est distinct de `.casaeditor/`, que le runtime ne lit pas (§9.9). |
| D3 | Format du fichier dérivé `.cfx`, en petit-boutiste : magie `CFX1` (4 octets ASCII), version `uint16` = 1, profil `uint16` (valeur de `TargetPlatform` utilisée), nombre `n` de sources (`uint16`), puis `n` fois : chemin relatif à la racine du projet (`uint16` longueur, UTF-8, `/` comme séparateur) et SHA-256 du fichier (32 octets). La première source est le `.fx` lui-même ; les suivantes sont ses dépendances (`ShaderCompiled.Dependencies`) qui tombent sous la racine du projet. Vient ensuite la longueur `int32` du code compilé, puis le code compilé tel que `mgfxc` le produit. |
| D4 | Contrôle au chargement : le runtime lit l'en-tête, recalcule le SHA-256 de chaque source listée et compare. Fichier dérivé absent, en-tête invalide, source manquante ou empreinte différente : `InvalidOperationException` qui nomme le `.fx`, le fichier dérivé et la cause, et dit d'ouvrir le projet dans l'éditeur ou de relancer l'outil qui l'a écrit. Le runtime ne compile jamais (pas de dépendance vers `CasaEngine.Shaders` ni `mgfxc`). Le profil est celui du runtime de bureau, `DesktopGL` : un fichier d'un autre profil est refusé de la même façon. |
| D5 | Écriture : `CasaEngine.Shaders` gagne `ProjectEffectCache` (statique, public) : `GetCachePath(projectRoot, sourceRelativePath)`, `Compile(projectRoot, sourceRelativePath, TargetPlatform)`, qui compile, écrit le `.cfx` (D3) par un fichier temporaire puis un renommage, et renvoie le résultat avec les journaux, et `IsUpToDate(projectRoot, sourceRelativePath)`. Le runtime a son propre lecteur (`CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs`, interne), car `CasaEngine.Shaders` ne référence pas le runtime et le runtime ne doit pas référencer le compilateur. Le format tient dans D3 et l'ADR ; un test aller-retour (écrit par `ProjectEffectCache`, lu par le lecteur du runtime) garde les deux d'accord. |
| D6 | Éditeur : `EditorProjectEffectService` (nouveau, `CasaEngine.Editor/Runtime/`). À l'ouverture du projet, il compile chaque `.fx` catalogué dont le cache est absent ou périmé. Il surveille les `.fx` et `.fxh` de la racine du projet (hors `.cache/`, `.casaeditor/`, `bin/`, `obj/`) et recompile les effets catalogués touchés, directement ou par une dépendance listée dans leur `.cfx`. Après une compilation réussie, il remplace l'instance partagée dans le jeu de l'éditeur par `AssetContentManager.Replace<Effect>` sur le fil du jeu, pour que la prochaine `Acquire` reçoive le nouvel effet. Une poignée déjà tenue garde l'ancien effet (ADR-0037), ce qui est écrit comme limite. En cas d'échec, l'erreur va dans les diagnostics de l'éditeur, avec fichier et ligne quand `mgfxc` les donne, comme pour les shaders intégrés. |
| D6b | **Règle unique après un échec de compilation dans l'éditeur.** Le service garde, pour chaque effet `.fx` catalogué, une poignée (`AssetHandle<Effect>`) sur la dernière instance bonne, dans le `AssetContentManager` du jeu qui sert à l'édition et au Play. Cette poignée est prise après le premier chargement réussi, et remplacée après chaque `Replace` réussi. Tant qu'elle est tenue, `CollectUnreferenced` ne libère pas l'instance (`AssetContentManager.cs:149-191`), et `Acquire` la rend depuis le cache mémoire sans relire le fichier (`:67-83`). Un échec de compilation, suivi d'un changement de monde puis d'une `Acquire`, donne donc encore le dernier effet bon. Le `.cfx` sur le disque est périmé, et seul un chargement depuis le disque, hors éditeur ou dans un autre gestionnaire, refuse avec le message de D4. Limite : si aucune instance bonne n'existe (projet ouvert avec un `.fx` qui ne compile pas), l'`Acquire` lève l'exception de D4. Si le Play utilise un autre `AssetContentManager` que celui de l'édition, la poignée est prise dans chacun des deux (à établir à la lecture de `GameEditor.cs`, point O3). |
| D7 | Les projets d'exemple du moteur ajoutent `.cache/` à leur `.gitignore` s'ils en ont un ; sinon une ligne `.cache/` au `.gitignore` racine du moteur. |
| D8 | ADR-0297 enregistre D1 à D7. ADR-0288 reçoit une ligne « See also: ADR-0297 » si son format le permet, sans réécrire sa décision. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/project-effect-source`**, créée depuis `main` (`80f5b44c`) dans un worktree `D:/development/repo/CasaEngineMonogame-effect-source`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** de modification préexistante : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. Aucun document ni commit ne nomme un jeu ou un projet qui utilise le moteur.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (le chargement d'un asset n'en est pas un, mais pas de journal par image) ; le runtime ne dépend pas de l'éditeur ni du compilateur.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux.
- Fixture unique : le projet d'exemple `Projects/SourceEffectSample/` (créé en T1.0), dont le catalogue `AssetInfos.json` a une entrée `"fx"` (`Effects/Ripple.fx`, un effet plein écran court écrit pour le sample) et un `Effects/Ripple.fxh` inclus.
- Smoke éditeur sur `Projects/SourceEffectSample/SourceEffectSample.json`. À l'ouverture, `.cache/effects/Effects/Ripple.fx.cfx` apparaît, avec un message par effet dans les diagnostics. Une modification de `Ripple.fx`, puis de `Ripple.fxh`, réécrit le `.cfx`, ce qu'on voit à son horodatage et au message. Une erreur de syntaxe s'affiche dans les diagnostics avec la ligne. L'ancien `.cfx` n'est pas réécrit, et la poignée de D6b garde le dernier effet bon. Ce cas est prouvé par le test de T3.1, car un sample sans DLL de jeu n'affiche pas l'effet.
- Preuve runtime, au lieu d'un lancement par `CasaEngine.Launcher`, qui ne peut pas acquérir l'effet sans DLL de jeu : le test d'intégration GPU de T2.1. Il copie `Projects/SourceEffectSample/` dans un dossier temporaire, compile par `ProjectEffectCache`, puis `Acquire<Effect>` par l'id du catalogue réussit et l'effet déclare ses paramètres. Après une modification du `.fx`, `CollectUnreferenced` puis `Acquire` lève l'exception de D4 avec le message attendu.
- `python -I Tools/check_docs.py --strict` passe.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0297

- Objectif : ce plan mis sur la branche et indexé ; D1 à D7 (avec D6b) enregistrés (`Proposed` jusqu'à la fusion), index de `docs/decisions/README.md`, ligne « See also » dans ADR-0288.
- Fichiers : `docs/tasks/project-effect-source-tasks.md` (ce plan, copié dans le worktree depuis le `main` local où il a été écrit, puis retiré du `main` local non suivi), `docs/tasks/README.md` (une ligne au tableau), `docs/decisions/0297-a-project-effect-is-catalogued-as-its-source-and-loaded-from-a-derived-cache.md`, `docs/decisions/README.md`, `docs/decisions/0288-…md` (une ligne).
- Validation : `bash Tools/check-docs.sh --strict` dans le worktree, sans `NOT-INDEXED` ; `git show HEAD --stat` montre le plan et `docs/tasks/README.md`.
- Commit : `docs(adr): a project effect is catalogued as its source and loaded from a derived cache`
- Note de validation (2026-12-09) : plan copié dans le worktree et indexé dans `docs/tasks/README.md` ; ADR-0297 `Proposed`, indexée ; ligne « See also » ajoutée à ADR-0288. `bash Tools/check-docs.sh --strict` : 0 violation, aucun `NOT-INDEXED`.

## Phase 1 — Format et écriture

### ✅ T1.0 — Projet d'exemple `Projects/SourceEffectSample/`

- Objectif : la fixture de toutes les validations (règle du sample d'`AGENTS.md` §6).
- Fichiers : `Projects/SourceEffectSample/SourceEffectSample.json` (fichier projet sur le modèle de `Projects/BufferedResolutionSample/BufferedResolutionSample.json`), `AssetInfos.json` (le monde et l'entrée `"fx"` de `Effects/Ripple.fx`), un monde vide sur le modèle d'un sample existant, `Effects/Ripple.fx` et `Effects/Ripple.fxh` (un effet plein écran qui déclare `SceneTexture`, `ViewSize` et un paramètre propre, compilable en `DesktopGL`), `README.md` (but, ouverture dans l'éditeur, ce qu'on observe, limite : pas de DLL de jeu, donc l'effet ne s'affiche pas en Play).
- Validation : l'éditeur ouvre le projet sans erreur, avant T3.1 (le `.fx` est seulement listé) ; `ShaderCompiler.Compile` sur `Ripple.fx` réussit (appel ponctuel dans le test de T1.1).
- Commit : `feat(samples): add a project whose effect is catalogued as .fx source`
- Note de validation (2026-12-09) : `mgfxc` (profil OpenGL) compile `Effects/Ripple.fx` et liste `Effects/Ripple.fxh` en `Dependency:`. L'éditeur, lancé par ses options d'automatisation (`--project Projects/SourceEffectSample/SourceEffectSample.json --capture-delay 2 --automation-timeout 60 --diagnostics-out <hors dépôt> --screenshot-out <hors dépôt>`), ouvre le projet avec le code de sortie 0, sans erreur ni avertissement ; le navigateur de contenu liste le projet. Écart : le monde a une entité caméra 2D (copiée de `Projects/VideoSample/VideoWorld.world`), car l'automatisation sélectionne la première entité et un monde vide la fait échouer. Le `.casaeditor/` créé par le lancement a été supprimé. Pas de build : aucun code touché.

### ✅ T1.1 — `ProjectEffectCache` dans `CasaEngine.Shaders`

- Objectif : D2, D3 et D5 côté écriture.
- Fichiers : `CasaEngine.Shaders/ProjectEffectCache.cs` (nouveau), `CasaEngine.Shaders/ProjectEffectCompileResult.cs` (nouveau si un type de retour est nécessaire), `CasaEngine.Tests/Shaders/ProjectEffectCacheTests.cs` (nouveau ; dossier à confirmer par `fd` dans `CasaEngine.Tests`).
- Étapes :
  1. chemin du cache (D2), séparateurs normalisés en `/` dans l'en-tête ;
  2. `Compile` : compilation par `ShaderCompiler.Compile`, échec renvoyé avec les journaux sans toucher au `.cfx` existant ; succès écrit par un fichier temporaire du même dossier puis un remplacement ; dépendances hors de la racine du projet ignorées et notées dans le résultat ;
  3. `IsUpToDate` : en-tête valide, même profil, toutes les empreintes égales ;
  4. tests : chemin, aller-retour de l'en-tête, périmé après une modification du `.fx`, périmé après une modification d'un `.fxh` inclus, échec de compilation qui laisse l'ancien fichier. Une compilation réelle par `mgfxc` est incluse si l'environnement des tests la permet déjà (voir comment les tests actuels de `CasaEngine.Shaders` le font) ; sinon les tests d'en-tête utilisent des octets factices, et la compilation réelle passe en smoke.
- Validation : build des deux solutions ; tests.
- Commit : `feat(shaders): compile a project effect into a derived cache file`
- Note de validation (2026-12-09) : `dotnet build` des deux solutions, 0 erreur, aucun avertissement dans les nouveaux fichiers ; `dotnet test` : 11027 réussis, 0 échec. Les tests sont dans `CasaEngine.Tests/Rendering/ProjectEffectCacheTests.cs` (pas de dossier `Shaders` dans les tests : les tests du compilateur existants sont dans `Rendering/`). Ils compilent réellement par `mgfxc` une copie de `Projects/SourceEffectSample` : chemin, aller-retour de l'en-tête, à jour après compilation, périmé après une modification du `.fx` ou du `.fxh`, après la suppression d'une source listée ou pour un autre profil, échec avec la ligne qui laisse l'ancien fichier, source absente. API ajoutée au-delà de D5 : `NormalizeRelativePath` et `ReadSources` (sources listées dans un `.cfx`, pour T3.1) ; `IsUpToDate` prend le profil en troisième paramètre facultatif, `DesktopGL` par défaut. Le `.fx` est haché avant la compilation, les dépendances après.

## Phase 2 — Runtime

### ✅ T2.1 — `EffectLoader` charge un `.fx` depuis le cache

- Objectif : D1 et D4.
- Fichiers : `CasaEngine/Framework/Assets/Loaders/EffectLoader.cs`, `CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs` (nouveau, interne), `CasaEngine/Framework/Assets/AssetContentManager.cs` seulement si le chargeur a besoin de la racine du projet (accesseur public en lecture seule, additif), `CasaEngine.Tests/…` (tests du chargeur et test aller-retour avec `ProjectEffectCache`).
- Étapes :
  1. `.fx` ajouté à `_extensionSupported` ;
  2. pour un `.fx`, calcul du chemin dérivé (D2), lecture et contrôle (D3, D4), puis `new Effect(device, code)` ;
  3. messages d'erreur de D4 ; `.mgfxc` inchangé ;
  4. tests : absent, périmé, profil différent, en-tête tronqué donnent une exception avec le message attendu ; aller-retour avec `ProjectEffectCache` ; test d'intégration GPU sur la fixture `Projects/SourceEffectSample/`, décrit dans la validation globale, sur le modèle des tests `*GpuTests` existants (`CasaEngine.Tests/Assets/TextureAssetMipmapsGpuTests.cs`).
- Validation : build des deux solutions ; tests.
- Commit : `feat(assets): load an effect catalogued as .fx from its derived cache`
- Note de validation (2026-12-09) : `dotnet build` des deux solutions, 0 erreur, aucun avertissement dans les fichiers touchés. Tests ciblés (`EffectSourceLoaderTests`, `EffectSourceLoaderGpuTests`, `ProjectEffectCacheTests`) : 24 réussis. Suite complète : trois tests de mesure d'allocation sans rapport avec ce code (`WalkMeshStep_DoesNotAllocate`, `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, `Submit_AllocatesNothing`) ont échoué une fois sous la charge de la machine, puis réussi relancés seuls ; ils réussissaient dans la suite complète de T1.1. `AssetContentManager` gagne l'accesseur public en lecture seule `ProjectRootPath`. Le test GPU acquiert l'effet par l'id du catalogue `AssetInfos.json` de la copie du sample, vérifie `SceneTexture`, `ViewSize`, `RippleStrength` et la technique, puis, le `.fx` modifié, `CollectUnreferenced` et `Acquire` lèvent l'exception de D4. Limite constatée : le profil OpenGL de `mgfxc` ne garde pas la valeur initiale d'un paramètre (`RippleStrength = 2.0f` se lit 0).

## Phase 3 — Éditeur

### ✅ T3.1 — `EditorProjectEffectService`

- Objectif : D6.
- Fichiers : `CasaEngine.Editor/Runtime/EditorProjectEffectService.cs` (nouveau), le point d'ouverture du projet et la boucle où `EditorShaderSourceHotReloadService` est déjà appelé (`GameEditor.cs`, à confirmer à la lecture), tests si la logique de choix des effets à recompiler peut être isolée et testée sans fenêtre.
- Étapes :
  1. à l'ouverture et au changement de projet : effets catalogués `.fx` ; compilation de ceux dont `IsUpToDate` est faux, avec un message par effet dans les diagnostics ;
  2. surveillance des `.fx` et `.fxh` sous la racine, avec les exclusions de D6 ; regroupement des événements comme le fait le service des shaders intégrés ; recompilation hors du fil de l'interface ;
  3. succès : `Replace<Effect>` sur le fil du jeu, puis la poignée de D6b passe à la nouvelle instance et l'ancienne est rendue ; échec : diagnostics, ancien `.cfx` non réécrit, poignée inchangée ;
  4. arrêt propre à la fermeture du projet : watcher libéré, poignées rendues ;
  5. test GPU sur la fixture : compilation bonne, puis `.fx` cassé et recompilation en échec, puis `CollectUnreferenced`, puis `Acquire`. Le résultat attendu est la même instance que la dernière bonne. Ensuite, la poignée rendue, puis `CollectUnreferenced` et `Acquire`, lèvent l'exception de D4. La logique du service est appelée sans fenêtre, sinon la partie testable est extraite dans une classe interne.
- Validation : build ; tests, dont le test de l'étape 5 ; smoke éditeur de la validation globale.
- Commit : `feat(editor): compile and hot-reload the project's source effects`
- Note de validation (2026-12-09) : O3 répondu (voir « Points ouverts »). La logique sans fenêtre est dans `CasaEngine.Editor/Runtime/ProjectEffectSet.cs` (interne) : entrées `.fx` du catalogue, compilation à l'ouverture des effets périmés puis poignée sur la dernière instance bonne (un effet compilé passe par le même chemin que l'enregistrement : `LoadCopy`, `Replace`, nouvelle poignée, ancienne rendue), effets touchés par un fichier modifié, `Apply` après compilation. `EditorProjectEffectService` y ajoute le `FileSystemWatcher`, la compilation sur un fil de travail (`Task.Run`) et l'application sur le fil du jeu ; une modification pendant une compilation relance la compilation ensuite. `GameEditor` le crée dans `PresentLoadedProject` après le service des shaders intégrés, l'appelle à chaque image après lui, l'arrête sur `ProjectClosed` et à la libération. Tests `CasaEngine.Tests/Editor/ProjectEffectSetTests.cs` (15) : entrées suivies, effets touchés, exclusions du watcher, étape 5 (échec, `CollectUnreferenced`, `Acquire` rend la même instance, puis poignée rendue et refus de D4), remplacement après une modification du `.fxh`. Smoke éditeur automatisé (options d'automatisation, aucune entrée clavier ni souris ; un script modifie les fichiers pendant que l'éditeur tourne) : `.cfx` écrit à l'ouverture avec un message, réécrit après une modification du `.fx` puis du `.fxh` (horodatage et message), une erreur de syntaxe donne un message `[Error]` avec `Ripple.fx(25,1): error X3000` et le `.cfx` garde son horodatage ; code de sortie 0. Fichiers du sample restaurés, `.cache/` et `.casaeditor/` supprimés ensuite. Build des deux solutions : 0 erreur, aucun avertissement dans les fichiers touchés ; `dotnet test` : 11055 réussis, 0 échec.

### ✅ T3.2 — `.cache/` ignoré

- Objectif : D7.
- Fichiers : `.gitignore` du moteur, ou ceux des projets d'exemple.
- Validation : `git status` ne montre pas `.cache/` après le smoke.
- Commit : `chore(git): ignore the projects' derived cache`
- Note de validation (2026-12-09) : aucun projet d'exemple n'a de `.gitignore` ; la ligne `.cache/` va au `.gitignore` racine du moteur. Après une ouverture automatisée du sample (code de sortie 0), `.cache/effects/Effects/Ripple.fx.cfx` existe et `git status --short` ne montre que `.gitignore` et ce plan ; `git check-ignore -v` cite `.gitignore:87`. `git ls-files` ne contenait aucun chemin `.cache/`. Le `.cache/` et le `.casaeditor/` du lancement ont été supprimés.

## Phase 4 — Documentation

### ✅ T4.1 — Docs

- Objectif : la règle source + cache documentée là où un auteur de jeu la cherchera.
- Fichiers : `docs/engine/screen-feedback-pass.md` (section « The game's effect asset »), `docs/engine/material-hot-reload-flow.md` (un paragraphe sur les effets de projet), un nouveau `docs/engine/project-effect-cache.md` si les deux ne suffisent pas, et l'index `docs/engine/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(engine): document source effects and their derived cache`
- Note de validation (2026-12-09) : nouveau `docs/engine/project-effect-cache.md` (catalogue, format, écriture, chargement, éditeur, dernier effet bon, limites, preuves), indexé dans `docs/engine/README.md` ; section « The game's effect asset » dans `screen-feedback-pass.md` (et commentaire de l'exemple) ; paragraphe sur les effets de projet dans `material-hot-reload-flow.md`. Les en-têtes `Verified against` de ces deux documents ne sont pas changés : seules les parties ajoutées ont été vérifiées. `bash Tools/check-docs.sh --strict` : 0 violation.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Décidé le 2026-12-09 : pris comme proposé, un cache périmé est une erreur. Un cache périmé au lancement hors éditeur est une erreur (D4, règle « fail early » d'`AGENTS.md` §9.10). L'autre choix serait de charger l'ancien code avec un avertissement. À confirmer par l'auteur. | T2.1 |
| O2 | Décidé le 2026-12-09 : pris comme proposé, extension `.cfx`. Extension du fichier dérivé : `.cfx` est proposée pour ne pas le confondre avec un `.mgfxc` nu, puisque l'en-tête le précède. À confirmer. | T1.1 |
| O3 | Répondu le 2026-12-09 par la lecture de `GameEditor.cs` : le Play utilise le même `AssetContentManager` (`EditorPlaySessionController(() => _editorRuntime)` joue une copie du monde dans le même `_editorRuntime`, créé une fois pour la vie de l'éditeur) ; une seule poignée suffit. Le Play de l'éditeur utilise-t-il le même `AssetContentManager` que l'édition ? La réponse décide où D6b prend sa poignée. À établir à la lecture de `GameEditor.cs` ; si ce n'est pas clair, ⚠️ Blocked. | T3.1 |

## Hors périmètre

- Compilation au chargement dans le runtime, et livraison de `mgfxc` avec un jeu.
- Une commande de la CLI de l'éditeur ou un outil autonome pour reconstruire le cache sans l'éditeur. Un outil qui écrit un projet appelle `ProjectEffectCache.Compile` lui-même.
- La recompilation des shaders intégrés, qui reste à `EditorShaderSourceHotReloadService`.
- Le remplacement d'un effet déjà tenu par une poignée, par exemple un effet en cours d'exécution : il prend le nouveau code à la prochaine acquisition.
- D'autres profils que `DesktopGL`, et des variantes par `defines`.
- Une étape d'empaquetage du jeu (cook).
