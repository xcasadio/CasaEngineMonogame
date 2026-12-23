# Revue du système S01 — application et boucle de jeu

- Date : 2026-12-23
- Commit lu : `012f2f02b`
- Objet : audit de revue du système S01, application et boucle de jeu, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.1). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S01 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Framework/Application/` (racine) : `CasaEngineGame.cs` (1487 lignes), `GameManager.cs` (874), `ActiveCameraSearch.cs` (95), `ComponentOrder.cs` (72), `DefaultRuntimeViewBootstrapper.cs` (128), `DisplaySettings.cs` (29), `DisplaySettingsPersistence.cs` (48), `EngineRuntimeContext.cs` (88), `GameExtension.cs` (99), `GameSettings.cs` (21), `GameplayExecutionPolicy.cs` (111), `GraphicsSettings.cs` (25), `IGameComponentResizable.cs` (5), `IRuntimeViewBootstrapper.cs` (10), `LoadTimeDiscard.cs` (64), `MaterialHotReloadMetrics.cs` (23), `ScreenGameServices.cs` (20), `ShaderHotReloadMetrics.cs` (6), `SpriteHotReloadMetrics.cs` (6), `VirtualResolutionRuntime.cs` (151), `WorldVirtualResolutionState.cs` (45).
- `CasaEngine/Framework/Application/Components/` : `AudioSystemComponent.cs` (209).
- `CasaEngine/Framework/Application/Components/Physics/` : `IPhysicsWorld.cs` (71), `PhysicsWorld.cs` (165), `PhysicsSystemComponent.cs` (126), `PhysicsDebugDrawComponent.cs` (51), `PhysicsDebugViewRendererComponent.cs` (102).
- `CasaEngine/Framework/Configuration/` : `Constants.cs` (49, avec `FileNameExtensions`), `Project/ProjectSettings.cs` (114), `Project/ProjectSettingsHelper.cs` (230), `Project/VirtualResolutionSettings.cs` (60, avec `VirtualResolutionMode`).
- `CasaEngine/Engine/Environment/EngineEnvironment.cs` (12).
- `CasaEngine/Engine/Plugins/` : `AssemblyManager.cs` (62), `IPlugin.cs` (5), `ScriptAssemblyHost.cs` (110).
- `CasaEngine/Core/Logging/` : `Logs.cs` (107), `FileLogger.cs` (76), `DebugLogger.cs` (45), `ILogger.cs` (10), `LogVerbosity.cs` (10).
- `CasaEngine.EditorServices/Scripting/EditorScriptAssemblyService.cs` (88), pour la réponse au doublon candidat de la fiche.
- La fiche S01 de `docs/audits/retrodoc-audit-systems.md` (lignes 66-91).

**Lu en partie :**
- `CasaEngine/Framework/Scene/World/World.cs:355-380, 560-590` (`Clear`, `LoadContent`, contexte physique).
- `CasaEngine/Framework/Scene/Entities/Entity.cs:85-117, 945-985` (`RootComponent`, `GetComponent<T>`).
- `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:729-763` (`Update`).
- `CasaEngine/Core/Serialization/JsonHelper.cs:10-25` (`GetString`).
- `CasaEngine.Launcher/Program.cs` (en entier, 27 lignes).
- `docs/decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md:20` (D3) et `docs/decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md:36, 99, 115`, lus par recherche de mots-clés.
- `CasaEngine/Core/Time/FrameTime.cs`, `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs:346-369` : recherche de `FrameIndex` seulement.

**Laissés de côté (rangés dans d'autres systèmes par la fiche) :** `CellularLayerComponent`, `EffectQuadComponent`, `FrozenFrameComponent`, `ScreenEffectComponent`, `ScreenFeedbackComponent`, `ScrollingLayerComponent` (S18) ; `LensFlareRendererComponent` (S11) ; `ParticleRendererComponent` (S19) ; `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent` (S13) ; `SpriteRendererComponent`, `Renderer2DComponent` (S15, déjà audités dans `retrodoc-review-sprites.md`) ; `Line3dRendererComponent` (la fiche ne dit pas dans quel système il va).

## 1. Défauts de code

### D1 — `SetWorldToLoad(World)` laisse en attente un monde demandé par nom : la dernière demande ne gagne pas, et le monde de l'appelant est vidé
- Gravité : bloquant (résultat faux, et le monde dont l'appelant garde la propriété est vidé)
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:594-605`, `:149-181`, `:570-581`
- Symbole : `GameManager.SetWorldToLoad(Scene.World.World)`, `GameManager.SetWorldToLoad(string)`, `GameManager.UpdateWorld`
- Preuve :
  - `SetWorldToLoad(World)` fait `_worldToResume = null; SetCurrentWorld(world); _isNewWorld = true;` (lignes 602-604) et ne remet pas `_worldToLoad` à null ;
  - `UpdateWorld` traite d'abord `if (!string.IsNullOrEmpty(_worldToLoad))`, puis `_currentWorld.Clear();` (lignes 149, 162-165) ;
  - le commentaire de champ dit « At most one of this field, a world name and a new world is pending: the last request wins » (lignes 34-35) ; ADR-0293 D3 : « The last request wins in both directions ».
- Faits :
  - Séquence `SetWorldToLoad("a.world")` puis `SetWorldToLoad(B)` : au `UpdateWorld` suivant, le nom est encore en attente. `_currentWorld`, qui est déjà B, est vidé (ligne 164), puis remplacé par le monde chargé par nom. B, que l'appelant possède (doc lignes 584-587 : « The world it replaces is not cleared: the caller keeps ownership of it »), est vidé sans avoir été chargé.
  - Séquence inverse `SetWorldToLoad(B)` puis `SetWorldToLoad("a.world")` : le nom gagne, comme attendu, mais B est quand même vidé à la ligne 164, car `SetWorldToLoad(World)` en a déjà fait le monde courant.
  - Aucun test ne couvre ces deux séquences : `rg PendingWorldToLoad CasaEngine.Tests` ne renvoie que des scénarios de reprise et de cutscene.
- Hypothèses : aucune.

