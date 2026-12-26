# Tasks

Une tâche = un commit atomique et buildable, qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

**Builds** : `dotnet build CasaEngine.MonoGame.sln` (« jeu ») et `dotnet build CasaEngine.Editor.MonoGame.sln` (« éditeur »). **Tests** : ciblés, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`, selon les règles d'`AGENTS.md` §6. Les tests qui touchent les réglages globaux ou vérifient un déchargement portent `[Collection(ProjectEnvironmentCollection.Name)]`.

## Lots et parallélisme

| Lot | Contenu | Peut commencer après |
|---|---|---|
| 1 Runtime | manifeste, plan, contexte, gestionnaire, schémas et loaders | tout de suite (1.1 et 1.6) ; 1.2 finit après E4 4.1 ; 1.7 après E4 1.5 |
| 2 Contrat et registres | bibliothèque, registres, adaptateurs | 1.1 |
| 3 Services d'édition | manifeste éditeur, copie fantôme, compilation, rechargement | 1.3 |
| 4 Intégration dans l'éditeur | `GameEditor` | 2.3 et 3.1 ; 4.4 attend aussi E3 D.1 |
| 5 Sample | plugin minimal, preuve de livraison | 2.1 |
| 6 Documents | ADR, guides, tutoriel | tout de suite (6.1) |

| Vague | Tâches qui peuvent tourner en parallèle | Attend |
|---|---|---|
| A | 1.1 ; 1.6 ; 6.1 | rien |
| B | 1.2 (commit après E4 4.1) ; 1.4 ; 2.1 | 1.1 |
| C | 1.3 (après 1.2) ; 2.2 et 5.1 (après 2.1) | vague B |
| D | 1.5 (après 1.3 et 1.4) ; 3.2 (après 1.3) ; 2.3, 2.4 (après 2.2) ; 2.5 (après 2.2 et E3 A.1) | vague C |
| E | 3.1 et 5.2 (après 1.5 ; 5.2 aussi après 5.1) ; 1.7 (après 1.5, 1.6 et E4 1.1, 1.4, 1.5) | vague D |
| F | 4.1 (après 2.3 et 3.1) ; 3.3 (après 1.7, 3.1 et 3.2) | vague E |
| G | 4.2 (après 4.1 et 2.4), puis 4.3 (après 4.2 et 3.3), puis 5.3 (après 4.3 et 5.2) et 4.4 (après 4.3 et E3 D.1) en parallèle | vague F |
| H | 6.2, puis 6.3, puis 6.4 | 5.3, 2.5 et 4.4 |
| autres changements | E3 E.2 et E.3, puis E4 5.3 à 5.5, sur `GameEditor.cs` | 4.4 |

Chemin le plus long : 1.1, 1.2, 1.3, 1.5, 3.1, 4.1, 4.2, 4.3, 5.3, 6.2, 6.3, 6.4. Un second chemin est presque aussi long : E4 1.1 à 1.5, puis 1.7, 3.3, 4.3 ; commencer E4 1.1 en même temps que 1.1. De E4, ce changement n'attend que 1.1 à 1.5 et 4.1, et de E3 que A.1 et D.1. Aucune de ces tâches n'attend ce changement : il n'y a pas de cycle.

E1 = `add-spline-asset`, E3 = `add-viewport-component-handles`, E4 = `add-game-lifecycle-and-full-play`.

Avant tout build dans un worktree neuf : les sous-modules `MGUI` et `NvgSharp` doivent être récupérés.

**Première tâche à lancer : 1.1.** 1.6 et 6.1 peuvent partir en même temps. Ensuite, 1.2, 1.4 et 2.1 sont parallèles.

Fichiers partagés : `tasks.md` (chaque tâche ne modifie que ses lignes). Chaque autre fichier commun a un seul propriétaire par vague : `GameEditor.cs` et `GameEditor.Plugins.cs` pour le lot 4, qui est séquentiel ; `CasaEngine.Editor.MonoGame.sln` pour 2.1 puis 5.1. Entre changements, l'ordre est celui du tableau de la décision 11. 1.6 et E1 3.1 modifient tous deux `AssetLoaderRegistry.cs` : l'une après l'autre, dans l'ordre voulu, jamais ensemble.

**Pour `run-the-game-from-the-editor`, tâche 3.3** : elle attend 1.6, 1.7, 3.3 et 4.3 de ce changement. 4.4 n'est pas nécessaire.

## 1. Runtime

- [x] ✅ 1.1 Ajouter `PluginRegistrationScope`, `IPluginWithShutdown` et les membres additifs de `PluginContext`. `AssemblyManager.ReleaseRegistrations()` défait la portée du plugin précédent, et `Load` l'appelle avant tout (design, décisions 2 et 3).
  - Dépend de : rien.
  - Fichiers : `CasaEngine/Engine/Plugins/{PluginRegistrationScope,IPluginWithShutdown,PluginContext,AssemblyManager}.cs`, `CasaEngine.Tests/Plugins/PluginRegistrationScopeTests.cs`.
  - Validation : ordre inverse, une seule fois, suite malgré une exception ; `AssemblyManagerRegistrationTests` et `LaunchArgumentsTests` verts sans modification ; builds jeu et éditeur.
  - Commit : `feat(plugins): add registration scopes and optional plugin shutdown`
  > Validation (2026-12-23) : builds jeu et éditeur sans erreur ; `PluginRegistrationScopeTests`, `AssemblyManagerRegistrationTests` et `LaunchArgumentsTests` : 20 réussis, les deux derniers sans modification. `Shutdown` est ajouté à la portée après `Initialize`, donc il passe avant les autres entrées. Un ajout à une portée déjà défaite est défait tout de suite, puis refusé.
- [x] ✅ 1.2 Lire le manifeste `.casaplugin` et la clé `Plugins` du projet, l'enregistrer, et vider la liste à la création d'un projet (décision 1).
  - Dépend de : 1.1, et de E4 4.1 pour `ProjectSettings.cs` et `ProjectSettingsHelper.cs`. Si E4 4.1 n'est pas intégrée, commencer par les autres fichiers ; le commit attend.
  - Fichiers : `CasaEngine/Engine/Plugins/{ProjectPluginReference,PluginManifest,PluginModuleDescriptor,PluginManifestReader}.cs`, `ProjectSettings.cs`, `ProjectSettingsHelper.cs` (lecture et écriture), `Constants.cs`, `CasaEngine.EditorServices/EditorProjectAuthoringService.cs` (`CreateProject`), `CasaEngine.Tests/Plugins/PluginManifestReaderTests.cs`, `CasaEngine.Tests/Configuration/ProjectSettingsPluginsTests.cs`.
  - Validation : aller-retour, clé `GameInstanceClass` d'E4 conservée ; même texte écrit qu'avant pour un projet sans plugin ; liste vidée par un projet suivant et par un nouveau projet ; une erreur testée par règle de format ; builds jeu et éditeur.
  - Commit : `feat(plugins): read plugin manifests and the project plugin list`
  > Validation (2026-12-23) : branche d'E4 fusionnée (4.1 terminée) ; builds jeu et éditeur sans erreur ; `PluginManifestReaderTests`, `ProjectSettingsPluginsTests`, tests `Configuration` et `EditorProjectAuthoringServiceTests` verts. Le lecteur runtime sait seulement que la section `Editor` existe ; la règle des dossiers distincts est donc contrôlée par le lecteur éditeur, en 3.1.
- [x] ✅ 1.3 Calculer le plan de chargement : tri stable, dépendances, cycles, doublons (décision 4). Logique pure.
  - Dépend de : 1.2.
  - Fichiers : `CasaEngine/Engine/Plugins/PluginLoadPlan.cs`, `CasaEngine.Tests/Plugins/PluginLoadPlanTests.cs`.
  - Validation : ordre du projet à égalité, dépendance listée après, dépendance absente ou désactivée, échec en chaîne, cycle de deux et de trois, `Id` en double sans casse ; build jeu.
  - Commit : `feat(plugins): compute a deterministic plugin load plan`
  > Validation (2026-12-23) : `PluginLoadPlanTests` vert (ordre, chaîne, cycles d'un, deux et trois plugins, `Id` en double) ; build jeu sans erreur. Fichier ajouté : `PluginFailure.cs` (étape et cause, décision 6).
- [x] ✅ 1.4 Ajouter `PluginAssemblyHost`, contexte unique pour plusieurs modules (décision 5), et le compilateur de plugins de test. `ScriptAssemblyHost` ne change pas.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine/Engine/Plugins/PluginAssemblyHost.cs`, `CasaEngine.Tests/Plugins/{PluginAssemblyHostTests,PluginTestCompiler}.cs`.
  - Validation : type partagé entre deux modules ; copie de `CasaEngine.dll` ignorée ; copie d'un assembly de l'hôte pas encore chargé ignorée ; dépendance privée trouvée ; versions incompatibles refusées avec les deux versions ; déchargement vérifié ; `ScriptAssemblyHostTests` vert ; build jeu.
  - Commit : `feat(plugins): host several plugin modules in one load context`
  > Validation (2026-12-23) : `PluginAssemblyHostTests` et `ScriptAssemblyHostTests` : 12 réussis ; build jeu sans erreur. Les dépendances privées sont chargées avec leur module, car `AssemblyLoadContext.Load` ne dit pas qui demande. Le contexte oublie ses assemblies avant `Unload` : sinon il ne se décharge jamais (constaté par ces tests).
