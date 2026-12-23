# Revue du système S07 — scripts et coroutines

- Date : 2026-12-23
- Commit lu : `81ab6c5be`
- Objet : audit de revue du système S07, scripts et coroutines, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.13). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S07 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `fef8d7e74`. Lecture seule, ni build ni test.

**Lu en entier :**
- `CasaEngine/Framework/Scripting/Coroutines/` : `CoroutineManager.cs` (590 lignes), `CoroutineInstance.cs` (60), `CoroutineHandle.cs` (47), `CoroutineUpdateContext.cs` (30), `CoroutineDebugInfo.cs` (19), `ICoroutineInstruction.cs` (5), `ICoroutineManager.cs` (25), `WaitForFrames.cs` (20), `WaitForSeconds.cs` (22), `WaitForSecondsRealtime.cs` (21), `WaitUntil.cs` (15), `WaitWhile.cs` (15).
- `CasaEngine/Framework/Scripting/` : `GameplayProxy.cs` (78), `IGameplayProxy.cs` (24), `ScriptArcBallCamera.cs` (259).
- `CasaEngine.EditorServices/Scripting/` : `EditorScriptBuildService.cs` (137), `EditorScriptReloadCoordinator.cs` (178), `EditorScriptAssemblyService.cs` (87), `ScriptBuildResult.cs` (14).
- `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs` (326).
- `CasaEngine.Compiler/`, partie scripts : `CallArguments.cs` (10), `IDynamicScriptController.cs` (12), `IDynamicScriptParameter.cs` (5), `ParameterArgument.cs` (12), `Errors/DynamicScriptCompilationError.cs` (18), `Errors/DynamicScriptExecutionError.cs` (10), `Results/EvaluationResult.cs` (19), `Results/ExecutionResult.cs` (38), `Results/ExecutionResultEntry.cs` (12), `Results/MethodReturnValue.cs` (7), `CasaEngine.Compiler.csproj` (12).
- `CasaEngine.DotNetCompiler/` : `DotNetDynamicScriptController.cs` (159), `CSharp/CSharpDynamicScriptController.cs` (25), `CSharp/CSharpMethodBodyCodeTemplate.cs` (53), `CodeTemplate.cs` (40), `ClassCodeTemplate.cs` (33), `MethodBodyCodeTemplate.cs` (26), `CodeTemplateResult.cs` (14), `DotNetCallArguments.cs` (33), `DotNetDynamicScriptParameter.cs` (20), `ParameterDefinition.cs` (14), `ParameterDefinitionType.cs` (14), `ParameterDirection.cs` (7), `CasaEngine.DotNetCompiler.csproj` (16).
- Hors périmètre, lus pour les appels : `CasaEngine/Engine/Plugins/AssemblyManager.cs` (62) et `ScriptAssemblyHost.cs` (110), déjà revus dans `retrodoc-review-application-and-game-loop.md` ; `CasaEngine/Core/Time/FrameTime.cs` (54) ; `CasaEngine.EditorServices/PlayMode/EditorWorldPlaySnapshot.cs` (42).
- `docs/decisions/0021-coroutines-v1.md` (décision), `docs/decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md` (contexte, décision, conséquences).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs:398-406` (branchement du chargeur), `625-636` (menu `File`), `1395-1504` (`EnsureScriptsUpToDateForPlay`, `RebuildScriptsNow`, `PrepareWorldsForScriptReload`, `StartPlayMode`).
- `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:35-148` (`EnsureGameplayEnginePathProps`, `CreateProject`).
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:40-115, 730-750` ; `CutsceneActionCoroutineFactory.cs:150-158, 185-196, 950-958`.
- `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs:80-138` ; `World.cs:622-630` (création du proxy) ; `Entity.cs:335-368`.
- `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj` (21), `Projects/RPGDemo/RPGDemo.json` (15), les trois `Plugin.cs` des projets d'exemple.
- `docs/engine/coroutines_specifications.md:1-15, 86-125` ; `docs/editor/play-in-editor.md:45-75` ; `docs/editor/gameplay-csproj-scaffolding-design-notes.md:50-75` ; `docs/decisions/0304-*.md:1-25`.
- `CasaEngine.Tests/Scripting/ScriptAssemblyCompiler.cs:1-40` (preuve d'usage, non audité).

## 1. Défauts de code

### D1 — Une coroutine arrêtée n'est disposée qu'à l'update suivant, et jamais si aucun update ne suit
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs:77-112, 444-460, 503-508`
- Symbole : `CoroutineManager.StopCoroutine`, `StopAllCoroutines`, `RemoveCompletedAndStoppedCoroutines`
- Preuve :
  - `StopCoroutine` fait seulement `instance.IsStopped = true; instance.CurrentYield = null;` (lignes 81-82) ;
  - `ReleaseSlot` (qui appelle `instance.Dispose()`, ligne 505) n'est appelé que par `AddPendingCoroutines` (ligne 312) et `RemoveCompletedAndStoppedCoroutines` (ligne 456), tous deux appelés seulement depuis `Update` ;
  - `docs/engine/coroutines_specifications.md:92` : « les énumérateurs `IDisposable` sont disposés (à la fin, à l'arrêt, à la libération du slot) ».
- Faits :
  - Les blocs `finally` d'une coroutine arrêtée s'exécutent au prochain `Update` du manager, pas à l'arrêt.
  - `WorldRuntimeSystems.Clear` appelle `CoroutineManager.StopAllCoroutines()` (`WorldRuntimeSystems.cs:138`). Le rechargement des scripts de l'éditeur vide le monde (`GameEditor.cs:1464`, `world.Clear()`) puis le remplace par un nouveau (`GameEditor.cs:1466-1467`).
  - Le document du moteur dit « à l'arrêt ». Aucune spec OpenSpec ne couvre les coroutines (`openspec/specs/` ne contient aucun dossier « coroutine » ni « script »).
- Hypothèses : le manager d'un monde vidé puis abandonné n'est plus mis à jour, et les `finally` de ses coroutines ne s'exécutent jamais. Je n'ai pas vérifié si un monde vidé est mis à jour à nouveau dans les autres chemins (`GameManager`).

### D2 — Le build des scripts bloque l'éditeur jusqu'à 180 s
- Gravité : mineur (ergonomie de l'éditeur, AGENTS.md §9.1 point 4)
- Fichier : `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs:18, 58` ; `CasaEngine.Editor/GameEditor.cs:633, 1413-1433, 1474`
- Symbole : `EditorScriptBuildService.Build`, `GameEditor.RebuildScriptsNow`, `GameEditor.EnsureScriptsUpToDateForPlay`
- Preuve :
  - `int timeoutMilliseconds = 180000` (ligne 18), `if (!process.WaitForExit(timeoutMilliseconds))` (ligne 58) : attente synchrone ;
  - `item.Submenu.AddButton("Build Scripts", _ => RebuildScriptsNow());` (`GameEditor.cs:633`) ;
  - `StartPlayMode` appelle `EnsureScriptsUpToDateForPlay` (ligne 1474), qui appelle `RebuildScriptsNow` (ligne 1422).
- Faits : toute la chaîne est synchrone. Rien ne lance le build sur un autre thread. Le document de conception parle d'un build de « ~10-30 s » (`gameplay-csproj-scaffolding-design-notes.md`, point « Premier build non couvert par un test »).
- Hypothèses : les rappels du menu MGUI et du bouton Play tournent sur le thread de `Update` de l'éditeur. L'éditeur ne se redessine donc pas pendant le build. Non vérifié dans MGUI.

### D3 — Une erreur après le vidage du monde laisse l'éditeur sans assembly de scripts, et le menu ne l'attrape pas
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs:74-93` ; `EditorScriptAssemblyService.cs:32-53` ; `EditorScriptBuildService.cs:54` ; `CasaEngine.Editor/GameEditor.cs:1425-1446`
- Symbole : `EditorScriptReloadCoordinator.TryRebuildAndReload`, `EditorScriptAssemblyService.LoadShadowCopy`, `GameEditor.RebuildScriptsNow`
- Preuve :
  - `prepareWorldsForReload?.Invoke();` (ligne 82) puis `GameSettings.AssemblyManager.Load(...)` (ligne 89), sans `try` ;
  - `LoadShadowCopy` commence par `Unload();` (ligne 36), puis `File.Copy` (ligne 43) et `Host.Load` (ligne 47) ;
  - `AssemblyManager.Load` appelle `gamePlayAssembly.GetTypes()` et `plugin.Initialize()` (`AssemblyManager.cs:33, 41`), sans `try` ;
  - `process.Start();` (`EditorScriptBuildService.cs:54`) n'est pas protégé non plus ;
  - `RebuildScriptsNow` n'a pas de `try` (lignes 1425-1446). `StartPlayMode` en a un (lignes 1472-1489), le menu « Build Scripts » non.
- Faits :
  - Le commentaire de `TryRebuildAndReload` promet : « Returns false when the build failed; the previous assembly stays loaded » (ligne 72). C'est vrai pour un échec de build seulement.
  - Si le chargement lève après `PrepareWorldsForScriptReload`, l'historique du monde est déjà vidé (`GameEditor.cs:1462`), le monde est vidé (ligne 1464), l'ancienne assembly est déchargée et désenregistrée, et la nouvelle n'est pas enregistrée.
  - Si `dotnet` est absent du `PATH`, `Process.Start` lève une `Win32Exception` qui remonte jusqu'au rappel du menu.
- Hypothèses : ce que fait MGUI d'une exception levée par le rappel d'un bouton de menu n'est pas vérifié.

### D4 — Dossiers de build et copies shadow jamais supprimés
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs:24-26, 35` ; `EditorScriptReloadCoordinator.cs:127` ; `EditorScriptAssemblyService.cs:39-40`
- Symbole : `EditorScriptBuildService.Build`, `EditorScriptAssemblyService.LoadShadowCopy`
- Preuve :
  - `Path.Combine(Path.GetFullPath(outputRootDirectory), DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))` puis `Directory.CreateDirectory(buildDirectory)` ;
  - `Path.Combine(Path.GetTempPath(), "casaeditor-scripts", Guid.NewGuid().ToString("N"))` puis `Directory.CreateDirectory(shadowDirectory)`.
- Faits :
  - `rg "script-build|casaeditor-scripts"` sur les `.cs` ne trouve que ces créations : rien ne supprime ces dossiers.
  - Chaque build crée un dossier de sortie complet. Pour RPGDemo, le csproj référence `CasaEngine.csproj` (`CasaEngine.RPGDemo.csproj:16`), et `dotnet build -o` (`EditorScriptBuildService.cs:41`) y écrit donc aussi les dépendances.
  - Chaque chargement crée un dossier temporaire avec la DLL, le PDB et le `.deps.json`.
- Hypothèses : l'espace disque croît à chaque Build Scripts et à chaque Play qui recompile.

### D5 — Une instruction d'attente ne se réutilise pas, même l'une après l'autre
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scripting/Coroutines/WaitForSeconds.cs:6-22`, `WaitForSecondsRealtime.cs:6-21`, `WaitForFrames.cs:5-20`
- Symbole : `WaitForSeconds.IsCompleted`, `WaitForSecondsRealtime.IsCompleted`, `WaitForFrames.IsCompleted`
- Preuve :
  - `_remainingTime -= context.DeltaTime; return _remainingTime <= CompletionEpsilon;` : le reste n'est initialisé que dans le constructeur (ligne 11) ;
  - `docs/engine/coroutines_specifications.md:88` : « une instance ne se réutilise pas pour deux attentes simultanées ».