### D2 — `SetWorldToLoad(World)` change le monde courant tout de suite, contrairement à ADR-0293
- Gravité : majeur (contraire à ADR-0293 D3)
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:594-605`, `CasaEngine/Framework/Application/CasaEngineGame.cs:645-660`
- Symbole : `GameManager.SetWorldToLoad(Scene.World.World)`
- Preuve :
  - ADR-0293:20 : « Like `SetWorldToLoad`, the call only notes the world to resume; the current world does not change during the call » ; la doc de `ResumeWorld` (`GameManager.cs:658-660`) répète « Like SetWorldToLoad(World) the call is deferred » ;
  - `SetWorldToLoad(World)` appelle `SetCurrentWorld(world)` (ligne 603) pendant l'appel.
- Faits :
  - Dès l'appel, `CurrentWorld` renvoie le nouveau monde, qui n'a pas encore reçu `LoadContent` (celui-ci n'arrive qu'à la ligne 195 du `UpdateWorld` suivant).
  - Au frame suivant, `CasaEngineGame.Update` ajoute `GameManager.CurrentWorld` à `worldsWithUI` et appelle `world.UpdateWorldUI(gameTime)` (lignes 650-658) avant `GameManager.UpdateWorld` (ligne 660), donc sur un monde non chargé.
  - `SetCurrentWorld` vide `_viewsToRebind` (ligne 84) au milieu de l'update du monde qui fait la demande.
- Hypothèses : le reste de l'update du monde qui appelle (scripts, `RebindViewsOfInactiveCameras` ligne 221) voit déjà le nouveau monde comme courant. Je n'ai pas lu `World.UpdateWorldUI` et je n'ai pas vérifié s'il tolère un monde non chargé.

### D3 — Un monde inconnu vide le monde courant avant l'erreur, et l'erreur revient à chaque frame
- Gravité : majeur (AGENTS.md §9.10, « valider avant d'exécuter »)
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:149-181`, `CasaEngine/Framework/Application/CasaEngineGame.cs:614-693`
- Symbole : `GameManager.UpdateWorld`
- Preuve :
  - `_currentWorld.Clear();` (ligne 164), puis `if (assetInfo == null) { throw new InvalidOperationException($"World not found in the asset catalog: '{_worldToLoad}'"); }` (lignes 173-176) ;
  - `_worldToLoad = null;` n'est atteint qu'après le chargement réussi (ligne 179).
- Faits :
  - `assetInfo` est connu à la ligne 151, avant le `Clear`. Le monde courant est quand même vidé avant que l'erreur soit levée.
  - Le nom reste en attente. Un appelant qui rattrape l'exception la reçoit de nouveau à chaque `UpdateWorld`, et `Clear` est rappelé sur le même monde déjà vidé.
  - `CasaEngineGame.Update` n'a qu'un `try/finally` (lignes 618-692), donc l'exception sort de la boucle MonoGame.
- Hypothèses : dans le jeu autonome, cela arrête le processus. Le comportement de MonoGame face à une exception dans `Update` n'a pas été lu.

### D4 — La boucle de jeu alloue à chaque frame dans `Update` et `Draw`
- Gravité : majeur (AGENTS.md §9.3)
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:633, 645-648, 664-668, 720-724`
- Symbole : `CasaEngineGame.Update`, `CasaEngineGame.Draw`
- Preuve :
  - `foreach (var view in GameManager.ViewManager.Views.ToArray())` (ligne 633) ;
  - `GameManager.ViewManager.Views.Select(static view => view.World).Distinct().ToList()` (lignes 645-648) ;
  - `new List<GameComponent>(Components.Count)` puis `Where(...).Cast<GameComponent>().OrderBy(x => x.UpdateOrder)` (lignes 664-668, chemin de l'éditeur) ;
  - `Components.Where(x => x is IDrawable { Visible: true }).Cast<IDrawable>().OrderBy(x => x.DrawOrder).ToList()` (lignes 720-724), à chaque `Draw`.
- Faits : des tableaux, des listes, des itérateurs LINQ et un tri sont créés à chaque frame, sur le chemin le plus chaud du moteur. Ailleurs, le même dépôt garde des listes conservées : `GameManager._viewsToRebind` (ligne 45), `PhysicsSystemComponent._worldsToUpdate` (ligne 10).
- Hypothèses : aucune.

### D5 — `Draw` avale toute exception et la journalise à chaque frame
- Gravité : majeur (AGENTS.md §9.10, « ne pas lever d'exception ni logguer à chaque frame »)
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:776-779`
- Symbole : `CasaEngineGame.Draw`
- Preuve : `catch (Exception e) { Logs.WriteException(e); }`, autour de tout le rendu (lignes 706-775).
- Faits :
  - Une erreur de rendu qui se répète est journalisée une fois par frame (`Logs.WriteException` → `WriteError(e.ToString())`, `Logs.cs:99-106`), et le jeu continue.
  - `Update`, lui, ne rattrape rien (D3). Le traitement des erreurs n'est pas le même dans les deux moitiés de la boucle.
- Hypothèses : une exception levée au milieu de `_renderPipeline.Render` laisse l'état du `GraphicsDevice` (render target, viewport) tel qu'il était à cet instant pour le frame suivant. Je n'ai pas lu `RenderPipeline.Render` pour voir s'il restaure l'état dans un `finally`.

### D6 — Le rechargement à chaud des assets, appelé seulement par l'éditeur, vit dans la classe de jeu du runtime
- Gravité : majeur (AGENTS.md §9.9, « aucune feature éditeur ne fuit dans le runtime »)
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:953-1467`
- Symbole : `ReloadMaterialAsset`, `ReloadParticleAsset`, `ReloadSpriteAsset`, `ReloadBuiltInShader` et leurs aides privées
- Preuve :
  - `rg "\.(ReloadSpriteAsset|ReloadParticleAsset|ReloadMaterialAsset|ReloadBuiltInShader)\("` sur `CasaEngine.Editor`, `CasaEngine.EditorServices`, `CasaEngine.Demos` et `Projects` ne trouve que l'éditeur : `GameEditor.cs:882-883, 912-913, 959-960, 11101, 11190`, `EditorShaderSourceHotReloadService.cs:140` ;
  - `Animation2dAssetInspectorPanel.cs:561` appelle la méthode homonyme d'un composant, pas celle du jeu.
- Faits : environ 500 lignes de `CasaEngineGame` servent le rechargement des assets modifiés dans l'éditeur, et le runtime n'a aucun appelant de ces méthodes.
- Hypothèses : l'auteur a peut-être voulu ce rechargement aussi au runtime. Le code ne le dit pas.

### D7 — Le rechargement d'un matériau couvre moins que celui d'un sprite ou d'une particule
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:1157-1195`, comparé à `:1255-1308`
- Symbole : `CasaEngineGame.RefreshLoadedStaticModelMaterials`
- Preuve :
  - `var world = GameManager.CurrentWorld;` (ligne 1159), puis `entity.GetComponent<StaticModelComponent>()` (ligne 1172) ;
  - `Entity.GetComponent<T>` rend le premier composant trouvé, dans l'arbre de la racine puis dans la liste (`Entity.cs:945-985`) ;
  - les sprites et les particules parcourent le monde courant et les mondes de toutes les vues (`visitedWorlds`, lignes 1258-1275, 1284-1305), avec tous les composants de l'arbre et de la liste.