- [x] ✅ 1.5 Ajouter `PluginManager`, `LoadedPlugin`, `PluginLoadException` et `GameSettings.PluginManager`, et y aiguiller `ProjectSettingsHelper.Load` quand un plugin est activé. `Load` commence par `AssemblyManager.ReleaseRegistrations()` (décisions 3, 4 et 6).
  - Dépend de : 1.3, 1.4.
  - Fichiers : `CasaEngine/Engine/Plugins/{PluginManager,LoadedPlugin,PluginLoadException}.cs`, `GameSettings.cs`, `ProjectSettingsHelper.cs` (appel), `CasaEngine.Tests/Plugins/PluginManagerTests.cs`.
  - Validation : chaque ligne du tableau d'erreurs qui concerne le runtime ; politiques `Throw` et `Continue` ; DLL de gameplay chargée en dernier avec les types d'un plugin ; arrêt en ordre inverse ; module sans DLL éditeur chargé sans message ; projet à `GameplayDllName` seul qui ne passe pas par le gestionnaire ; collision de noms signalée ; référence vers un plugin non déclaré refusée ; tests `Scripting` et `Configuration` verts ; builds jeu et éditeur ; lancement de `Projects/WalkMeshSample` par le launcher.
  - Commit : `feat(plugins): load project plugins at startup`
  > Validation (2026-12-23) : builds jeu et éditeur sans erreur ; tests `Plugins`, `Scripting` et `Configuration` : 250 réussis ; `Projects/WalkMeshSample` lancé 12 s par le launcher, script démarré, fermeture propre, réglages du joueur inchangés (SHA-1). Fichiers en plus : `PluginAssemblyReferences.cs` (références lues sans charger l'assembly), `PluginTestProject.cs`, `ElementFactory.cs` (recherche par nom simple, pour l'avertissement de collision) et `AssemblyManager.cs`.

- [x] ✅ 1.6 Rendre retirables un schéma typé, un loader et leurs assets en cache : retraits internes, bail gardé par chaque `AssetHandle`, `JsonSerializerOptions` propres à chaque schéma, liste interne des types de loaders du moteur. Garder le zéro négatif à la lecture et à l'écriture. Ajouter `IPluginAssetRegistry` et `HostAssetRegistry` (décision 12). Aucune signature publique existante ne change.
  - Dépend de : rien. Pas en même temps que E1 3.1 (`AssetLoaderRegistry.cs`).
  - Fichiers : `CasaEngine/Framework/Assets/{AssetContentManager,AssetHandle,AssetLoaderRegistry}.cs`, `CasaEngine/Framework/Assets/Data/TypedDataSchemaRegistry.cs`, `CasaEngine/Engine/Plugins/{IPluginAssetRegistry,HostAssetRegistry}.cs`, `CasaEngine.EditorServices/TypedDataAssetSerializer.cs`, `CasaEngine.Tests/Assets/{AssetRegistrationWithdrawalTests,TypedDataNegativeZeroTests,HostAssetRegistryTests}.cs`.
  - Validation : même clé réinscrite après retrait, pour un schéma et pour un loader ; asset libre libéré une fois ; asset tenu retiré du cache, non libéré, identifiant rendu à l'appelant ; ancienne prise rendue sans effet sur le nouvel asset ; autres assets intacts ; assembly déchargeable collecté après lecture, écriture par `TypedDataAssetSerializer` et retrait d'un schéma ; zéro négatif comparé bit à bit, `float` et `double`, pour `-0`, `-0.0` et `-0e0`, dans un champ et dans un tableau : lecture, `Create`, `WithData` (de `0.0` à `-0.0` et l'inverse), puis sauvegarde sur disque et relecture ; zéro positif et `-0` dans un champ entier inchangés ; même fonction d'inscription appelée par `HostAssetRegistry` avant et après l'inscription des loaders du moteur, clé en double et type du moteur refusés ; `TypedDataAssetTests` et `AssetContentManagerHandleTests` verts sans modification ; builds jeu et éditeur. Contexte retenu par `System.Text.Json` malgré cela : ⚠️, question, arrêt.
  - Commit : `feat(assets): withdraw typed data registrations and keep negative zero`
  > Bloquée (2026-12-23) sur un seul critère : l'assembly déchargeable n'est pas collecté tout de suite après le retrait d'un schéma. Le reste est livré et vérifié : builds jeu et éditeur sans erreur ; 66 tests réussis, 1 ignoré (`ACollectibleAssembly_IsCollected_AfterItsSchemaWasReadWrittenAndWithdrawn`, en échec sans cela) ; `TypedDataAssetTests` et `AssetContentManagerHandleTests` verts sans modification.
  >
  > Mesuré à part, .NET 9.0.23, programme de vingt lignes : avec l'instance d'options par défaut, le contexte n'est jamais collecté. Avec des options par schéma, il ne l'est pas non plus tout de suite, mais il l'est après une pause de 1,3 s suivie d'un autre usage de `JsonSerializer`. Cause probable, déduite de ces délais : un cache statique interne d'accesseurs de `System.Text.Json`, dont les entrées expirent mais ne sont retirées qu'à l'usage suivant.
  >
  > **Question** : que faire de ce cache ? (a) *Recommandé* : au déchargement, si le contexte vit encore, attendre l'expiration (environ 1 s), faire un petit usage de `JsonSerializer` sur un type du moteur, puis vérifier de nouveau ; cela dépend d'un comportement non documenté, mais un échec ne donne que l'avertissement actuel. (b) Accepter et documenter : l'ancien contexte est rendu plus tard, avec un avertissement possible. (c) Écrire un résolveur sans ce cache : plus de code, risque sur le contrat JSON des schémas.
  >
  > Correction du plan : `-0.0` et `-0e0` dans un champ entier étaient déjà refusés par `System.Text.Json` et le restent ; seul `-0` y est lu `0`. La liste des types de loaders du moteur est lue sur l'inscription elle-même, donc un loader ajouté par un autre changement y entre sans autre modification.
  >
  > Résolue (2026-12-23) : option (a), décision technique de l'orchestrateur, pas de l'auteur, dans les limites écrites dans `design.md` (décision 12, « Cache JSON »). `ScriptAssemblyHost.Unload` appelle `TypedDataTypeRelease` seulement si un schéma d'un assembly déchargeable a été retiré et que le contexte vit encore ; ce fichier change donc, contrairement à 1.4. Le test de collecte n'est plus ignoré et réussit. Builds jeu et éditeur sans erreur ; 63 tests ciblés réussis, 0 ignoré.
- [x] ✅ 1.7 Ajouter `PluginAssetRegistrations`, `PluginContext.Assets` et `GameSettings.PluginAssets`. `CasaEngineGame` attache son gestionnaire juste après l'inscription des loaders, et le détache dans `Dispose` (décision 12).
  - Dépend de : 1.5, 1.6, et de E4 1.1, 1.4 et 1.5 (`CasaEngineGame.cs`).
  - Fichiers : `CasaEngine/Engine/Plugins/{PluginAssetRegistrations,PluginContext}.cs`, `GameSettings.cs`, `CasaEngineGame.cs`, `CasaEngine.Tests/Plugins/PluginAssetRegistrationTests.cs`.
  - Validation : déclaration avant l'attache puis appliquée ; déclaration après l'attache appliquée tout de suite ; doublon entre plugins, avec le moteur et avec une inscription directe de l'hôte refusé avec les noms ; même fonction d'inscription appelée par un plugin et par un hôte direct : même document lu ; retrait à l'arrêt et après un `Initialize` en échec ; avertissement qui nomme le plugin et l'asset tenu ; projet à `GameplayDllName` seul rechargé deux fois avec le même schéma, par `EditorScriptReloadCoordinator`, ancien contexte déchargé ; `LaunchArgumentsTests` vert sans modification ; builds jeu et éditeur ; lancement de `Projects/WalkMeshSample` par le launcher.
  - Commit : `feat(plugins): let plugins register typed data schemas and asset loaders`
  > Validation (2026-12-23) : E4 fusionnée (1.1, 1.4 et 1.5 terminées) ; builds jeu et éditeur sans erreur ; `PluginAssetRegistrationTests`, `LaunchArgumentsTests` (sans modification), `HostAssetRegistryTests`, `AssetRegistrationWithdrawalTests`, `PluginManagerTests` et tests `Scripting` : 147 réussis, dont trois compilations réelles de la même DLL de gameplay avec le même schéma, ancien contexte déchargé à chaque fois ; `Projects/WalkMeshSample` lancé 12 s par le launcher, réglages du joueur inchangés. Le retrait dans `EditorScriptAssemblyService.Unload` passe dans sa propre méthode : en Debug, un temporaire retenait l'assembly pendant la vérification. Trouvé hors tâche : un test d'E4 (`GameInstanceLifecycleTests`) retire l'assembly de tests d'`ElementFactory` et fait échouer trois `ScriptTypeResolutionTests` exécutés après lui ; signalé, non corrigé ici.

- [x] ✅ 1.8 Corriger le retrait d'un schéma ou d'un loader (relecture indépendante de 1.6) : ne libérer que les assets des types retirés, et retirer l'inscription même si un `Dispose` échoue.
  - Dépend de : 1.6. À faire avant 4.3.
  - Fichiers : `CasaEngine/Framework/Assets/AssetContentManager.cs`, `CasaEngine.Tests/Assets/AssetRegistrationWithdrawalTests.cs`, `design.md`.
  - Validation : asset étranger en attente intact ; échec d'un `Dispose` écrit au journal avec l'identifiant, les autres assets libérés, la même clé réinscrite.
  - Commit : `fix(assets): free only the withdrawn assets when a plugin stops`
  > Validation (2026-12-23) : tests écrits d'abord et rouges ; après correction, 68 tests verts (`AssetRegistrationWithdrawal`, `TypedData*`, `PluginAsset*`) ; build des tests sans erreur.

- [x] ✅ 1.9 Garder le littéral d'un réel quand sa forme décimale se relit avec d'autres bits (relecture indépendante de 1.6).
  - Dépend de : 1.6.
  - Fichiers : `CasaEngine/Framework/Assets/Data/TypedDataSchemaRegistry.cs`, `CasaEngine.Tests/Assets/TypedDataNegativeZeroTests.cs`, `design.md`, `specs/typed-data-numbers/spec.md`.
  - Validation : `-2.738427007729792E+19` relu avec les mêmes bits, en mémoire et par le disque ; 20 000 `double` et 20 000 `float` tirés au hasard relus sans écart.
  - Commit : `fix(assets): keep every bit of a real in typed data`
  > Validation (2026-12-23) : test de la valeur citée écrit d'abord et rouge (un bit d'écart) ; vert après correction, avec les 68 tests de 1.8.