- Faits : une instance mise en cache et rendue une deuxième fois, même après la fin de la première attente, se termine dès le premier `IsCompleted`. Le document ne parle que d'attentes « simultanées ».
- Hypothèses : un auteur qui vient d'Unity, où mettre en cache un `WaitForSeconds` est courant, aura une attente nulle sans message.

### D6 — Le compilateur de scripts dynamiques n'a aucun appelant
- Gravité : mineur
- Fichier : `CasaEngine.DotNetCompiler/` (tout le projet) ; `CasaEngine.Compiler/IDynamicScriptController.cs`, `IDynamicScriptParameter.cs`, `CallArguments.cs`, `ParameterArgument.cs`, `Errors/`, `Results/`
- Symbole : `DotNetDynamicScriptController`, `CSharpDynamicScriptController`, `IDynamicScriptController<T, C>`, `EvaluationResult`, `ExecutionResult`
- Preuve :
  - `rg "DotNetCompiler"` sur les `*.csproj` et `*.sln` : seul `CasaEngine.Editor.MonoGame.sln:16` déclare le projet. Aucun projet ne le référence ;
  - `rg -l "CSharpDynamicScriptController|DotNetDynamicScriptController|IDynamicScriptController|ClassCodeTemplate|CSharpMethodBodyCodeTemplate|ExecutionResult\b|EvaluationResult"` sur les `.cs` ne trouve que les fichiers de ces deux projets ;
  - `git log -- CasaEngine.DotNetCompiler` : les cinq derniers commits sont des migrations .NET et de paquets (`260c23f69`, `0f2e7d8ff`, `efa201c89`, `ce0cf57ea`) et `1c251ed78` « Refactor flow graph (#3) » (2024-02-13).
- Faits : la partie scripts de `CasaEngine.Compiler` ne sert qu'à `CasaEngine.DotNetCompiler`. `CasaEngine.Compiler.csproj` n'est référencé que par `CasaEngine.Tests.csproj:56`, pour sa partie dialogue (S23). Aucun test ne vise le compilateur dynamique.
- Hypothèses : c'est un reste de l'ancien graphe de flux (« flow graph »). À confirmer par l'auteur.

### D7 — Défauts latents du compilateur dynamique
- Gravité : mineur (code sans appelant, D6)
- Fichier : `CasaEngine.DotNetCompiler/CSharp/CSharpDynamicScriptController.cs:16-20`, `CodeTemplate.cs:7, 14-22`, `DotNetDynamicScriptController.cs:25-29, 74, 80-88, 90-123`, `ClassCodeTemplate.cs:17-33`, `DotNetCallArguments.cs:10-11`, `CSharp/CSharpMethodBodyCodeTemplate.cs:20-24, 44`
- Symbole : `CSharpDynamicScriptController.GetSyntaxTree`, `CodeTemplate.Build`, `DotNetDynamicScriptController.Evaluate`, `Execute`, `GetDynamicScriptError`, `ClassCodeTemplate.CreateInstance`
- Preuve et faits :
  - `var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp11); return CSharpSyntaxTree.ParseText(code);` : la version de langage calculée n'est jamais passée.
  - `protected string _generatedCode;` (ligne 7) est masqué par la variable locale `var _generatedCode = GetCodeTemplate();` (ligne 16). Le champ n'est jamais écrit.
  - `scriptParameters.Imports.AddRange(DefaultImports);` (ligne 17) modifie la liste de l'appelant. Chaque `Evaluate` sur le même paramètre ajoute de nouveau `System` et `System.Linq`.
  - `Execute` et `CreateInstance` avant `Evaluate` : `_assembly` et `_operationParams` sont nuls. La `NullReferenceException` qui suit n'est pas attrapée, car seuls `TargetInvocationException` et `ArgumentException` le sont (lignes 115-122).
  - `ClassCodeTemplate` : `assembly.CreateInstance(args.InstanceSignature)` rend null pour un nom inconnu, puis `instance.GetType()` (ligne 30) lève une `NullReferenceException`.
  - `d.Location.SourceSpan.Start` (ligne 85) est un décalage absolu dans le code généré. Seules les lignes sont corrigées de `lineOffset`.
  - `Assembly.Load(assemblyBytes)` (ligne 74) charge chaque compilation dans le contexte par défaut, sans déchargement possible.
  - `ParameterDefinitionType.Datatable => "DataTable"` (ligne 44), alors que les imports par défaut ne contiennent que `System` et `System.Linq` (lignes 20-24).
  - `DotNetCallArguments` impose `methodName ?? "Main"` (ligne 11), alors que les gabarits génèrent `Run` (`CodeTemplate.cs:10`). `MethodBodyCodeTemplate.CreateInstance` ignore `instanceArgs`. Le `?? GetMethodName()` de `ClassCodeTemplate.cs:30` ne sert jamais.
- Hypothèses : aucune.

### D8 — `GameplayProxy.Load` ignore sans message un nœud sans `id` ou sans `name`
- Gravité : question (AGENTS.md §9.7 demande de signaler un champ manquant, mais le code dit que c'est voulu)
- Fichier : `CasaEngine/Framework/Scripting/GameplayProxy.cs:56-67`
- Symbole : `GameplayProxy.Load`
- Preuve : `if (element["id"] != null && element["name"] != null) { base.Load(element); }` ; doc : « A state node written without the base keys is tolerated so a partial node never fails the entity or world load. »
- Faits : un nœud `script` qui n'a qu'une des deux clés ne charge ni l'id ni le nom, et rien n'est journalisé.
- Hypothèses : à trancher par l'auteur. La tolérance est voulue, mais §9.7 demande un signalement avec contexte.

### D9 — Les fichiers générés pour le projet gameplay contiennent du texte en français
- Gravité : mineur (AGENTS.md §5 : le code et ses commentaires sont en anglais)
- Fichier : `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:184, 215, 273`
- Symbole : `BuildCsproj`, `BuildGamePlugin`, `BuildEnginePathProps`
- Preuve : `// Enregistrements globaux du jeu.` (ligne 215) ; `<Error Text="CasaEnginePath est introuvable : ouvrez le projet ..." />` (ligne 184) ; `<!-- Généré par l'éditeur CasaEngine. Machine-local : ne pas committer, ne pas éditer. -->` (ligne 273).
- Faits : le code C# et le projet MSBuild générés portent des commentaires et un message d'erreur en français.
- Hypothèses : la règle vise peut-être seulement le code du dépôt et non celui qui est généré pour l'utilisateur. À confirmer par l'auteur.

### D10 — Le chemin du moteur est écrit sans échappement XML dans les props générés
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:123-140, 270-281`
- Symbole : `BuildEnginePathProps`, `ExtractHardCodedEnginePath`
- Preuve : `<CasaEnginePath Condition="'$(CasaEnginePath)' == ''">{enginePath}</CasaEnginePath>` (ligne 277) ; la relecture prend le texte jusqu'au prochain `<` (`propsContent.IndexOf('<', valueStart)`, ligne 133).
- Faits : un dossier d'installation dont le chemin contient `&` donne un fichier `.props` qui n'est pas du XML valide. Windows accepte `&` dans un nom de dossier.
- Hypothèses : MSBuild refuse alors d'importer le fichier et le build des scripts échoue avec une erreur de syntaxe XML. Non vérifié.

### D11 — La détection des scripts périmés ne voit ni les fichiers supprimés ni les projets référencés
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs:22-65`
- Symbole : `EditorScriptReloadCoordinator.AreScriptsOutOfDate`
- Preuve : le test se limite à `File.GetLastWriteTimeUtc(csprojPath) > loadedWriteTime` (ligne 42) et aux `*.cs` du dossier du csproj (lignes 50-62).
- Faits :
  - Supprimer ou renommer un `.cs` ne change pas la date des fichiers restants : le Play ne recompile pas.
  - Les entrées hors du dossier ne sont pas suivies. Par exemple, `CasaEngine.RPGDemo.csproj:16` référence `..\..\CasaEngine\CasaEngine.csproj`.
- Hypothèses : pour RPGDemo, un changement du seul moteur ne déclenche pas de rebuild au Play. Ce cas est peut-être sans objet, car l'éditeur charge son propre `CasaEngine.dll`.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. `rg -i "psx|playstation|ps1|alundra|decompil"` ne renvoie rien dans `CasaEngine/Framework/Scripting/`, `CasaEngine.EditorServices/Scripting/`, `CasaEngine.EditorServices/Scaffolding/`, `CasaEngine.Compiler/` et `CasaEngine.DotNetCompiler/`. Les en-têtes d'ADR-0088 et d'ADR-0304, qui fondent l'usage de `WaitForFrames`, ne nomment ni la PSX ni la décompilation.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — `WaitForFrames` et les attentes de cinématique comptées en updates
- Fichiers : `CasaEngine/Framework/Scripting/Coroutines/WaitForFrames.cs:16-20` ; `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:154-158, 192-195, 957-958` ; `CutsceneDirector.cs:44-54, 69-73, 104-108`
- Symboles : `WaitForFrames`, `WaitFramesCutsceneActionData`, l'action `FadeScreenFrames`, `CutsceneActionCoroutineFactory.WaitFor`, `CutsceneDirector.Step`, `StepsFor`
- Preuve :
  - `_remainingFrames--; return _remainingFrames <= 0;` : un décrément par appel, quel que soit le temps écoulé ;
  - ADR-0088:18 : « A frame is one game update … Frame-counted actions ignore elapsed time and `TimeScale` » ; ADR-0088:33 : « on a machine that runs more updates per second, frame-counted actions run faster in seconds. That is the intent » ;
  - ADR-0304 (Context) : « One example is a game whose logic counts frames, draws its random numbers every frame and must replay a session identically » ;
  - `WaitFor` : `owner.IsManualClock ? new WaitForFrames(owner.StepsFor(seconds)) : new WaitForSeconds(seconds)`.
- Ce que la feature reproduit : une attente en nombre d'updates (ou de pas d'une horloge manuelle) et non en temps écoulé, comme un jeu dont la logique compte les frames.
- Pourquoi c'est une hypothèse : aucune source lue ne nomme la PSX ou la décompilation. C'est pourtant un écart assumé à la règle du dépôt « tout avance avec le temps écoulé » : ADR-0088 le décide, et ADR-0304 le justifie par un jeu à logique en frames.
- Systèmes qui en dépendent : S22 (cinématiques : `WaitFrames`, `FadeScreenFrames`, horloge manuelle d'ADR-0304), les effets d'écran (`ScreenEffectService.StartFadeFrames`, ADR-0088:22).
- Piste : demander à l'auteur si le « game whose logic counts frames » d'ADR-0304 est le portage d'un jeu PSX.

Écartés comme imitations :
- `yield return null` reprend à `FrameIndex + 1` (`CoroutineManager.cs:367-370`). C'est un ordonnancement (« l'update suivant », comme dans Unity), pas une durée. `FrameIndex` vient de `GameManager` ou de `World.UpdateSequence + 1L` (`World.cs:884`).
- `WaitForSeconds` et `WaitForSecondsRealtime` avancent avec le temps écoulé (`context.DeltaTime`, `context.UnscaledDeltaTime`).
- `ScriptArcBallCamera` avance avec `elapsedTime` (`ScriptArcBallCamera.cs:120`).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux paires d'instructions écrites deux fois
- Fichiers et symboles :
  - A = `WaitForSeconds`, B = `WaitForSecondsRealtime` ;
  - C = `WaitUntil`, D = `WaitWhile`.
- Preuve :
  - `WaitForSeconds.cs:5-22` et `WaitForSecondsRealtime.cs:5-21` ont le même corps (même `CompletionEpsilon = 0.000001f`, même décompte) au delta près (`DeltaTime` ou `UnscaledDeltaTime`) ;
  - `WaitUntil.cs:12-15` rend `Predicate()`, `WaitWhile.cs:12-15` rend `!Predicate()`.
- Ce qu'ils font en commun : le décompte d'un reste, ou l'évaluation d'un prédicat.
- Qui appelle :
  - A : `CutsceneActionCoroutineFactory.cs:958`, `CoroutineDemo.cs:159` ;
  - B, D : aucun appelant de production (`rg "new WaitForSecondsRealtime|new WaitWhile"` hors tests) ;
  - C : `CoroutineDemo.cs:166` ;
  - A et B sont aussi lus par `CoroutineManager.GetRemainingTime` (lignes 547-555), qui traite chacun dans une branche.
- Systèmes qui en dépendent : S07, S22.
- Piste : écart de faible coût, conforme au modèle d'Unity. À garder tel quel ou à factoriser selon l'avis de l'auteur.

### X2 — Traitement d'une exception de coroutine écrit deux fois dans `CoroutineManager`
- Fichiers et symboles : A = le `catch` en ligne de `CoroutineManager.Update` ; B = `CoroutineManager.TryUpdateCoroutine`.
- Preuve : `CoroutineManager.cs:188-199` et `272-278` font tous deux `instance.Fault = exception; instance.IsStopped = true; Logs.WriteException(new Exception(CreateExceptionMessage(instance), exception));`, puis testent `ThrowCoroutineExceptionsInDebug`.
- Ce qu'ils font en commun : marquer la coroutine fautive, l'arrêter et journaliser l'exception.
- Qui appelle A : `Update`, pour le manager du monde (`WorldRuntimeSystems.cs:95`). Qui appelle B : `UpdateWithSameUpdateStarts` (ligne 246), pour le manager de l'horloge manuelle (`CutsceneDirector.cs:54, 107`).
- Systèmes qui en dépendent : S07, S22.
- Piste : `Update` pourrait appeler `TryUpdateCoroutine`.

### X3 — La DLL de RPGDemo est copiée deux fois vers le même fichier canonique
- Fichiers et symboles : A = `EditorScriptReloadCoordinator.RefreshCanonicalGameplayDll` ; B = la cible `PostBuild` de `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj`.
- Preuve :
  - A : `File.Copy(builtAssemblyPath, canonicalPath, overwrite: true);` puis la copie du PDB (`EditorScriptReloadCoordinator.cs:158-164`), avec `canonicalPath = ProjectPath + GameplayDllName` = `Projects/RPGDemo/CasaEngine.RPGDemo.dll` (`RPGDemo.json:9`) ;
  - B : `copy /y $(OutDir)CasaEngine.RPGDemo.dll $(ProjectDir)..\RPGDemo\CasaEngine.RPGDemo.dll` plus le PDB (`CasaEngine.RPGDemo.csproj:18-20`).
- Ce qu'ils font en commun : poser la DLL et le PDB fraîchement construits à côté du fichier de projet.
- Qui appelle A : `TryRebuildAndReload` et `TryBuildCanonicalDll`. Qui appelle B : MSBuild, à chaque build de RPGDemo, y compris celui que lance `EditorScriptBuildService` (`$(OutDir)` est alors le dossier horodaté).
- Systèmes qui en dépendent : l'éditeur (Play, Build Scripts) et le runtime autonome de RPGDemo.
- Piste : la cible `PostBuild` précède sans doute le mécanisme de l'éditeur. Elle reste utile pour un build hors éditeur.

### 3.2 Candidats

### C1 — `EditorScriptBuildService` et `DotNetDynamicScriptController` (doublon candidat de la fiche)
- Fichiers et symboles : A = `EditorScriptBuildService.Build` (`dotnet build` hors processus) ; B = `DotNetDynamicScriptController.Evaluate` (Roslyn en mémoire) ; pour comparaison, C = `CasaEngine.Tests/Scripting/ScriptAssemblyCompiler` (Roslyn sur disque, tests seulement).
- Preuve : `EditorScriptBuildService.cs:38-41` (`dotnet build "<csproj>" -c Debug -o …`) ; `DotNetDynamicScriptController.cs:41-74` (`compilation.Emit(ms)`, `Assembly.Load(bytes)`) ; `ScriptAssemblyCompiler.cs:59-67` (`CSharpCompilation.Create`, `compilation.Emit(assemblyPath)`).
- Ce qu'ils font en commun : compiler du C# en assembly.
- Différence :
  - A construit un projet complet (références, paquets, cibles MSBuild) vers une DLL chargée par un contexte collectible ;
  - B compile un extrait dans un gabarit et le charge sans déchargement possible.
  - Ce ne sont ni le même besoin ni le même code.
- Qui appelle A : `EditorScriptReloadCoordinator.BuildForCanonicalDll` (ligne 132). Qui appelle B : personne (D6). C : les tests de chargement.
- Systèmes qui en dépendent : l'éditeur pour A ; aucun pour B.
- Piste : pas un doublon fonctionnel. La vraie question est le sort du code mort B (D6), à trancher par l'auteur.

### C2 — Copie d'une DLL et de ses fichiers voisins écrite deux fois
- Fichiers et symboles : A = `EditorScriptAssemblyService.CopySiblingIfExists` ; B = la copie du PDB dans `EditorScriptReloadCoordinator.RefreshCanonicalGameplayDll`.
- Preuve : `EditorScriptAssemblyService.cs:42-45, 79-86` (DLL, `.pdb`, `.deps.json`) ; `EditorScriptReloadCoordinator.cs:158-164` (DLL, `.pdb`, par `Path.ChangeExtension`).
- Ce qu'ils font en commun : copier une DLL avec ses fichiers de même nom.
- Différence : A copie aussi le `.deps.json`, B non. Le document de conception relève que B ne copie pas les dépendances (`gameplay-csproj-scaffolding-design-notes.md`, « Dépendances NuGet propres au gameplay »).
- Qui appelle A : `LoadShadowCopy`. Qui appelle B : `TryRebuildAndReload`, `TryBuildCanonicalDll`.
- Systèmes qui en dépendent : l'éditeur.
- Piste : un seul helper de copie de DLL, si l'auteur traite les dépendances du gameplay.

## 4. Réponses aux points de la fiche S07

1. Périmètre « 15 fichiers `.cs`, avec `Coroutines/` » : confirmé (`fd -e cs` : 12 fichiers dans `Coroutines/` et 3 à la racine, `GameplayProxy.cs`, `IGameplayProxy.cs`, `ScriptArcBallCamera.cs`, soit 15).
2. `CoroutineManager` (« lu lignes 1-90 ») : lu en entier (590 lignes). Voir D1 et X2. Le comportement des handles, des exceptions et de l'ordre suit ADR-0021 : un handle fini ou stoppé reprend tout de suite (`TryBeginHandleWait`, lignes 421-424), un handle invalide ou étranger donne un avertissement ou une exception selon le mode (lignes 430-442), attendre son propre handle lève (lignes 410-413).
3. `WaitForFrames` (« un décrément par appel à `IsCompleted` ») : confirmé (lignes 16-20). Il n'y a pas de double décompte dans le mode « même update » : une coroutine déjà passée ne reprend que si son handle attendu a fini (`CoroutineManager.cs:240-243`). Voir H1.
4. `GameplayProxy` (« base non vérifiée ») : `GameplayProxy : ObjectBase, IGameplayProxy` (ligne 7). Voir D8.
5. `ScriptArcBallCamera` (« nom seul ») : lu, `ScriptArcBallCamera : GameplayProxy` (ligne 31). Son coût de pose est déjà relevé dans `retrodoc-review-cameras-and-views.md` (D11, `ViewportCameraState.ApplyTo`) ; il n'est pas réécrit ici. Aucun autre défaut propre relevé. Voir aussi la section 5.
6. `EditorScriptBuildService` (`dotnet build … -c Debug -o <dossier horodaté>`, 180 s, erreurs MSBuild) : confirmé (lignes 18, 24-26, 41, 58, 114-136). Voir D2, D3 et D4.
7. `EditorScriptReloadCoordinator` (appel de `Build` ligne 132, copie lignes 158-163) : confirmé. Voir D3, D11 et X3.
8. `EditorGameplayProjectScaffolder` (`.csproj`, `.gitignore`, `GamePlugin.cs`, `Scripts/SampleProxy.cs`, `.sln`, `CasaEngine.EnginePath.props`) : confirmé (lignes 72-78, 110). Voir D9 et D10.
9. `IDynamicScriptController<T, C>` (`Evaluate`, `Execute`, `CreateInstance`) : confirmé (`IDynamicScriptController.cs:9-12`). Il n'a pas d'appelant (D6).
10. `DotNetDynamicScriptController` (Roslyn, `Emit`, `Assembly.Load(bytes)`, réflexion) : confirmé (lignes 41-74, 94-97). Voir D6 et D7.
11. `CSharpDynamicScriptController` (« prend un `CodeTemplate` ») : confirmé (ligne 8). Voir D7 (version de langage ignorée).
12. « Composants d'entité exposés : aucun » : confirmé. Aucun type du périmètre ne dérive d'`EntityComponent`. Les coroutines sont exposées aux entités et aux composants par des helpers de ces types (`Entity.cs:1127-1153`, `EntityComponent.cs:258-284`), hors périmètre.
13. Outil d'éditeur (`File > Build Scripts`, ligne 633, `RebuildScriptsNow`) : confirmé (`GameEditor.cs:633`). Le Play appelle aussi le rebuild (`GameEditor.cs:1413-1423, 1474`). `EditorShaderSourceHotReloadService.cs` existe (`fd`), mais il relève des shaders, pas des scripts : non lu, hors S07. Undo et redo : aucun pour le build. Le rechargement vide l'historique du monde (`GameEditor.cs:1462`).
14. Démos, projets, tests : `CoroutineDemo` confirmé (`CasaEngine.Demos/Demos/CoroutineDemo.cs`). Les trois projets gameplay du dépôt ont un `Plugin : IPlugin` vide (RPGDemo, WalkMeshSample, PerspectiveCameraSample). Tests : 17 fichiers dans `CasaEngine.Tests/Scripting/`, dont 4 dans `Coroutines/`, confirmé (`fd -e cs`). S'y ajoute `CasaEngine.Tests/EditorServices/EditorGameplayProjectScaffolderTests.cs`. Les tests ne sont pas relus.
15. « Fonctionnalité partielle : rien relevé » : à nuancer. Le compilateur dynamique est complet sur le papier mais sans appelant, avec des défauts latents (D6, D7). Le point sur `YarnDialogueCompiler.CompileString` relève de S23 : non traité.
16. « Mentions PSX ou décompilation établies : rien » : confirmé (section 2.1).
17. Soupçon `WaitForFrames.cs:3-20` et commentaire `CoroutineManager.cs:33-34` : maintenu en hypothèse (H1), avec les sources ADR-0088 et ADR-0304, qui fondent l'avance par update sans nommer la PSX. Le commentaire des lignes 31-36 décrit le mode « même update » d'ADR-0306 et dit « Instructions are still checked once per update ».
18. Doublon candidat `EditorScriptBuildService` / `DotNetDynamicScriptController` : écarté comme doublon fonctionnel (C1). « Appelants de `CSharpDynamicScriptController` non trouvés » : confirmé par `rg` sur tout le dépôt, y compris les tests et les `.csproj` (D6).
19. Limites de la fiche :
    - `CodeTemplate.cs`, `ClassCodeTemplate.cs`, `MethodBodyCodeTemplate.cs`, `CSharp/*`, `DotNetCallArguments.cs` et `ParameterDefinition*.cs` sont lus (D7).
    - « Appelants de production du compilateur en mémoire » : aucun (D6).
    - « `GameplayProxy` dérive-t-il d'une base ? » : oui, d'`ObjectBase`.
20. Marqueurs (`TODO`, `FIXME`, `HACK`, `XXX`, `NotImplemented`) : aucun dans le périmètre (`rg`). Un commentaire de code mort subsiste : `//string resourcesFileLocation = …` (`DotNetDynamicScriptController.cs:64`).

## 5. Rattachements (P21)

- `ScriptArcBallCamera` (`CasaEngine/Framework/Scripting/`) : c'est un comportement de caméra (doc lignes 13-29) bâti sur `ViewportCameraNavigation` et `OrbitCameraComponent`. `retrodoc-review-cameras-and-views.md` (section 5) le rattache déjà à S03. Je confirme : il ne dépend du système de scripts que par sa base `GameplayProxy`.
- `CasaEngine.DotNetCompiler/` et la partie scripts de `CasaEngine.Compiler/` (`IDynamicScriptController`, `Results/`, `Errors/`, `CallArguments`, `ParameterArgument`, `IDynamicScriptParameter`) : sans appelant (D6). Ils ne sont reliés au système de scripts de gameplay (DLL, `GameplayProxy`) par aucun code. Leur place dans S07 ne tient qu'au mot « script ». À l'auteur de dire s'ils relèvent d'un ancien système (graphe de flux) ou s'ils sont à supprimer.
- `CasaEngine.Compiler/` : le même projet porte la partie dialogue (S23) et la partie scripts dynamiques. Sa seule référence (`CasaEngine.Tests.csproj:56`) sert la partie dialogue.
- `EditorWorldPlaySnapshot` (`CasaEngine.EditorServices/PlayMode/`) : utilisé par le rechargement des scripts (`GameEditor.cs:1457, 1466`), mais c'est un type du Play dans l'éditeur. Il reste hors S07.

## 6. Limites de lecture

- `AssemblyManager` et `ScriptAssemblyHost` ne sont lus que pour suivre le chemin de rechargement. Leur revue est celle de `retrodoc-review-application-and-game-loop.md` (section 4, points 7, 8 et 16).
- MGUI n'est pas lu : le thread des rappels de menu (D2) et le sort d'une exception levée par un rappel (D3) ne sont pas vérifiés.
- `GameManager` n'est pas relu : je n'ai pas vérifié si un monde vidé est encore mis à jour (D1).
- Le comportement de MSBuild face à un `.props` qui n'est pas du XML valide (D10) n'est pas vérifié.
- `CutsceneDirector` et `CutsceneActionCoroutineFactory` (S22) ne sont lus qu'aux lignes citées. ADR-0304 et ADR-0306 : en-tête et contexte ; ADR-0306 n'est pas lu au-delà de son nom de fichier.
- Les tests ne sont pas relus, sauf l'en-tête de `ScriptAssemblyCompiler.cs`.
- Outils : `rg` et `fd` pour les appelants et les fichiers, `git log` pour l'historique du compilateur dynamique. Je n'ai utilisé ni CodeGraph ni Serena. L'absence d'appelant (D6, X1 B et D) ne repose que sur `rg`, sur tous les `.cs`, `.csproj` et `.sln` du dépôt.
- Aucun build ni test n'a été lancé, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 11 (0 bloquant, 0 majeur, 10 mineurs, 1 question)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 1
- Doublons constatés (X) : 3
- Doublons candidats (C) : 2
- Défauts ajoutés le 2026-12-23, partie 8 (D12 à D13) : 2 (1 majeur, 1 mineur)
- Défaut ajouté le 2026-12-23, partie 8 (D14) : 1 (1 bloquant)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.14), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `82f80707d`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D12 — Le proxy de script d'un monde ne reçoit jamais `Draw`, `OnHit` ni `OnHitEnded`
- Gravité : mineur (rappels abstraits imposés à toute classe de script, jamais appelés pour un monde ; aucun ADR ne les promet au monde)
- Fichier : `CasaEngine/Framework/Scene/Entities/Entity.cs:1280` ; `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:886-900` ; `CasaEngine/Framework/Scripting/GameplayProxy.cs:28-31`
- Symbole : `GameplayProxy.Draw`, `GameplayProxy.OnHit`, `GameplayProxy.OnHitEnded`, `Entity.Draw`, `BepuPhysicsEngine.NotifyHit`, `NotifyHitEnded`
- Preuve : `GameplayProxy?.Draw();` (`Entity.cs:1280`) est le seul appel de `Draw` sur un proxy. `entity.GameplayProxy?.OnHit(collision);` (`BepuPhysicsEngine.cs:890`) et `entity.GameplayProxy?.OnHitEnded(collision);` (`:898`) sont les seuls appels d'`OnHit` et d'`OnHitEnded`. Une recherche `rg "(Proxy|proxy)\??\.(Draw|OnHit|OnHitEnded)\("` sur tous les `.cs` ne trouve que ces trois lignes. `World.cs` n'appelle sur son proxy que `Initialize`, `InitializeWithWorld` (`:612-613`), `OnBeginPlay` (`:802`), `Update` (`:960`) et `OnEndPlay` (`:331`).
- Faits : une classe de script posée sur un monde doit implémenter `Draw`, `OnHit` et `OnHitEnded` (méthodes abstraites), mais le moteur ne les appelle jamais pour elle.
- Hypothèses : aucune.