- Faits :
  - Un modèle statique placé dans un monde affiché par une vue, mais qui n'est pas le monde courant, ne voit pas le matériau rechargé.
  - Un deuxième `StaticModelComponent` sur la même entité ne le voit pas non plus.
- Hypothèses : l'éditeur affiche plusieurs mondes dans plusieurs vues (le commentaire des lignes 138-140 parle d'onglets qui partagent le device). Je n'ai pas vérifié qu'une entité porte parfois deux modèles statiques.

### D8 — `GameManager` lit les réglages du projet dans le global, et le jeu dans son contexte
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:119, 124, 208`, comparé à `CasaEngine/Framework/Application/CasaEngineGame.cs:182, 435, 440-443, 549-553`
- Symbole : `GameManager.EndLoadContent`, `GameManager.UpdateWorld`
- Preuve :
  - `GameSettings.ProjectSettings.FirstWorldLoaded` (lignes 119, 124) et `GameSettings.ProjectSettings.FirstScreenName` (ligne 208) ;
  - `ProjectSettingsHelper.Load(_projectFileName, RuntimeContext)` (ligne 435) remplit `context.ProjectSettings` (`ProjectSettingsHelper.cs:15`) ;
  - le constructeur accepte un `EngineRuntimeContext` injecté (`CasaEngineGame.cs:177, 182`), et `ApplyDisplaySettings` prévoit le cas où les deux objets diffèrent : `if (!ReferenceEquals(RuntimeContext.ProjectSettings, GameSettings.ProjectSettings))` (ligne 240).
- Faits :
  - Si le contexte injecté porte un autre `ProjectSettings`, le projet est chargé dans cet objet, mais `EndLoadContent` lit `FirstWorldLoaded` dans le global, resté vide, et lève « FirstWorldLoaded is undefined ».
  - Aujourd'hui, le lanceur passe `GameSettings.CreateRuntimeContext()` (`CasaEngine.Launcher/Program.cs:21`), qui prend l'instance globale (`EngineRuntimeContext.cs:55`). Les deux objets sont alors le même.
- Hypothèses : le défaut est latent tant qu'aucun hôte n'injecte d'autres réglages.

### D9 — Une clé obligatoire absente du fichier de projet donne une exception qui ne la nomme pas
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:21-23, 28-29`
- Symbole : `ProjectSettingsHelper.Load`
- Preuve :
  - `rootElement["WindowTitle"].GetString()`, de même pour `ProjectName`, `FirstScreenName`, `FirstWorldLoaded` et `GameplayDllName`, sans `?.` ;
  - les autres clés sont lues avec `?.` et une valeur par défaut (lignes 24-33) ;
  - `JsonHelper.GetString` est `return element.Value<string>();` (`JsonHelper.cs:12-15`), sans test de null.
- Faits : il manque une validation avec contexte au chargement (AGENTS.md §9.7). Le même schéma existe déjà pour les `.sprite` (D6 de `retrodoc-review-sprites.md`).
- Hypothèses : le type exact de l'exception levée par Newtonsoft sur un `JToken` null n'a pas été vérifié.

### D10 — La configuration `FINAL` ne compile pas
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:131-133, 534-536`, `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs:96-110`
- Symbole : `CasaEngineGame.ContentPath`, `ProjectSettings.DebugWidth` et voisins
- Preuve :
  - `ContentPath` n'est déclaré que sous `#if !FINAL` (lignes 131-133), mais la branche `#else` fait `ContentPath = "Content";` (ligne 535) ;
  - `DebugIsFullScreen`, `VSyncEnabled`, `DebugWidth` et `DebugHeight` ne sont déclarés que sous `#if !FINAL`, et `CasaEngineGame` les lit sans garde (lignes 200-203, 225-245, 291-294, 440-443).
- Faits : `rg FINAL` sur les `.csproj`, `.props` et `.targets` ne trouve aucune définition de ce symbole. Le chemin `FINAL` est donc mort, et il casserait le build si on le définissait.
- Hypothèses : aucune.

### D11 — Code mort dans la boucle de jeu et ses aides
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:135-136, 280-303, 523-526, 683, 695-700, 1487`, `CasaEngine/Framework/Application/GameExtension.cs:14-20, 35-46, 59-99`
- Symbole : `ProjectFile`, `Arguments`, `FrameComputed`, `LoadDisplaySettings`, `SaveDisplaySettings`, `DrawWorld` en commentaire, et dans `GameExtension` : `RemoveService`, `GetDrawableGameComponent`, `EnableAllGameComponent`, `SetEnableGameComponent`, `SetVisibleAllDrawableGameComponent`, `SetVisibleDrawableGameComponent`
- Preuve :
  - `ProjectFile` est écrit (ligne 525) et jamais lu ;
  - `rg "\.Arguments\b"` ne trouve que l'outil MCP ; `rg FrameComputed` ne trouve que la déclaration et l'appel ;
  - `rg "SaveDisplaySettings|LoadDisplaySettings"` ne trouve aucun appelant hors de `CasaEngineGame.cs` ;
  - les six aides de `GameExtension` n'ont aucun appelant hors du fichier (`rg`), sauf `RemoveGameComponent`, qui sert aux composants de dessin.
- Faits : API publique sans appelant dans le dépôt.
- Hypothèses : un projet externe les utilise peut-être (API publique).

### D12 — La texture par défaut déclare des mipmaps mais ne remplit que le premier niveau
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:602-608`
- Symbole : `CasaEngineGame.CreateDefaultTexture`
- Preuve : `new Texture2D(GraphicsDevice, 128, 128, true, SurfaceFormat.Color)`, puis `texture2D.SetData(Enumerable.Repeat(Color.Orange, texture2D.Width * texture2D.Height).ToArray())`.
- Faits : `mipmap: true`, mais un seul `SetData` de la taille du niveau 0.
- Hypothèses : les niveaux suivants ont un contenu indéfini, visible quand un échantillonneur à mipmaps lit la texture de loin. Le comportement de MonoGame n'a pas été vérifié.