## 2. Contrat et registres d'éditeur

- [x] ✅ 2.1 Créer `CasaEngine.Editor.Extensibility` avec les interfaces et les descriptions de la décision 7, l'ajouter à la solution éditeur, à `CasaEngine.Editor` et aux tests. Sans la façade des poignées, ajoutée en 2.5.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine.Editor.Extensibility/**`, `CasaEngine.Editor.MonoGame.sln`, `CasaEngine.Editor/CasaEngine.Editor.csproj`, `CasaEngine.Tests/CasaEngine.Tests.csproj`, `CasaEngine.Tests/Plugins/EditorExtensibilityContractTests.cs`.
  - Validation : test qui vérifie que l'assembly ne référence pas `CasaEngine.Editor` ; documentation XML sur chaque type public ; build éditeur.
  - Commit : `feat(editor): add the editor extensibility contract assembly`
  > Validation (2026-12-23) : build éditeur sans erreur ; `EditorExtensibilityContractTests` vert (pas de référence à `CasaEngine.Editor`, résumé XML sur chaque type public, plugin activé par un hôte factice sans fenêtre). `OpenEditor` reçoit un `IAssetEditorContext` (chemin et historique du document), pour donner au document son propre historique.
- [x] ✅ 2.2 Implémenter les registres d'éditeurs de composants, de panneaux, de menus et de types d'assets, et la façade par plugin : refus des doublons, recherche du type le plus proche, préfixe des panneaux, retrait par portée.
  - Dépend de : 2.1.
  - Fichiers : `CasaEngine.Editor/Extensibility/Registries/**`, `CasaEngine.Tests/Plugins/EditorExtensionRegistriesTests.cs`.
  - Validation : une exigence de la spec `editor-extensions` par registre ; un plugin qui ne nettoie rien ne laisse aucun élément ; build éditeur.
  - Commit : `feat(editor): add the editor extension registries`
  > Validation (2026-12-23) : build éditeur sans erreur ; `EditorExtensionRegistriesTests` vert. Une extension est refusée si elle est dans `Constants.FileNameExtensions` ou dans la table de `ContentItem` (petit accès interne ajouté).
- [x] ✅ 2.3 Brancher les éditeurs de composants : adaptateur sur `ComponentEditorBase`, choix par distance, repli générique.
  - Dépend de : 2.2.
  - Fichiers : `CasaEngine.Editor/Extensibility/PluginComponentEditor.cs`, `Controls/ComponentEditors/ComponentEditorRegistry.cs`, `CasaEngine.Tests/Editor/Inspector/PluginComponentEditorTests.cs`.
  - Validation : `ComponentEditorInspectorTests` vert sans modification ; priorité, annulation et repli testés ; build éditeur.
  - Commit : `feat(editor): let plugins register component editors`
  > Validation (2026-12-23) : build éditeur sans erreur ; tests `Editor.Inspector` verts, dont `ComponentEditorInspectorTests` sans modification ; priorité, annulation et repli testés. `ComponentEditorBase.BuildTree` devient virtuelle : le repli repart d'un arbre neuf, sans les sections déjà ajoutées par le plugin en échec. Limite : l'éditeur d'un plugin remplace toutes les sections, donc aussi `Transform` pour un composant de scène.
- [x] ✅ 2.4 Brancher les types d'assets dans le content browser : nom, icône générique, filtre, création dans un dossier.
  - Dépend de : 2.2.
  - Fichiers : `CasaEngine.Editor/ContentBrowser/Models/{ContentItemType,ContentItem}.cs`, `ContentBrowser/ContentItemDisplay.cs`, `Controls/ContentBrowserPanel.cs`, `CasaEngine.Tests/ContentBrowser/PluginAssetTypeTests.cs`.
  - Validation : type et nom d'une extension de plugin ; retour à `Unknown` après retrait ; extension intégrée refusée ; tests `ContentBrowser` verts ; build éditeur.
  - Commit : `feat(editor): show plugin asset types in the content browser`
  > Validation (2026-12-23) : build éditeur sans erreur ; `PluginAssetTypeTests` et tests `ContentBrowser` verts. Fichier en plus : `ContentBrowser/PluginAssetCreation.cs`. Filtre : le content browser n'a pas de filtre par type ; la recherche et les extensions exclues s'appliquent aux assets de plugin (testé). La création par un plugin n'entre pas dans l'historique.
- [x] ✅ 2.5 Ajouter la façade `IViewportHandleProviderRegistry` sur `ViewportHandleProviderRegistry.Current`, avec retrait par la portée du plugin.
  - Dépend de : 2.2, et de la tâche A.1 de `add-viewport-component-handles`. Aucune autre tâche ne l'attend, sauf 6.2 et 6.4.
  - Fichiers : `CasaEngine.Editor.Extensibility/{IViewportHandleProviderRegistry,IEditorPluginContext}.cs`, `CasaEngine.Editor/Extensibility/Registries/` (façade du plugin), `CasaEngine.Tests/Plugins/PluginViewportHandleRegistrationTests.cs`.
  - Validation : fournisseur trouvé après l'enregistrement, absent après la désactivation ; build éditeur.
  - Commit : `feat(editor): let plugins register viewport handle providers`
  > build éditeur sans erreur ; 302 tests verts (`Plugins`, `ViewportHandle*`). Le fournisseur d'un plugin est trouvé tant que le plugin est actif, absent ensuite, et le type redevient libre ; un second plugin pour le même type est refusé.