### D13 — `CreateProject` avale toute exception sans message hors Debug
- Gravité : majeur (AGENTS.md §9.10 : ne jamais avaler une exception en silence)
- Fichier : `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:77-80, 142-147`
- Symbole : `EditorProjectAuthoringService.CreateProject`
- Preuve : `#if !DEBUG try { #endif` autour de tout le corps, puis `#if !DEBUG } catch (Exception) { } #endif`.
- Faits : dans un build qui n'est pas Debug, une exception de `ClearProject`, de `EditorWorldWriter.SaveWorld`, de `EditorGameplayProjectScaffolder.Scaffold` (par exemple `ArgumentException.ThrowIfNullOrWhiteSpace`), de `SaveProject` ou de `ProjectLoaded` est perdue sans journal. Le projet peut alors rester à moitié créé. Seule la première compilation a son propre `catch`, qui journalise (`:123-138`).
- Faits relevés par le second lot de vérification : l'appelant `GameEditor.QueueProjectCreate` attrape l'exception pour afficher `Failed to create project:` (`CasaEngine.Editor/GameEditor.cs:2967-2975`) ; hors Debug ce message n'est jamais atteint, et le lanceur est déjà fermé (`ProjectLauncherWindow.cs:241`).
- Hypothèses : l'éditeur peut rester dans un état partiel (projet vidé, `EngineEnvironment.ProjectPath` changé) ; non vérifié en Release. Le second lot classait ce défaut `mineur` ; la gravité `majeur` est gardée parce que l'échelle de l'audit range en `majeur` un comportement contraire à une règle d'`AGENTS.md` §9.