### D13 — Gestionnaire d'exceptions non gérées jamais retiré, et fragile
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/CasaEngineGame.cs:179, 422-425, 896-904`
- Symbole : `CasaEngineGame` (constructeur), `HandleUnhandledExceptions`
- Preuve :
  - `AppDomain.CurrentDomain.UnhandledException += HandleUnhandledExceptions;` (ligne 179), sans désabonnement dans `Dispose` (lignes 896-904) ;
  - `Logs.WriteException((e.ExceptionObject as Exception)!);` (ligne 424), alors que `Logs.WriteException` appelle `e.ToString()` (`Logs.cs:106`).
- Faits :
  - Chaque instance de `CasaEngineGame` reste référencée par l'`AppDomain` après sa libération.
  - Un `ExceptionObject` qui n'est pas une `Exception` fait lever une `NullReferenceException` dans le gestionnaire lui-même.
- Hypothèses : l'éditeur ou les tests créent peut-être plusieurs instances par processus. Non vérifié.

### D14 — Le composant physique recrée un contexte pour un monde déjà vidé
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsSystemComponent.cs:85-101`, `CasaEngine/Framework/Scene/World/World.cs:373, 575-584`
- Symbole : `PhysicsSystemComponent.Update`
- Preuve :
  - `World.Clear` appelle `DisposePhysicsWorldContext`, qui fait `ReleaseContext(this)` (`World.cs:373, 582`) ;
  - `PhysicsSystemComponent.Update` appelle `GetOrCreateContext(world).Update(elapsedTime)` pour chaque monde d'une vue et pour le monde courant (lignes 76-87, 100) ;
  - `PhysicsDebugViewRendererComponent.cs:37-39` dit : « A view can briefly reference a world with no physics context: one that was cleared ».
- Faits : pour un monde vidé mais encore référencé, `Update` crée un `PhysicsWorld` neuf, avec un `BepuPhysicsEngine` (`PhysicsWorld.cs:24`), qui n'est pas affecté à `world.PhysicsWorld`. Il reste dans le dictionnaire jusqu'à un autre `ReleaseContext` de ce monde, ou jusqu'au `Dispose` du composant. Le chemin de D3 laisse justement un monde vidé comme monde courant.
- Hypothèses : sous `EditorPreview`, `UpdatePhysicsEngine` vaut false (`GameplayExecutionPolicy.cs:69`) et le composant ne fait rien. Le cas se produit donc en jeu ou en Play dans l'éditeur.

### D15 — Les tables par vue du debug physique ne sont jamais vidées
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:11-12, 49-50`
- Symbole : `PhysicsDebugViewRendererComponent.RenderForView`
- Preuve : `_lastPhysicsWorldNamesByViewId[view.Id] = view.World.Name;` et `_lastPhysicsObjectCountsByViewId[view.Id] = ...`, sans aucun `Remove`.
- Faits : chaque vue créée au cours d'une session ajoute une entrée, que la vue soit retirée ou non.
- Hypothèses : aucune.

### D16 — Deux méthodes du dessinateur de debug physique lèvent `NotImplementedException`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs:18-21, 48-51`
- Symbole : `PhysicsDebugDrawComponent.Draw3dText`, `PhysicsDebugDrawComponent.ReportErrorWarning`
- Preuve : `throw new NotImplementedException();` dans les deux méthodes.
- Faits : la fiche S05 relève déjà ces deux lignes comme marqueurs (`retrodoc-audit-systems.md:198-199`). Je les cite ici parce que le fichier est aussi dans le périmètre de S01.
- Hypothèses : un `IMovementObstacleProbe` ou un champ de collision qui appelle `Draw3dText` ferait planter le dessin. Je n'ai pas cherché les appelants dans S05.

### D17 — `SetWorldToLoad(World)` accepte null
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:594-605, 184-195`
- Symbole : `GameManager.SetWorldToLoad(Scene.World.World)`
- Preuve : `if (world is { IsDemoWorld: true } && RefusesDemoWorlds)` laisse passer null, puis `_isNewWorld = true;`. Au `UpdateWorld` suivant, `CurrentWorld.LoadContent(_game);` (ligne 195) s'exécute sans test de null.
- Faits : l'erreur apparaît un frame plus tard, sous la forme d'une `NullReferenceException` sans contexte. `ResumeWorld` et `RestoreWorld` font, eux, `ArgumentNullException.ThrowIfNull(world)` (lignes 683, 761).
- Hypothèses : aucune.

### D18 — `ProjectPath` vide quand le fichier de projet est donné sans dossier
- Gravité : question
- Fichier : `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:16`
- Symbole : `ProjectSettingsHelper.Load`
- Preuve : `context.ProjectPath = Path.GetDirectoryName(fileName) ?? EngineEnvironment.ResolveProjectPath(null);`.
- Faits : le repli ne couvre que null.
- Hypothèses : pour un nom de fichier sans dossier, `Path.GetDirectoryName` rend peut-être une chaîne vide et non null. Ce comportement de .NET n'a pas été vérifié pendant la session. Dans ce cas, `ProjectPath` et `EngineEnvironment.ProjectPath` seraient vides.

### D19 — Le debug physique est affiché par défaut, y compris dans le jeu
- Gravité : question
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:14`, `CasaEngine/Framework/Application/CasaEngineGame.cs:484-488`
- Symbole : `PhysicsDebugViewRendererComponent.DisplayPhysics`
- Preuve :
  - `public bool DisplayPhysics { get; set; } = true;` ;
  - `_renderPipeline.BeforeViewRender = view => { PhysicsDebugViewRendererComponent.RenderForView(view); ... }` ;
  - `Projects/SandBoxGame/SandBoxGame.cs:41` a la ligne `//PhysicsDebugViewRendererComponent.DisplayPhysics = false;` en commentaire.
- Faits : rien dans le périmètre ne met `DisplayPhysics` à false. Chaque vue pousse donc les lignes de debug du monde physique dans `Line3dRendererComponent`, à chaque frame.
- Hypothèses : je n'ai pas lu si `Line3dRendererComponent` dessine ces lignes dans le jeu. À trancher par l'auteur : voulu ou non.