- [x] ✅ 2.6 Lire les types de composants des commandes distantes à chaque appel, par `ElementFactory.GetDerivedTypesFrom<EntityComponent>()`, au lieu d'une table calculée une seule fois. Tâche ajoutée le 2026-12-23 : trouvée en vérifiant 1.6. La table actuelle retient l'ancien contexte et rend l'ancien type après un rechargement.
  - Dépend de : rien. Avant 4.3.
  - Fichiers : `CasaEngine.Editor/Runtime/EditorWorldOperations.cs`, `CasaEngine.Tests/Editor/EditorWorldOperationsComponentTypesTests.cs`.
  - Validation : même ensemble qu'avant sans plugin ; nom résolu vers le nouveau type après un rechargement ; ancien contexte collecté ; build éditeur.
  - Commit : `fix(editor): resolve remote component types after a script reload`
  > Validation (2026-12-23) : builds jeu et éditeur sans erreur ; ensemble et ordre identiques à l'ancienne règle sans plugin, nom rendu avec le nouveau type après un rechargement, ancien contexte collecté ; tests `Editor.Remote` et `EditorWorldOperations` verts. Aucune modification de ce fichier par E3 à cette date.

## 3. Services d'édition

- [x] ✅ 3.1 Lire la section `Editor`, valider les références interdites, et charger les modules par copie fantôme du dossier entier, y compris les modules éditeur dans le contexte du gestionnaire (décisions 5, 8 et 10). `ClearProject` arrête les plugins et appelle `AssemblyManager.ReleaseRegistrations()` ; entrer dans un projet à plugins décharge `EditorScriptAssemblyService`.
  - Dépend de : 1.5.
  - Fichiers : `CasaEngine.EditorServices/Plugins/{EditorPluginManifest,PluginReferenceValidator,EditorPluginModuleLoader}.cs`, `EditorProjectAuthoringService.cs`, `CasaEngine.Tests/Plugins/EditorPluginModuleLoaderTests.cs`.
  - Validation : DLL d'origine remplaçable pendant le chargement ; dépendance privée trouvée ; dépendance inversée refusée avec le nom ; avertissement pour une référence à `CasaEngine.Editor` ; passages entre projet à DLL unique et projet à plugins dans les deux sens ; build éditeur.
  - Commit : `feat(plugins): load editor modules from shadow copies`
  > Validation (2026-12-23) : build éditeur sans erreur ; `EditorPluginModuleLoaderTests` vert, tests `Plugins`, `Scripting`, `ContentBrowser` et `EditorProjectAuthoringServiceTests` : 252 réussis. L'ancienne DLL de gameplay est déchargée par un appel interne du gestionnaire juste avant le chargement des plugins (`PluginManager.Loading`), pour qu'aucun de ses types ne masque ceux des plugins. La DLL de gameplay, posée à la racine du projet, est copiée seule avec son `.pdb` et son `.deps.json`, comme aujourd'hui.
- [x] ✅ 3.2 Compiler tous les modules dans l'ordre, chacun dans son dossier, puis copier en une fois ; détecter les modules périmés ; écrire `CasaEngine.EnginePath.props` (décision 9).
  - Dépend de : 1.3.
  - Fichiers : `CasaEngine.EditorServices/Plugins/{EditorPluginBuildService,PluginBuildResult}.cs`, `CasaEngine.Tests/Plugins/EditorPluginBuildServiceTests.cs`.
  - Validation : étape de compilation injectée pour tester l'ordre, l'arrêt au premier échec et l'absence de copie ; un test avec un vrai `dotnet build` de deux modules liés, sur le modèle d'`EditorScriptBuildServiceTests` ; assemblies du moteur exclus de la copie ; build éditeur.
  - Commit : `feat(plugins): build every plugin module before installing any`
  > Validation (2026-12-23) : build éditeur sans erreur ; `EditorPluginBuildServiceTests` vert, dont un vrai `dotnet build` de deux modules liés, puis chargés ; tests `Plugins` et `Scripting` : 217 réussis. Chaque compilation garde le sous-dossier daté d'`EditorScriptBuildService` sous `<Id>/<Runtime|Editor>/`. La copie exclut aussi les autres modules du projet. Pour un module runtime, « assemblies du moteur » veut dire ceux que `CasaEngine.dll` référence, et non tout ce que l'éditeur fournit : le launcher en a moins. Règle de date extraite dans `EditorScriptReloadCoordinator.HasSourceNewerThan`, sans changement.
- [x] ✅ 3.3 Ajouter le coordinateur de rechargement : liste de contrôles de refus fournie par l'appelant, compilation, préparation par l'éditeur, arrêt, déchargement vérifié, chargement (décision 8).
  - Dépend de : 1.7, 3.1, 3.2.
  - Fichiers : `CasaEngine.EditorServices/Plugins/EditorPluginReloadCoordinator.cs`, `CasaEngine.Tests/Plugins/EditorPluginReloadCoordinatorTests.cs`.
  - Validation : ordre des étapes ; compilation en échec sans déchargement ; refus avant compilation, avec tous les noms, par des contrôles factices ; abonnement statique non doublé après rechargement ; deux rechargements d'un plugin qui déclare un schéma et un loader, document en cache relu avec le nouveau type et ancien contexte déchargé ; valeur d'un composant conservée ; `EditorScriptReloadCoordinatorTests` vert ; build éditeur.
  - Commit : `feat(plugins): reload all plugins together`
  > Validation (2026-12-23) : build éditeur sans erreur ; 123 tests verts (`Plugins`, `EditorScript*`), dont ordre des étapes, échec de compilation sans déchargement, refus avant compilation avec tous les noms, abonnement statique non doublé, deux rechargements d'un plugin avec schéma, loader et composant (ancien code déchargé, document relu, valeur du composant gardée).

## 4. Intégration dans l'éditeur

- [x] ✅ 4.1 Activer les modules éditeur au chargement du projet et les désactiver à sa fermeture ; brancher les panneaux, `Windows` et `Tools` ; poser la politique `Continue`. Ajouter dans `GameEditor.cs` tous les appels d'une ligne du changement, y compris ceux de 4.2 et 4.3 (décision 11).
  - Dépend de : 2.3, 3.1.
  - Fichiers : `CasaEngine.Editor/GameEditor.cs`, `GameEditor.Plugins.cs`, `Extensibility/{EditorPluginHost,EditorSession,EditorHistoryAdapter}.cs`, `Workspaces/EditorPanelRegistry.cs`, `CasaEngine.Tests/Plugins/EditorPluginHostTests.cs`.
  - Validation : hôte testé sans fenêtre (ordre, échec isolé, retrait complet) ; à l'écran, un projet sans plugin a les mêmes menus et la même disposition ; panneau ouvert, disposition enregistrée et relue ; panneau d'un plugin désactivé indisponible ; build éditeur.
  - Commit : `feat(editor): activate project editor plugins`
  > Validation (2026-12-23) : build éditeur sans erreur ; 146 tests verts (`Plugins`, `MaterialEditorWorkspace`, `ModifiedDocuments`) ; à l'écran, avec un plugin d'essai hors dépôt piloté par `--remote` : entrée dans `Windows`, sous-menu dans `Tools` (commande désactivée grisée, commande en échec journalisée), panneau ouvert, disposition enregistrée puis relue, panneau indisponible une fois le plugin désactivé ; `Projects/EmptyProject` garde ses six panneaux et ses menus. Précisions : le contenu d'un panneau de plugin est posé dans un élément de l'éditeur (`Extensibility/PluginPanelViews.cs`), donc un panneau garde sa place pendant un rechargement ; à la sortie de l'éditeur, les plugins sont arrêtés sans attendre la collecte de leur code (`PluginManager.StopForExit`).