### D14 — New Project écrase sans prévenir le monde, le catalogue et le fichier projet d'un dossier existant
- Gravité : bloquant (perte de données)
- Fichier : `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:81, 95-102, 118-119`
- Symbole : `EditorProjectAuthoringService.CreateProject`
- Preuve : `ClearProject()` vide le catalogue (ligne 81, puis `EditorAssetCatalogService.Clear`). `EditorWorldWriter.SaveWorld(world)` écrit un `DefaultWorld.world` vide (ligne 101). `SaveProject(); EditorAssetCatalogService.Save();` (lignes 118-119) écrit les deux fichiers par `File.CreateText` (`EditorAssetWriterService.cs:69`, `EditorAssetCatalogService.cs:93`). Aucun test d'existence, ni ici ni dans `ProjectLauncherWindow.cs:214-243`.
- Faits : créer un projet dans un dossier qui contient déjà un projet remplace `DefaultWorld.world` par un monde vide et `AssetInfos.json` par un catalogue d'une seule entrée. `<Name>.json` est réécrit aussi s'il porte le même nom. Seuls les fichiers de `Gameplay/` et le `.sln` sont préservés quand le csproj existe (`EditorGameplayProjectScaffolder.cs:56-67`). Le chemin proposé par défaut est la racine du dossier Documents (`ProjectLauncherWindow.cs:188`), et les fichiers y vont directement, sans sous-dossier.
- Hypothèses : les fichiers d'assets eux-mêmes restent sur le disque, mais ils ne sont plus catalogués.