### D20 — `Logs` et `FileLogger` ne sont pas protégés contre l'accès concurrent
- Gravité : question
- Fichier : `CasaEngine/Core/Logging/Logs.cs:5, 14-22, 41-44`, `CasaEngine/Core/Logging/FileLogger.cs:6, 13-17, 25-50`
- Symbole : `Logs`, `FileLogger`
- Preuve : une `List<ILogger>` statique, parcourue et modifiée sans verrou ; un `StreamWriter` partagé, sans verrou.
- Faits : rien ne sérialise les écritures.
- Hypothèses : si un thread autre que celui du jeu journalise (audio, compilation de scripts, tâches de l'éditeur), les lignes peuvent se mêler, ou le parcours peut lever une exception. Je n'ai pas cherché de journalisation hors du thread principal.

### D21 — La reprise d'un monde ne retire pas le temps qu'elle a pris
- Gravité : question
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:209, 722-750`
- Symbole : `GameManager.ApplyWorldResume`
- Preuve :
  - le chargement d'un nouveau monde se termine par `DiscardLoadTime(_game.ExecutionPolicy, _game.LoadTimeDiscard);` (ligne 209) ;
  - `ApplyWorldResume` reconstruit les vues (ligne 744) et ne l'appelle pas ;
  - ADR-0082:36 : « A world's time starts at its first frame ».
- Faits : le temps de la reprise (reconstruction des vues, ramasse-miettes des assets à la ligne 135) est rejoué par MonoGame sur le monde repris.
- Hypothèses : ADR-0293 a peut-être exclu ce cas exprès, mais je ne l'ai lu que par mots-clés.

### D22 — La vue par défaut peut prendre une caméra inactive
- Gravité : question
- Fichier : `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs:51-57`, `CasaEngine/Framework/Application/GameManager.cs:734-735`
- Symbole : `DefaultRuntimeViewBootstrapper.BootstrapViews`
- Preuve :
  - `world.Entities.Select(static entity => entity.GetComponent<CameraComponent>()).FirstOrDefault(static cameraComponent => cameraComponent != null)` : aucun test d'activité ;
  - `GameManager.cs:734` : « a bootstrapper that looks for an active camera must find the cameras of the world active ».
- Faits :
  - Le bootstrapper par défaut prend la première caméra des entités racines, active ou non.
  - `OnCameraDeactivated` ne réagit qu'à une caméra qui devient inactive (lignes 229-246). Une vue qui démarre sur une caméra déjà inactive n'est donc pas reliée à une autre (ADR-0260).
- Hypothèses : voir X2.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. `rg -i "psx|playstation|ps1|alundra|decompil"` ne renvoie rien dans `Application/` (racine, `AudioSystemComponent`, `Physics/`), `Configuration/`, `Environment/`, `Plugins/` et `Logging/`. Les seules occurrences du dossier sont dans les composants de dessin laissés de côté (S18).

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. J'ai cherché ce qui avance par frame plutôt qu'avec le temps écoulé :
- La physique avance avec le temps écoulé, multiplié par `TimeScale` (`PhysicsSystemComponent.cs:63-66`).
- L'audio avance avec `ElapsedGameTime` (`AudioSystemComponent.cs:112`).
- Le temps du monde est `unscaledElapsedTime * TimeScale` (`GameManager.cs:212-216`).
- `GameManager._frameIndex` (lignes 40, 214) est seulement transmis dans `FrameTime.FrameIndex`. Il sert aux coroutines « reprendre au frame suivant » (`CoroutineManager.cs:346, 369`), qui sont dans S07 : à revoir là-bas.
- Le décompte en frames de `LoadTimeDiscard` est écarté (point 4 de la section 4).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Parcours de rechargement écrit deux fois, et une troisième fois en plus étroit
- Fichiers et symboles :
  - A = `RefreshLoadedSprites` (deux surcharges) et `RefreshSpriteComponentTree` ;
  - B = `RefreshLoadedParticleSystems` (deux surcharges) et `RefreshParticleSystemComponentTree` ;
  - C = `RefreshLoadedStaticModelMaterials`.
- Preuve :
  - `CasaEngineGame.cs:1255-1278` et `1280-1308` : même `HashSet` de mondes visités, monde courant puis mondes des vues ;
  - `1310-1343` et `1374-1402` : même boucle `EnumerateEntities`, arbre de la racine puis `ComponentList` ;
  - `1345-1372` et `1404-1422` : même descente récursive.
  - C (`1157-1195`) ne fait ni l'un ni l'autre (D7).
- Ce qu'ils font en commun : trouver tous les composants d'un type dans tous les mondes affichés et les recharger.
- Qui appelle A : `ReloadSpriteAsset` (ligne 998). B : `ReloadParticleAsset` (ligne 972). C : `ReloadMaterialAsset` (ligne 1136). Tous trois sont appelés par l'éditeur (D6).
- Systèmes qui en dépendent : S15, S19, S12, et l'éditeur (S28).
- Piste : un seul parcours, paramétré par le type de composant et l'action. Cela corrigerait aussi D7.

### X2 — Deux façons de trouver « la caméra » d'un monde
- Fichiers et symboles : A = `DefaultRuntimeViewBootstrapper.BootstrapViews` (recherche de caméra), B = `ActiveCameraSearch.FindFirstActiveCamera`.
- Preuve :
  - A, `DefaultRuntimeViewBootstrapper.cs:51-52` : entités racines seulement, `GetComponent<CameraComponent>()`, sans test d'activité ;
  - B, `ActiveCameraSearch.cs:15-94` : parcours en profondeur des entités et de leurs enfants, de tous les `SceneComponent` de la liste, avec `IsActiveInWorld`, et sans allocation.
- Ce qu'ils font en commun : choisir la caméra qu'une vue regarde.
- Divergence : A peut rendre une caméra inactive, et ignore les caméras des entités enfants (D22).
- Qui appelle A : `GameManager.UpdateWorld` (ligne 199) et `BootstrapViewsOfTheGame` (ligne 708, reprise). Qui appelle B : `GameManager.RebindViewsOfInactiveCameras` (ligne 280).
- Systèmes qui en dépendent : S01, S03 (caméras et vues).
- Piste : le bootstrapper pourrait utiliser B avant de créer une caméra par défaut.

### X3 — `FileLogger` et `DebugLogger` sont le même journal avec deux sorties
- Fichiers et symboles : A = `FileLogger`, B = `DebugLogger`.
- Preuve : `FileLogger.cs:7-11` et `DebugLogger.cs:7-11` déclarent les mêmes cinq préfixes (`"[Trace] "` … `"[Error] "`), et les cinq méthodes `Write*` sont identiques (`FileLogger.cs:52-75`, `DebugLogger.cs:22-45`). Seuls la sortie et le format de l'heure diffèrent (`{DateTime.Now:T}` contre `yyyy-MM-dd HH:mm:ss.fff`).
- Ce qu'ils font en commun : préfixer par le niveau, terminer la ligne, horodater.
- Qui appelle A et B : `CasaEngine.Launcher/Program.cs:13-14` (`Logs.AddLogger`). Les autres hôtes n'ont pas été cherchés.
- Systèmes qui en dépendent : tous, par `Logs`.
- Piste : une base commune qui formate, avec une seule méthode de sortie.

### X4 — La copie des quatre réglages d'affichage écrite trois fois
- Fichiers et symboles : `CasaEngineGame.ApplyDisplaySettings` (deux copies) et `CasaEngineGame.LoadDisplaySettings`.
- Preuve : les mêmes quatre affectations, `DebugWidth`, `DebugHeight`, `DebugIsFullScreen`, `VSyncEnabled`, aux lignes 235-238 (contexte), 242-245 (global) et 291-294 (contexte).
- Ce qu'ils font en commun : écrire un `DisplaySettings` dans un `ProjectSettings`.
- Qui appelle : `ApplyDisplaySettings` est appelé par `FrozenFrameDemo` et `ScreenFeedbackDemo` ; `LoadDisplaySettings` n'a aucun appelant (D11).
- Systèmes qui en dépendent : S01, les démos (S33).
- Piste : une méthode `CopyTo(ProjectSettings)`. La double écriture contexte-global se rattache à D8.

### X5 — `GetGameComponent<T>` et `GetDrawableGameComponent<T>`
- Fichiers et symboles : `GameExtension.GetGameComponent<T>` (contrainte `GameComponent`), `GameExtension.GetDrawableGameComponent<T>` (contrainte `DrawableGameComponent`).
- Preuve : `GameExtension.cs:22-33` et `35-46`, même boucle sur `game.Components` avec `is T`.
- Ce qu'ils font en commun : rendre le premier composant d'un type. `DrawableGameComponent` dérive de `GameComponent`, donc le premier suffit.
- Qui appelle A : `PhysicsDebugViewRendererComponent.LoadContent` (ligne 26), `RemoveGameComponent`, `SetEnableGameComponent`, `DemosGame.cs:159`. Qui appelle B : `SetVisibleDrawableGameComponent` seulement, lui-même sans appelant (D11).
- Systèmes qui en dépendent : S01.
- Piste : garder A seul.

### 3.2 Candidats

### C1 — La boucle refait à la main l'ordre d'update et de dessin de MonoGame
- Fichiers et symboles : `CasaEngineGame.Update` (branche `UseExternalViewManagement`), `CasaEngineGame.Draw`, comparés à `Game.Update` et `Game.Draw` de MonoGame.
- Preuve :
  - `CasaEngineGame.cs:662-678` : filtre `IUpdateable { Enabled: true }`, tri par `UpdateOrder`, puis `Update` ; sinon `base.Update(gameTime)` ;
  - `CasaEngineGame.cs:720-763` : filtre `IDrawable { Visible: true }`, tri par `DrawOrder`, puis dessin en deux moitiés autour du pipeline. `base.Draw` n'est jamais appelé.
- Ce qu'ils font en commun : filtrer et trier les composants comme le fait MonoGame.
- Qui appelle : la boucle de MonoGame, et l'éditeur, qui appelle `Update` lui-même (`CasaEngineGame.cs:874-878`).
- Systèmes qui en dépendent : tous les composants de jeu.
- Piste : je n'ai pas lu les sources de MonoGame pour voir s'il garde des listes triées réutilisables. À confirmer, avec D4.

## 4. Réponses aux points de la fiche S01

1. `CasaEngineGame` (« sous-classe de `Game` … `PreviewUpdate` et `EndUpdate` ») : confirmé. `public class CasaEngineGame : Game, IObservableUpdate` (ligne 29) ; les événements sont aux lignes 38-41, levés aux lignes 628 et 681. Lu en entier, ce qui lève la limite « lu lignes 1-140 seulement ».
2. `GameManager` (« nom seul, corps non lu ; classe de base non vérifiée ») : lu en entier. `public class GameManager` (ligne 19), sans classe de base. Voir D1, D2, D3, D8, D17, D21.
3. `GameplayExecutionPolicy`, `GameplayExecutionPolicies` : lus. Ce sont quatre politiques : `Runtime`, `EditorPreview`, `EditorLivePreview` et `EditorSimulation` (lignes 41-110). Seule `Runtime` met `RefusesDemoWorlds` (ligne 56). Aucun défaut propre.
4. Soupçon PSX `LoadTimeDiscard.cs:11-13` (« dropped over two frames ») : écarté. Le décompte en frames ne fait pas avancer une feature : il vide le rattrapage de temps de MonoGame après un chargement. La décision est ADR-0082:36 (« once a world is ready … `LoadTimeDiscard` drops the elapsed time over two frames, in the runtime only »), mesurée en ADR-0082:99, 115, et rien n'y nomme la PSX.
5. `ComponentUpdateOrder`, `ComponentDrawOrder` : lus. Les valeurs ajoutées en fin d'enum (`Audio` … `ScreenFeedback`) sont commentées comme ajoutées « to keep existing enum values stable » (lignes 22-56). Aucun défaut.
6. `EngineRuntimeContext` : lu. C'est le contexte injectable ; `FromGlobals` reprend `GameSettings.ProjectSettings` (ligne 55). Voir D8.
7. `AssemblyManager` (« chargeur injectable … shadow-copy ») : confirmé. `AssemblyLoader` (ligne 14) ; l'éditeur y branche `EditorScriptAssemblyService.LoadShadowCopy` (`GameEditor.cs:403`).
8. `ScriptAssemblyHost` (« `AssemblyLoadContext` collectible ») : confirmé (ligne 22, `isCollectible: true`). Aucun défaut propre relevé.
9. `IPlugin` : lu, une seule méthode `Initialize()`.
10. `Logs` (« corps non lu ») : lu. L'usage dans `AssemblyManager.cs:26` est confirmé. Voir D20 et X3.
11. « Composants d'entité exposés : aucun » : confirmé pour la partie lue. `AudioSystemComponent : GameComponent` (ligne 20), `PhysicsSystemComponent : GameComponent` (ligne 6), `PhysicsDebugViewRendererComponent : DrawableGameComponent` (ligne 8) sont des composants de jeu MonoGame, pas des composants d'entité.
12. « Outil d'éditeur associé : rien » : à nuancer. L'éditeur appelle le rechargement à chaud de `CasaEngineGame` (D6) et branche le chargeur de `AssemblyManager`.
13. Tests (23 + 7 + 2) : le compte de 32 fichiers est confirmé par `fd -e cs` sur les trois dossiers. Ils ne sont pas relus.
14. « Fonctionnalité partielle : rien relevé » : contredit. Voir D16 (`NotImplementedException`) et D10 (configuration `FINAL`).
15. « Mentions PSX ou décompilation établies : rien » : confirmé (section 2.1).
16. Doublon candidat `AssemblyManager` / `ScriptAssemblyHost` : écarté. C'est un seul chemin à deux étages : `AssemblyManager.Load` résout le chemin, appelle le chargeur et cherche l'`IPlugin`, et le chargeur de l'éditeur passe par `ScriptAssemblyHost` (`EditorScriptAssemblyService.cs:16, 47`). Le partage de l'enregistrement est décrit et voulu : le chargeur par défaut enregistre dans `AssemblyManager`, un chargeur fourni enregistre lui-même (`AssemblyManager.cs:44-47`, ADR-0075 D5, et `EditorScriptAssemblyService.cs:48`).
17. Limites de la fiche (`Core/Logging/`, `Configuration/`, `Environment/` vus par leur nom seulement ; corps de `EngineEnvironment` ; ordre des composants ; politique ; temps de chargement) : tout est lu. `EngineEnvironment` est un chemin global modifiable plus `ResolveProjectPath` (12 lignes).
18. Marqueurs (`TODO`, `FIXME`, `HACK`) : aucun dans le périmètre (`rg`). Les deux `NotImplementedException` sont en D16.

## 5. Rattachements (P21)

- `CasaEngine/Framework/Application/Components/Physics/` (5 fichiers) : la table des systèmes le range aussi dans S05 (`retrodoc-audit-systems.md:33`), et la fiche S05 le décrit (lignes 185-187, 198-199). Il est donc compté deux fois. Ce dossier sert le moteur physique (contextes Bepu par monde, debug draw) et irait mieux dans S05 seul. D14, D15, D16 et D19 sont à reprendre là-bas.
- `AudioSystemComponent` : il ne porte que la vie du backend audio et `AudioService` (`AudioSystemComponent.cs:13-18`). Il irait mieux dans S20 (audio).
- Rechargement à chaud de `CasaEngineGame` (lignes 953-1467) et les types `MaterialHotReloadMetrics`, `ShaderHotReloadMetrics`, `SpriteHotReloadMetrics` : ils servent S12 (matériaux et shaders), S15 et S19 et ne sont appelés que par l'éditeur (D6). Le système qui les porte est à choisir par l'auteur.
- `GraphicsSettings` : seul `Renderer2DComponent.cs:143-147` le lit. Il suit donc `Renderer2DComponent`, déjà jugé mal placé par `retrodoc-review-sprites.md` §5.
- `GameSettings` : il porte aussi `PhysicsEngineSettings` (S05) et `SaveGames` (S08, ADR-0044) (`GameSettings.cs:13, 19`). Le type reste en S01, mais ce sont des points d'accès partagés.
- `FrameTime.FrameIndex` (fourni par `GameManager`) : il est consommé par les coroutines (S07).

## 6. Limites de lecture

- Non lus : `World.UpdateWorldUI`, `RenderPipeline.Render`, `ViewManager`, `InputRouter`, `Line3dRendererComponent`, le reste de `BepuPhysicsEngine`, `ProjectAudioMixer`, `ProjectAudioSettings` et `AudioService`. Les effets supposés en D2, D5 et D19 en dépendent.
- ADR-0293, ADR-0082 et ADR-0260 : seulement par mots-clés. ADR-0253 et ADR-0075 : cités d'après le code, pas relus.
- Les sources de MonoGame (ordre des composants, exception dans `Update`, `Texture2D` avec mipmaps) n'ont pas été lues : D3, D12 et C1 gardent une hypothèse.
- Les tests de `CasaEngine.Tests/Application/`, `Configuration/` et `Log/` sont comptés, pas relus. Pour D1, l'absence de test ne repose que sur `rg PendingWorldToLoad`.
- Les absences d'appelant (D6, D11, X5) sont vérifiées par `rg` seulement, pas par Serena ni par CodeGraph. Ce n'est pas une preuve absolue, surtout pour une API publique.
- Le comportement de `Path.GetDirectoryName` (D18) n'est pas vérifié.
- Aucun build, aucun test, aucun lancement, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 22 (1 bloquant, 5 majeurs, 11 mineurs, 5 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 5
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D23 à D27) : 5 (3 mineurs, 2 questions)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.2), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `fef8d7e74`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D23 — `VirtualResolution.Mode` accepte peut-être une valeur numérique
- Gravité : question (dépend du comportement de Newtonsoft et de .NET, qu'aucun test du dépôt ne prouve)
- Fichier : `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:88-89`
- Symbole : `ProjectSettingsHelper.ReadVirtualResolution`
- Preuve : `string modeName = (string)declaration["Mode"];` puis `Enum.TryParse(modeName, ignoreCase: false, out mode) && Enum.IsDefined(mode)`. Aucun test d'absence de nombre. `ReadAudioBackend`, lui, écarte les nombres exprès (`&& !int.TryParse(value, out _)`, ligne 222).
- Faits : les deux lectures d'enum du même fichier ne suivent pas la même règle. `rg` ne trouve dans `CasaEngine.Tests/Configuration` aucun test d'un `Mode` numérique.
- Hypothèses : le cast `(string)` d'un `JValue` entier renvoie peut-être `"1"`, et `Enum.TryParse` accepte peut-être une chaîne numérique. Dans ce cas, `"Mode": 1` ou `"Mode": "1"` se chargerait en `BufferedIntegerFit`, sans erreur. Je n'ai vérifié ni l'un ni l'autre.

### D24 — SandBoxGame dépend de D2 pour installer son premier monde
- Gravité : question (couplage latent : corriger D2 casserait ce sample)
- Fichier : `Projects/SandBoxGame/SandBoxGame.cs:47, 109`, `CasaEngine/Framework/Application/GameManager.cs:117-124, 603`
- Symbole : `SandBoxGame.LoadContent`, `GameManager.EndLoadContent`
- Preuve : `GameManager.SetWorldToLoad(world)` (ligne 47) vient avant `base.LoadContent()` (ligne 109). `EndLoadContent` ne demande `FirstWorldLoaded` que si `CurrentWorld == null`.
- Faits : si `SetWorldToLoad(World)` différait vraiment le changement, comme le veut ADR-0293, `EndLoadContent` verrait un monde courant nul. Il lèverait alors « FirstWorldLoaded is undefined », ou mettrait un nom en attente qui retomberait dans D1.
- Hypothèses : je n'ai pas lu le fichier de projet utilisé par SandBoxGame.

### D25 — SandBoxGame charge son monde deux fois
- Gravité : mineur (sample seulement ; un second `World.LoadContent` recrée le contexte physique et rejoue l'initialisation)
- Fichier : `Projects/SandBoxGame/SandBoxGame.cs:111`, `CasaEngine/Framework/Application/GameManager.cs:184-195, 603-604`
- Symbole : `SandBoxGame.LoadContent`, `GameManager.UpdateWorld`, `World.LoadContent(CasaEngineGame)`
- Preuve :
  - `SandBoxGame.cs:47` : `GameManager.SetWorldToLoad(world);`, qui met `_isNewWorld = true` (`GameManager.cs:604`) ;
  - `SandBoxGame.cs:111` : `world.LoadContent(this);`, après `base.LoadContent()` ;
  - au premier `UpdateWorld`, `if (_isNewWorld) { … CurrentWorld.LoadContent(_game); … CurrentWorld.BeginPlay(); }` (`GameManager.cs:184-203`).
- Faits :
  - `World.LoadContent(CasaEngineGame)` (`World.cs:562-567`) n'a aucune garde ;
  - `InitializePhysicsWorldContext` libère puis recrée le contexte physique (`World.cs:569-573`) ;
  - `LoadContent(bool)` rappelle `LoadPlayerStartupSettings`, `InternalAddEntities`, `InitializePlayerControllers` et `CreateGameplayProxy` (`World.cs:586-619`).
  - Le défaut est déjà décrit hors des revues de la rétrodocumentation (`docs/audits/analysis-component-lifecycle.md`, L52), mais il n'est dans aucun `retrodoc-review-*.md`.
- Hypothèses : je n'ai lu ni ce qu'un second `InitializePlayerControllers` ou un second `InternalAddEntities` produit sur les données de SandBoxGame, ni le fichier de projet de SandBoxGame. Le sample n'a pas été lancé.

### D26 — Un second chargement de projet garde des réglages et le catalogue du projet précédent (application et boucle de jeu)
- Gravité : mineur (seul l'éditeur, qui recharge un projet dans le même processus, voit l'effet)
- Fichier : `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:24-26, 33, 52-55, 63-67`
- Symbole : `ProjectSettingsHelper.Load`
- Preuve :
  - `projectSettings.AllowUserResizing = rootElement["AllowUserResizing"]?.GetBoolean() ?? projectSettings.AllowUserResizing;`. `IsFixedTimeStep`, `IsMouseVisible`, `ExternalToolsDirectory`, `DebugIsFullScreen`, `DebugHeight`, `DebugWidth` et `VSyncEnabled` suivent le même schéma.
  - Le même fichier écarte exprès ce schéma pour d'autres clés : « Absent means false, not "keep the previous value": otherwise opening an unmuted project right after a muted one would leave the mute on » (l. 35-36), et « never the previous project's value » (l. 39, 42, 45, 48).
  - `if (!File.Exists(assetInfoFileName)) { return; }` (l. 64-67) arrive avant `AssetCatalog.Load`, seul appel qui vide le catalogue (`AssetCatalog.cs:52`).
- Faits :
  - `GameSettings.ProjectSettings` est une instance unique (`GameSettings.cs:10`), réécrite champ par champ.
  - Un projet ouvert après un autre hérite des clés facultatives qu'il n'écrit pas.
  - Un projet sans `AssetInfos.json` garde le catalogue statique du projet précédent, et `AssetCatalog.IsLoaded` reste `true`.
  - L'éditeur appelle `Load` à chaque ouverture de projet (`CasaEngine.EditorServices/EditorProjectAuthoringService.cs:18`).
- Hypothèses : l'éditeur ne vide peut-être pas le catalogue lui-même avant `Load`. Ce point n'a pas été lu.

### D27 — Le commentaire de `SetWorldToLoad(World)` attribue le vidage à l'origine du monde remplacé, pas à la façon de le remplacer
- Gravité : mineur (commentaire seul ; le code, ADR-0253 et le guide concordent entre eux)
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:586-587`
- Symbole : `GameManager.SetWorldToLoad(Scene.World.World)` (commentaire XML)
- Preuve :
  - le commentaire dit : « Only a world loaded by name (<see cref="SetWorldToLoad(string)"/>) is cleared by the manager when it is replaced » ;
  - `UpdateWorld` fait `if (_currentWorld != null) { _currentWorld.Clear(); }` dès qu'un nom en attente s'applique (`GameManager.cs:149, 162-165`), sans regarder comment le monde courant a été installé ;
  - le commentaire de `SetWorldToLoad(string)` dit l'inverse et il est juste : « the current world is cleared first » (`GameManager.cs:561`) ;
  - ADR-0253, l. 19, dit : « `GameManager` clears the current world only when it is replaced by a world named by file ».
- Faits :
  - un monde installé par `SetWorldToLoad(World)`, puis remplacé par `SetWorldToLoad(string)`, est vidé par le manager, ce que le commentaire exclut ;
  - un monde chargé par nom, puis remplacé par `SetWorldToLoad(World)`, par `ResumeWorld` ou par `RestoreWorld`, n'est pas vidé (`GameManager.cs:602-604, 731-749, 759-768`), ce que le commentaire semble promettre.
  - Les deux commentaires XML de la même classe se contredisent.
- Hypothèses : aucune.