- [x] ✅ 4.2 Ouvrir les documents d'assets des plugins : route après les routes intégrées, onglet, inspecteur, historique `PluginAsset`, questions d'enregistrement, fermeture.
  - Dépend de : 4.1, 2.4.
  - Fichiers : `CasaEngine.Editor/GameEditor.Plugins.cs`, `Extensibility/PluginAssetDocumentPanel.cs`, `History/{EditorHistoryContext,EditorHistoryContextKind}.cs`, `EditorDocumentKind.cs`, `CasaEngine.Tests/Plugins/PluginAssetDocumentTests.cs`.
  - Validation : modifié, enregistré, fermé, annulé ; `ModifiedDocumentsTests` et `AssetDocumentHistoryContextTests` verts ; build éditeur.
  - Commit : `feat(editor): open plugin asset documents`
  > Validation (2026-12-23) : build éditeur sans erreur ; 179 tests verts (`Plugins`, `ModifiedDocuments`, contextes d'historique) ; à l'écran, plugin d'essai : document ouvert dans un onglet avec son inspecteur, titre marqué `*` après une modification, annulation et rétablissement par le menu `Edit`, écriture par l'enregistrement du projet. Non vu à l'écran : la question d'enregistrement elle-même ; ses données sont testées (`EditorSavableDocument`). Précision : l'état modifié est celui que donne le document, seul à connaître son fichier ; un document qui ne répond pas compte comme modifié.
- [x] ✅ 4.3 Brancher `Build Scripts` et Play sur le rechargement des plugins, vider tous les historiques, rouvrir les panneaux, et fournir le contrôle de refus des documents de plugin modifiés. Au départ de Play, recharger avant la copie du monde (décision 8). Un projet à DLL unique garde son chemin.
  - Dépend de : 4.2, 3.3.
  - Fichiers : `CasaEngine.Editor/GameEditor.Plugins.cs`, `Extensibility/PluginPanelViews.cs`, `History/EditorHistoryService.cs`, `Controls/ContentBrowserPanel.cs`, `CasaEngine/Engine/Plugins/PluginAssemblyHost.cs` (texte de l'avertissement), `CasaEngine.Tests/Plugins/EditorPluginUnloadTests.cs`.
  - Validation : test de déchargement du contexte après l'usage réel d'un panneau, d'un éditeur de composant et d'un menu ; document de plugin modifié : refus qui le nomme ; au départ de Play, avec la session actuelle : rechargement, puis copie du monde, puis session, et Play annulé si le rechargement est refusé (l'abandon du geste vient d'E3 E.3, et l'ordre complet est testé par E4 5.3) ; à l'écran, trois rechargements de suite sans avertissement ni élément en double ; mesure avec un `.entity` ouvert, résultat écrit ici ; un projet à `GameplayDllName` seul se recompile comme avant ; build éditeur. Un cache trouvé dans MGUI : ⚠️, question, arrêt.
  - Commit : `feat(editor): rebuild and reload project plugins`
  > build éditeur sans erreur ; 159 tests verts (`Plugins`, types de composants, documents modifiés, historique). À l'écran, avec un plugin d'essai hors dépôt : trois `Build Scripts` et un départ de Play rechargent, le nouveau code est actif, une valeur de composant est gardée, un seul panneau, aucun élément en double ; un document de plugin modifié refuse `Build Scripts` et Play en le nommant, et rien n'est compilé ; un projet à `GameplayDllName` seul se recompile et démarre Play par son chemin actuel. **Critère levé** : « trois rechargements sans avertissement » n'est pas atteint. Chaque rechargement écrit l'avertissement, car MGUI garde l'ancien code (`MGElement.cs:3528` et `:3560`, design, décision 8). L'orchestrateur a levé ce critère le 2026-12-23 ; ce n'est pas une décision de l'auteur, à qui la correction de MGUI est demandée à part. La limite n'est pas corrigée. `EditorPluginUnloadTests` prouve ce qui ne dépend pas de la fenêtre principale : une fois la fenêtre disparue, rien d'autre ne tient un plugin utilisé (panneau, éditeur de composant, menu, historique) ; un ancien code gardé en mémoire ne reçoit ni mise à jour ni événement, et les recherches de types ne rendent que le nouveau. **`.entity` ouvert, mesuré** : l'inspecteur du document tient aussi un composant de l'ancien code. Un rechargement ferme les documents de plugins et ne les rouvre pas. La mémoire ajoutée par rechargement est mesurée en 5.3, avec le sample.

- [x] ✅ 4.4 Refuser le rechargement tant qu'un asset partagé modifié par une poignée n'est pas enregistré, et nommer l'asset (décision 8, « Refus »). Le contrôle lit l'état « à sauver » d'E3 et s'ajoute à la liste du coordinateur.
  - Dépend de : 4.3, et de E3 D.1, un service qui n'attend pas ce changement. L'attendent : 6.2, 6.4 et, pour l'ordre sur `GameEditor.cs`, E3 E.2 et E.3.
  - Fichiers : `CasaEngine.Editor/Extensibility/SharedAssetReloadGuard.cs`, `GameEditor.Plugins.cs`, `CasaEngine.Tests/Plugins/SharedAssetReloadGuardTests.cs`.
  - Validation : asset modifié : refus avec son nom, rien n'est compilé ni déchargé ; asset enregistré, ou revenu à l'original : accepté ; deux assets : deux noms ; build éditeur. Si E3 n'expose pas la liste des assets modifiés : ⚠️, question, arrêt.
  - Commit : `feat(editor): block plugin reload while shared assets are unsaved`
  > builds jeu et éditeur sans erreur ; 157 tests verts (`Plugins`, `PendingSharedAssetEdits`). Un asset modifié refuse le rechargement en le nommant, et rien n'est arrêté ; deux assets donnent deux noms ; un asset revenu à l'original ou abandonné laisse passer. L'enregistrement est couvert par les tests d'E3 (`TrySaveAll` retire l'entrée de la liste). Précision : une fois le rechargement accepté, le garde oublie aussi les assets revenus à l'original, dont l'état gardé peut être d'un type de plugin. Non vu à l'écran : aucune poignée n'est encore branchée dans la vue (E3 E.2).

## 5. Sample et preuve

- [x] ✅ 5.1 Écrire les deux modules de `Projects/PluginSample/Plugins/Spinner` : `SpinnerComponent` (vitesse en degrés par seconde, avance avec le temps écoulé, `[SerializedProperty]`), et une partie éditeur avec un éditeur de composant, un panneau et une commande. Références `Private=false`, sorties dans `Binaries/`, ignorées par git.
  - Dépend de : 2.1.
  - Fichiers : `Projects/PluginSample/Plugins/**`, `CasaEngine.MonoGame.sln` (module runtime), `CasaEngine.Editor.MonoGame.sln` (les deux modules), `.gitignore`.
  - Validation : builds jeu et éditeur ; `Binaries/Runtime` ne contient aucun assembly du moteur.
  - Commit : `feat(samples): add the Spinner plugin with runtime and editor modules`
  > builds jeu et éditeur sans erreur ; `Binaries/Runtime` et `Binaries/Editor` ne contiennent chacun que leur module (`.dll`, `.pdb`, `.deps.json`), sans assembly du moteur. Précisions : les deux `.csproj` lisent les assemblies du moteur donnés par l'éditeur (`CasaEngine.EnginePath.props`), ou les sources du moteur dans une solution ; `DisableTransitiveProjectReferences` est nécessaire, sinon les dépendances du moteur sont copiées malgré `Private=false`.
- [x] ✅ 5.2 Ajouter le projet, son monde et son `README.md`, et prouver la livraison : le sample chargé avec la politique du launcher après suppression de `Binaries/Editor`.
  - Dépend de : 1.5, 5.1.
  - Fichiers : `Projects/PluginSample/{PluginSample.json,SpinnerWorld.world,AssetInfos.json,README.md}`, `CasaEngine.Tests/Plugins/PluginSampleTests.cs`.
  - Validation : même angle à 1 s avec des pas de 1/30 et de 1/60 ; aucun message sur le module éditeur absent ; lancement par le launcher, avec et sans `Binaries/Editor` ; build jeu.
  - Commit : `feat(samples): add the plugin sample project`
  > Validation (2026-12-23) : builds jeu, éditeur et tests, 0 erreur ; `CasaEngine.Tests.Plugins` 149/149, dont le même angle à 1 s avec des pas de 1/30 et 1/60 et aucun message d'avertissement ou d'erreur sans `Binaries/Editor` ni `Source`. Launcher : projet complet et copie livrée lancés sans avertissement ; deux captures de la copie livrée à 0,7 s d'écart montrent les deux boîtes à des angles différents ; empreintes des réglages du joueur inchangées. Écarts : le modèle, le matériau et la texture de la boîte sont copiés de `GameInstanceSample` (le plan ne les listait pas) ; `SpinnerComponent` implémente `IEntityPolicyDefaultsProvider`, car une entité dont la racine est un modèle statique n'est sinon jamais mise à jour (vu au launcher, boîtes immobiles). Le projet complet a été lancé avant cette correction, la copie livrée après ; le test sans fenêtre vérifie la politique de mise à jour résolue puis le composant, pas la boucle du monde, qui demande un jeu.
- [x] ✅ 5.3 Dérouler le sample dans l'éditeur et corriger le sample seulement : inspecteur, annulation, panneau, commande, modification du code, `Build Scripts`, Play, erreur volontaire d'initialisation.
  - Dépend de : 4.3, 5.2.
  - Fichiers : `Projects/PluginSample/**`.
  - Validation : résultat de chaque geste écrit ici ; capture gardée pour 6.2. Un défaut du moteur : ⚠️, tâche dédiée.
  - Commit : `test(samples): verify the plugin sample in the editor`
  > Validation (2026-12-23), sur une copie du sample dans l'éditeur, gestes envoyés par la commande distante et par un plugin d'essai (aucun clic à la souris) : `Build Scripts` ; détails du composant et panneau `Spinners` ; `Tools > Spinner > Reverse All Spinners` puis son annulation (45/-180, -45/180, 45/-180) ; modification des deux modules puis `Build Scripts` (nouveau libellé affiché) ; modification puis Play (seule la nouvelle version écrit au journal, aucune mise à jour de l'ancienne) ; exception volontaire dans `Activate` (journal, projet ouvert, panneau à sa place) puis réparation ; enregistrement. Deux défauts du sample corrigés : l'éditeur met à jour les composants du monde édité, donc `SpinnerComponent` tournait et sa rotation était enregistrée (il lit maintenant `UpdateGameplayScripts`, rotation enregistrée identité) ; le panneau montrait 0 spinner après un rechargement (il relit le monde deux fois par seconde). Mémoire ajoutée par rechargement, mesurée une fois : 8,5 Mo d'objets managés atteignables et 17,6 Mo de mémoire privée (10 rechargements ; témoin de 10 Play sans rechargement : 0,9 et 1,4 Mo). Réglages du joueur inchangés (SHA-1).

## 6. Documents

- [x] ✅ 6.1 Écrire ADR-0406 (plugins de projet : format, contexte unique, ordre, erreurs, livraison) et ADR-0407 (contrat d'éditeur séparé, registres, retrait par l'hôte), avec l'index.
  - Dépend de : approbation de ce changement.
  - Fichiers : `docs/decisions/0406-*.md`, `docs/decisions/0407-*.md`, `docs/decisions/README.md`.
  - Validation : `bash Tools/check-docs.sh --strict`.
  - Commit : `docs(adr): record project plugins and the editor extension contract`
  > Validation (2026-12-23) : liens relatifs et lignes d'index des deux ADR vérifiés par un script ; `Tools/check-docs.sh --strict`, très lent sur la machine partagée, est lancé une fois sur l'état final (6.4). La limite de mémoire est notée avec sa mesure et comme temporaire : la correction est faite séparément dans MGUI.
- [x] ✅ 6.2 Écrire `docs/engine/project-plugins.md` et `docs/editor/editor-plugins.md`, et mettre à jour les documents d'`application-and-game-loop`, de `scripting-and-coroutines` (éditeur et architecture) et d'`editor-shell`, ainsi que « Typed data » dans `docs/engine/asset-handles-and-bitmap-fonts.md` (plugin, hôte direct avec `HostAssetRegistry`, un seul des deux chemins), avec les limites connues et la règle d'exclusion.
  - Dépend de : 5.3, 2.5, 4.4.
  - Fichiers : ces documents, leurs `README.md`, `docs/images/editor/`, `docs/documentation-coverage.md`.
  - Validation : chaque extrait vient du sample ; `bash Tools/check-docs.sh --strict` ; relecture indépendante (skill `documentation-review`).
  - Commit : `docs(plugins): document project and editor plugins`
  > Validation (2026-12-23) : extraits pris dans le sample ; liens, ancres et index vérifiés par un script ; image prise dans l'éditeur. `Tools/check-docs.sh --strict` est lancé sur l'état final (6.4). La relecture indépendante reste à faire : la ligne S36 de `documentation-coverage.md` est `incomplete`.
- [x] ✅ 6.3 Écrire `docs/tutorials/project-plugin.md` : créer un plugin à deux parties, le compiler, le recharger, le livrer.
  - Dépend de : 6.2.
  - Fichiers : ce tutoriel, `docs/tutorials/README.md`, `docs/documentation-coverage.md`.
  - Validation : parcours suivi une fois depuis un projet neuf ; `bash Tools/check-docs.sh --strict`.
  - Commit : `docs(tutorials): add the project plugin tutorial`
  > Validation (2026-12-23) : tutoriel suivi une fois depuis une copie neuve d'`EmptyProject` (commande distante et plugin d'essai qui appuie sur `Build Scripts`, aucun clic à la souris), copie livrée lancée dans le launcher. Premier essai : le composant montait suivant Z, l'axe de la caméra par défaut, donc rien ne montait à l'écran ; il monte maintenant suivant Y, et le parcours a été refait. `Tools/check-docs.sh --strict` est lancé sur l'état final (6.4).
- [x] ✅ 6.4 Validation finale : builds des deux solutions, suite de tests par groupes sous le chien de garde, `openspec validate --all`, relecture indépendante du code.
  - Dépend de : toutes les tâches.
  - Fichiers : `tasks.md` seulement ; un défaut trouvé donne une tâche ajoutée ici.
  - Validation : résultats écrits ici.
  - Commit : `chore(openspec): record the final validation of project plugins`
  > Validation (2026-12-24), sur 0eb00e215 (origin/main b15bc3589 fusionné, MGUI 83f8ea3d) : builds jeu, éditeur et tests, 0 erreur ; tests ciblés 1575/1575, `AllocationWindowGuardTests` compris ; `openspec validate --all` 18/18. Documents cités hors de `docs/` : aucun ne manque, vérifié avec la règle `MISSING-DOC` du script. `Tools/check-docs.sh --strict` : premier passage coupé par la limite de temps de l'agent, sans résultat ; second passage en cours au moment de ce commit. Restent au coordinateur : la suite complète et la relecture indépendante de l'état final.
  > Suite complète (coordinateur, 0eb00e215) : un échec signalé, `GizmoDeleteOnReleaseTests`, venu de la fusion : le test appelait `BeginManipulationIfNeeded` sans la position du pointeur. Test seul adapté ; il échoue encore quand `CommitManipulationIfNeeded` est retiré avant la suppression, et passe une fois le fichier remis. Groupe `CasaEngine.Tests.Editor` : 4427/4427.
  > Fin (2026-12-24) : suite complète du coordinateur terminée à 04:30:49 sur 0eb00e215, 16 671 réussis et un échec, le test corrigé ci-dessus ; relecture indépendante faite par le coordinateur ; 031757dc8 envoyé sur `origin/main`. `Tools/check-docs.sh --strict` : le script n'a pas fini en plus de 50 minutes (il lance plusieurs processus par fichier), donc aucun résultat du script. Ses règles, réécrites dans un script Python hors du dépôt et appliquées aux 988 documents, donnent un seul constat, étranger à ce changement : `docs/engine/camera-occluders.md` n'a pas de ligne `Verification`.

## 7. Corrections de la relecture

Relecture de `ac43ebc09` par le coordinateur : neuf constats, vérifiés dans le code avant correction. Chaque correction a un test qui échoue d'abord.

- [x] ✅ 7.1 Garder le monde quand le nouveau code ne peut pas l'ouvrir, et refuser le rechargement quand la capture échoue ; comparer les modules à la copie chargée et refuser Play tant qu'un plugin ne tourne pas (constats 1 à 3).
  - Fichiers : `CasaEngine.Editor/GameEditor.Plugins.cs`, `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.Editor/Extensibility/ReloadedWorldKeeper.cs`, `CasaEngine.EditorServices/Plugins/`, `CasaEngine/Engine/Plugins/PluginManager.cs`, tests, `design.md`, spec.
  - Validation : tests ciblés.
  - Commit : `fix(plugins): keep the world and the plugins when a reload fails`
  > Validation (2026-12-23) : les deux tests du coordinateur échouaient avant la correction ; `CasaEngine.Tests.Plugins` 155/155 ; builds de l'éditeur et des tests sans erreur. Dans l'éditeur, sur le projet du tutoriel : entité ajoutée sans enregistrer, constructeur du composant qui lève une exception, `Build Scripts` (monde vide et message), Play refusé, enregistrement (le fichier contient l'entité), réparation, `Build Scripts` (les deux entités sont revenues). Réglages du joueur inchangés (SHA-1).
- [x] ✅ 7.2 Renuméroter les ADR de la branche (0391 à 0394 deviennent 0404 à 0407), numéros approuvés par le coordinateur, puis fusionner `origin/main` et `chantier/add-viewport-component-handles`.
  - Fichiers : `docs/decisions/`, tous les fichiers qui citent ces numéros.
  - Validation : tests ciblés.
  - Commit : `docs(adr): renumber the decisions of the branch`
  > Validation (2026-12-24) : ADR renumérotées 0404 à 0407 (`8c0a8a2a0`), les lignes d'`origin/main` qui citent 0391 à 0394 sont inchangées (comparaison ligne à ligne). Fusions `d7a9462d1` (b7a0111cb) et `09cf99b41` (origin/main b59012862). Builds jeu, éditeur et tests : 0 erreur. Tests ciblés : 1539/1540, le seul échec était le compte des commandes distantes (62 avec `camera_track.upgrade` de main), corrigé ici ; `EditorRemoteHandleCommandsTests` passe.
- [x] ✅ 7.3 Contrôler tous les appels vers le code d'un plugin : sélection, accesseurs de propriétés, annulation, panneaux (constat 5).
  - Fichiers : `CasaEngine.Editor/Extensibility/`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(editor): guard every call into plugin code`
  > Validation (2026-12-24) : gestionnaires de sélection, accesseurs, annuler et rétablir, contenu des panneaux, des documents et des détails passent par des gardes ; une panne répétée n'est écrite qu'une ou deux fois, jamais à chaque image. Les tests neufs échouaient avant la correction (2026-12-24, exécution rouge : 9 échecs attendus), dont les 6 de `PluginCallGuardTests`. Après : tests `CasaEngine.Tests.Plugins`, cycle de vie, détails et poignées 516/516 ; jeu, éditeur et tests compilent sans erreur. Les corrections 7.3 à 7.7 ont été compilées et testées ensemble.
- [x] ✅ 7.4 Résoudre les composants de la même façon dans le jeu et dans l'éditeur, même quand un type ne se charge pas (constat 6).
  - Fichiers : `CasaEngine/`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(plugins): look components up the same way in the game and the editor`
  > Validation (2026-12-24) : le jeu parcourait aussi les dépendances privées, l'éditeur non ; les deux ne voient plus que les modules enregistrés, et un type qui ne se charge pas est ignoré. `PluginComponentLookupTests` : le cas du jeu échouait avant, les 2 passent. Après : tests `CasaEngine.Tests.Plugins`, cycle de vie, détails et poignées 516/516 ; jeu, éditeur et tests compilent sans erreur.
- [x] ✅ 7.5 Arrêter les plugins une fois à la sortie du jeu, avant la libération du contenu (constat 7).
  - Fichiers : `CasaEngine/`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(plugins): stop the plugins when the game exits`
  > Validation (2026-12-24) : les plugins s'arrêtent une fois, après l'instance de jeu et avant le contenu ; une exception est écrite dans le journal. Sans l'appel ajouté, le test neuf échoue (les plugins ne reçoivent rien après `shutdown`). Après : tests `CasaEngine.Tests.Plugins`, cycle de vie, détails et poignées 516/516 ; jeu, éditeur et tests compilent sans erreur.
- [x] ✅ 7.6 Supprimer les copies de chargement et les dossiers de compilation qui ne servent plus, jamais ceux d'un autre éditeur ouvert (constat 8).
  - Fichiers : `CasaEngine.EditorServices/Plugins/`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(editor): delete the unused plugin copies and build folders`
  > Validation (2026-12-24) : un dossier par éditeur, marqué par un fichier gardé ouvert ; l'éditeur suivant supprime les dossiers dont le marqueur est libre, et ne touche ni un dossier sans marqueur ni celui d'un éditeur ouvert. La compilation précédente et une compilation ratée ne laissent plus de dossier (ce test échouait avant). Tests sur un dossier temporaire. Tests `CasaEngine.Tests.Plugins` et cycle de vie 193/193 ; jeu, éditeur et tests compilent sans erreur.
- [x] ✅ 7.7 Créer le contenu des panneaux après la restauration du monde (constat 9).
  - Fichiers : `CasaEngine.Editor/GameEditor*.cs`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(editor): create the plugin panels once the world is open`
  > Validation (2026-12-24) : le contenu des panneaux est créé quand le monde est ouvert, ou tout de suite si aucun monde ne doit s'ouvrir. Le test neuf porte sur `PluginPanelViews` (attente puis création unique) ; il utilise des méthodes nouvelles, son échec avant la correction n'a donc pas pu être observé. Tests `CasaEngine.Tests.Plugins` et cycle de vie 193/193 ; jeu, éditeur et tests compilent sans erreur.
- [x] ✅ 7.8 Étendre `EditorPluginUnloadTests` : panneau dérivé d'un conteneur MGUI, propriété enum, asset de plugin modifié, enregistré et encore dans l'historique ; corriger la phrase de l'ADR sur ce qui tient l'ancien code (constat 4).
  - Fichiers : tests, ADR des plugins.
  - Validation : tests ciblés.
  - Commit : `test(plugins): unload a plugin with a panel, an enum and an edited asset`
  > Validation (2026-12-24) : panneau dérivé d'un conteneur, fenêtre ouverte puis fermée, énumération, asset modifié, propriétés lues par `GetEditableProperties`, code déchargé dans l'image qui le montrait ; ancien code libéré dans tous ces cas. Builds jeu, éditeur et tests : 0 erreur avec MGUI 83f8ea3d. Tests ciblés (Plugins, Scripting, EditorRemote, ReflectedPropertyDescriptor) : 817/817. MGUI pointé sur 83f8ea3d. Reste la phrase de l'ADR, corrigée avec 7.11.
  > L'ADR est corrigé avec 7.11 (2026-12-24).
- [x] ✅ 7.9 Ne pas fermer l'éditeur quand le code du projet ne peut pas ouvrir un monde, depuis le Content Browser ou à l'ouverture du projet (seconde revue, point B).
  - Fichiers : `CasaEngine.Editor/Extensibility/ReloadedWorldKeeper.cs`, `CasaEngine.Editor/GameEditor*.cs`, tests.
  - Validation : tests ciblés ; parcours dans l'éditeur.
  - Commit : `fix(editor): keep the editor open when a world cannot be opened`
  > Validation (2026-12-24) : la garde retirée, les deux tests neufs échouent ; avec elle ils passent. Builds jeu, éditeur et tests : 0 erreur, sur l'état fusionné avec 336e25bd1. Tests ciblés (plugins, poignées, commandes distantes, détails, cycle de vie) : 1070/1071, l'échec étant une comparaison trop large d'un test neuf de 7.15, corrigée puis repassée. Dans l'éditeur, joué par l'agent avec les commandes distantes : premier monde impossible à ouvrir, puis second monde, l'éditeur reste ouvert sur un monde vide ; Play refusé ; fichiers inchangés après enregistrement ; entité non enregistrée revenue après réparation. Réglages du joueur inchangés (SHA-1).
- [x] ✅ 7.10 Montrer un message quand la compilation des plugins ne peut pas être lancée (seconde revue, point C).
  - Fichiers : `CasaEngine.EditorServices/Plugins/EditorPluginReloadCoordinator.cs`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(plugins): report a build that cannot run`
  > Validation (2026-12-24) : `IOException`, `UnauthorizedAccessException` et `InvalidOperationException` levées avant l'échange des plugins deviennent un message, et rien n'est libéré : le monde et ses modifications restent en place. Test neuf au niveau du coordinateur du rechargement, trois cas (échec avant la correction non observé). Tests `CasaEngine.Tests.Plugins` et cycle de vie 193/193 ; jeu, éditeur et tests compilent sans erreur.
- [ ] 🧪 7.11 Cinq rechargements de suite dans l'éditeur, avec le panneau, l'inspecteur et le composant en service ; un de plus après un clic sur la liste d'une énumération du plugin. Relever la mémoire et si l'ancien code est libéré.
  - Dépendances : 7.8 ; la version finale de MGUI, donnée par le coordinateur.
  - Validation : parcours dans l'éditeur.
  - Commit : `docs(openspec): record the reload trial of project plugins`
  > Validation (2026-12-24), jouée par l'agent avec les commandes distantes, pas une approbation de l'auteur : neuf rechargements de suite avec MGUI 83f8ea3d (panneau affiché ; composant sélectionné et modifié dans six ; énumération affichée dans un) : ancien code libéré à chaque fois, un seul panneau. Mémoire privée après chacun : 416, 417, 424, 434, 445, 454, 461, 476, 484 Mo ; mémoire de travail de 281 à 293 Mo. Hausse de la mémoire privée non expliquée. Avec le plugin d'essai et la liste de l'énumération : ouverte puis fermée pour la première fois, l'ancien code n'est PAS libéré (trois sessions sur trois) ; laissée ouverte, libéré ; ouverte puis fermée une seconde fois, libéré (une session). Cause non trouvée. Un dernier rechargement n'a pas été mesuré : le script d'essai a échoué sur une réponse de `logs.read`. L'éditeur a dû être arrêté de force à la fin de ces essais, le monde étant modifié ; cause non vérifiée. Réglages du joueur inchangés (SHA-1). Reste : essai par l'auteur.
- [x] ✅ 7.12 Montrer le même message quand `dotnet` est introuvable (troisième revue, point 1).
  - Fichiers : `CasaEngine.EditorServices/Plugins/EditorPluginReloadCoordinator.cs`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(plugins): report a build when dotnet is not found`
  > Validation (2026-12-24) : `Win32Exception` ajoutée au filtre. Sans le filtre, les quatre cas du test échouent (vu, y compris pour 7.10) ; avec lui ils passent. Builds jeu, éditeur et tests : 0 erreur, sur l'état fusionné avec 336e25bd1. Tests ciblés (plugins, poignées, commandes distantes, détails, cycle de vie) : 1070/1071, l'échec étant une comparaison trop large d'un test neuf de 7.15, corrigée puis repassée.
- [x] ✅ 7.13 Refuser une modification quand la valeur actuelle ne peut pas être lue (troisième revue, point 2).
  - Fichiers : `CasaEngine.Editor/Extensibility/PluginComponentEditor.cs`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(editor): refuse an edit whose current value cannot be read`
  > Validation (2026-12-24) : l'accesseur tolérant ne sert plus qu'à l'affichage. Le test neuf échouait avant. Builds jeu, éditeur et tests : 0 erreur, sur l'état fusionné avec 336e25bd1. Tests ciblés (plugins, poignées, commandes distantes, détails, cycle de vie) : 1070/1071, l'échec étant une comparaison trop large d'un test neuf de 7.15, corrigée puis repassée.
- [x] ✅ 7.14 Supprimer aussi un dossier qui contient un lien, sans toucher à sa cible ; accepter un chemin de projet relatif (troisième revue, cas non testés).
  - Fichiers : `CasaEngine.EditorServices/Plugins/EditorScratchFolder.cs`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(editor): delete an unused plugin folder that holds a link`
  > Validation (2026-12-24) : les deux tests neufs échouaient avant. La suppression récursive de .NET s'arrêtait sur un lien : le dossier restait, sa cible n'est pas touchée. Builds jeu, éditeur et tests : 0 erreur, sur l'état fusionné avec 336e25bd1. Tests ciblés (plugins, poignées, commandes distantes, détails, cycle de vie) : 1070/1071, l'échec étant une comparaison trop large d'un test neuf de 7.15, corrigée puis repassée.
- [x] ✅ 7.15 Ne plus garder l'ancien code quand une commande distante lit les propriétés d'un composant de plugin (trouvé par 7.11).
  - Fichiers : `CasaEngine.Editor/Runtime/`, tests.
  - Validation : tests ciblés ; image mémoire.
  - Commit : `fix(editor): list the properties of a plugin component without holding its code`
  > Validation (2026-12-24) : dans l'image mémoire de l'éditeur, une table statique de `TypeDescriptor` tenait `Spinner.SpinnerComponent`. `EditorPropertyRules.GetEditableProperties` l'y mettait, appelé seulement par les commandes distantes (`entity.get`, `property.set`, `entity_asset.*`). Les types déchargeables sont maintenant lus par réflexion. Le test neuf d'`EditorPluginUnloadTests` échouait avant et passe ; pour tous les composants du moteur, les deux lectures donnent les mêmes propriétés.
- [x] ✅ 7.16 Vérifier quelques images après le rechargement si l'ancien code est libéré (trouvé par 7.11).
  - Fichiers : `CasaEngine/Engine/Plugins/`, `EditorPluginReloadCoordinator.cs`, `GameEditor.cs`.
  - Validation : tests ciblés ; rechargements dans l'éditeur.
  - Commit : `fix(plugins): check the release of the old code after the next frames`
  > Validation (2026-12-24) : image mémoire prise au moment de l'avertissement : `MGDesktop.PaintUpdateRegistry` garde ce qui a été dessiné à la dernière image et n'est vidé qu'à la suivante, alors que le rechargement attend la libération dans une seule image. L'éditeur regarde donc une fois de plus trois images plus tard, et n'avertit qu'à ce moment. Le cas est dans `EditorPluginUnloadTests` (7.8), avec une méthode neuve : pas d'échec observé avant la correction dans un test, mais observé dans l'éditeur. Builds jeu, éditeur et tests : 0 erreur avec MGUI 83f8ea3d. Tests ciblés (Plugins, Scripting, EditorRemote, ReflectedPropertyDescriptor) : 817/817.
- [x] ✅ 7.17 Lire les attributs d'une propriété masquée et ceux de son type, comme `TypeDescriptor` (quatrième revue, point 1).
  - Fichiers : `CasaEngine.Editor/Runtime/ReflectedPropertyDescriptor.cs`, tests.
  - Validation : tests ciblés.
  - Commit : `fix(editor): keep the attributes of a hidden plugin property`
  > Validation (2026-12-24) : quatre des cinq cas neufs échouaient avant la correction, tous passent après. La comparaison avec `TypeDescriptor` porte aussi sur l'ordre. Builds jeu, éditeur et tests : 0 erreur avec MGUI 83f8ea3d. Tests ciblés (Plugins, Scripting, EditorRemote, ReflectedPropertyDescriptor) : 817/817.
- [x] ✅ 7.18 Écrire les messages d'un monde impossible à ouvrir pour les deux causes, le code et le fichier du monde (quatrième revue, point 2).
  - Fichiers : `CasaEngine.Editor/GameEditor.Plugins.cs`.
  - Validation : build.
  - Commit : `fix(editor): name both causes when a world cannot be opened`
  > Validation (2026-12-24) : textes seulement, aucun test ne les lit ; nouveaux textes non revus à l'écran. Builds jeu, éditeur et tests : 0 erreur avec MGUI 83f8ea3d. Tests ciblés (Plugins, Scripting, EditorRemote, ReflectedPropertyDescriptor) : 817/817.
- [x] ✅ 7.19 Rouvrir le monde en attente quand le projet n'a rien à compiler, ou écrire le message pour ce cas : `File > Build Scripts` n'y mène à rien (dernière revue).
  - Dépendances : fin de la suite complète, puis l'envoi de la branche ; signal du coordinateur.
  - Fichiers : `CasaEngine.Editor/Extensibility/ReloadedWorldKeeper.cs`, `CasaEngine.Editor/GameEditor*.cs`, tests.
  - Validation : test neuf ; tests ciblés.
  - Commit : `fix(editor): retry the waiting world when there is nothing to build`
  > Validation (2026-12-24) : sans rien à compiler, `File > Build Scripts` rouvre le monde en attente ; le message ne dit plus que le contenu est gardé quand seul le fichier existe. Test neuf sur `ReloadedWorldKeeper` (fichier absent, nouvel essai refusé, fichier remis, monde ouvert) ; il utilise une méthode neuve, pas d'échec observé avant. Le branchement au menu est compilé, pas joué dans l'éditeur. Builds jeu, éditeur et tests : 0 erreur ; groupes Plugins et Editor 4611/4611.

## Points ouverts

Aucune question ne bloque. Deux faits mesurés par 7.11 restent sans explication, sans perte de données, et ne sont plus cherchés sur décision du coordinateur :

- la première ouverture puis fermeture de la liste d'une énumération de plugin dans une session garde une version de l'ancien code ;
- la mémoire privée de l'éditeur monte d'environ 8,5 Mo par rechargement, alors que l'ancien code est libéré.
