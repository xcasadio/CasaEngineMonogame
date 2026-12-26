# Proposal

## Why

Un projet CasaEngine n'a aujourd'hui qu'une seule DLL de gameplay, et aucun moyen d'étendre l'éditeur sans modifier le moteur. L'auteur veut plusieurs plugins par projet, comme dans Unreal, Unity et Godot (décision du 2026-12-23). Chaque plugin a une partie runtime, une partie éditeur, ou les deux. La partie éditeur n'est jamais livrée. Elle dépend de la partie runtime, jamais l'inverse.

Le besoin vient du chantier RacingGame : le jeu doit fournir ses propres outils d'édition de piste. Il est formulé ici de façon générique.

### Faits vérifiés dans le code

- **Une seule DLL.** Le projet porte `GameplayDllName` et `GameplayCsprojName` (`CasaEngine/Framework/Configuration/Project/ProjectSettings.cs:43`, `:50`). `ProjectSettingsHelper.Load` charge cette DLL (`ProjectSettingsHelper.cs:63-68`). `Save` écrit un jeu de clés fixe (`:152-233`) : une clé inconnue est perdue à l'enregistrement.
- **Pas d'arrêt.** `IPlugin` n'a que `Initialize()` (`CasaEngine/Engine/Plugins/IPlugin.cs:3-6`). `AssemblyManager.Load` prend la première implémentation, l'appelle et ne la garde pas (`AssemblyManager.cs:43-51`).
- **Un seul assembly par contexte.** `ScriptAssemblyHost.Load` lève une exception au second appel (`ScriptAssemblyHost.cs:57-60`). L'éditeur n'a qu'un hôte statique (`CasaEngine.EditorServices/Scripting/EditorScriptAssemblyService.cs:16`).
- **Dépendances privées perdues dans l'éditeur.** La copie fantôme ne prend que la DLL, son `.pdb` et son `.deps.json` (`EditorScriptAssemblyService.cs:42-45`).
- **Éditeur fermé.** Les éditeurs de composants sont un tableau privé (`CasaEngine.Editor/Controls/ComponentEditors/ComponentEditorRegistry.cs:10-20`). Les panneaux, les menus et les routes de documents sont écrits en dur (`CasaEngine.Editor/GameEditor.cs:2799-2893`, `:633-723`, `:5600-5625`). Les types d'assets sont une énumération et une table statique (`CasaEngine.Editor/ContentBrowser/Models/ContentItem.cs:205-268`).
- **Schémas et loaders sans retrait.** `TypedDataSchemaRegistry.Register` et `AssetContentManager.RegisterAssetLoader` refusent un doublon et n'ont pas de désinscription (`CasaEngine/Framework/Assets/Data/TypedDataSchemaRegistry.cs:17-25`, `AssetContentManager.cs:48-51`). Le gestionnaire de contenu de l'éditeur survit au rechargement des scripts : une seconde inscription échouerait.
- **Déjà utile.** `ElementFactory` accepte plusieurs assemblies de scripts (`CasaEngine/Framework/Assets/ElementFactory.cs:18`, `:338-359`). Un composant de type inconnu est conservé sans perte (`:315-332`, ADR-0119).

## What Changes

- **Projet** : nouvelle clé facultative `Plugins`, une liste ordonnée de manifestes `.casaplugin`.
- **Manifeste** : identifiant, dépendances, module `Runtime` et/ou module `Editor`.
- **Runtime** :
  - `PluginManager` charge les modules runtime de tous les plugins dans un seul contexte, dans l'ordre des dépendances ;
  - un plugin peut s'arrêter proprement (`IPluginWithShutdown`) et enregistrer ce qu'il faut défaire (`PluginContext.Registrations`) ;
  - un plugin déclare ses schémas de données typées et ses loaders d'assets par `PluginContext.Assets`, même hors de Play et avant que le gestionnaire de contenu soit prêt ; l'hôte les retire à l'arrêt avec leurs assets en cache ;
  - un exécutable ou un outil qui ne charge pas le plugin appelle la même fonction d'inscription, par `HostAssetRegistry` ;
  - les données typées gardent le zéro négatif, perdu aujourd'hui à la lecture et à l'écriture ;
  - le launcher refuse de démarrer un jeu dont un plugin activé échoue, après avoir listé tous les échecs.
- **Éditeur** :
  - nouvelle petite bibliothèque `CasaEngine.Editor.Extensibility`, seul contrat public des plugins d'éditeur ;
  - registres : éditeurs de composants, panneaux, menus, types d'assets et leurs éditeurs, fournisseurs de poignées de viewport (enregistrement seulement) ;
  - un plugin en échec n'empêche ni l'ouverture du projet ni les autres plugins ;
  - `Build Scripts` et Play compilent tous les modules puis rechargent tous les plugins ensemble ; le rechargement est refusé, avec le nom, tant qu'un document de plugin ou un asset partagé modifié par une poignée n'est pas enregistré.
- **Livraison** : les binaires runtime et éditeur sont dans deux dossiers distincts. Le runtime ne lit jamais le module éditeur. L'éditeur refuse un module runtime qui référence l'éditeur.
- **Sample** : `Projects/PluginSample`, un plugin minimal avec ses deux parties.
- **Tests, documentation, ADR-0406 et ADR-0407.**

Aucun changement incompatible. Un projet sans clé `Plugins` suit exactement le chemin actuel, et l'enregistrement n'ajoute aucune clé à son fichier.

## Hors périmètre

- Le contrat, le registre et le comportement des poignées du viewport : changement `add-viewport-component-handles` (E3). Ici, un plugin y inscrit seulement ses fournisseurs.
- Un objet de jeu persistant qui reçoit le jeu, et les points d'accroche par frame : `add-game-lifecycle-and-full-play` (E4).
- L'asset de courbe : `add-spline-asset` (E1). La migration de RacingGame : changements du dépôt du jeu.
- Documentés, non implémentés : fenêtre de gestion des plugins, assistant « nouveau plugin », surveillance des sources, plugins partagés entre projets, commandes distantes ajoutées par un plugin, outil de packaging, écriture libre d'un composant de plugin au-delà de `[SerializedProperty]`.

## Capabilities

### New Capabilities

- `project-plugins` : déclaration, manifeste, ordre, chargement, identité des types, erreurs, arrêt, compilation, rechargement et exclusion de la partie éditeur.
- `typed-data-numbers` : zéro négatif conservé dans les données typées.
- `editor-extensions` : ce qu'un module éditeur peut enregistrer, et comment ses enregistrements disparaissent.

### Modified Capabilities

Aucune. Aucune spec existante de `openspec/specs/` ne décrit les plugins.

## Impact

- **Runtime** : `CasaEngine/Engine/Plugins/`, `CasaEngine/Framework/Configuration/Project/`, `CasaEngine/Framework/Configuration/Constants.cs`, `CasaEngine/Framework/Application/{GameSettings,CasaEngineGame}.cs`, `CasaEngine/Framework/Assets/{AssetContentManager,AssetHandle,AssetLoaderRegistry}.cs`, `CasaEngine/Framework/Assets/Data/TypedDataSchemaRegistry.cs`.
- **Services d'édition** : `CasaEngine.EditorServices/Plugins/` (nouveau), `EditorProjectAuthoringService.cs`, `TypedDataAssetSerializer.cs`.
- **Contrat** : projet `CasaEngine.Editor.Extensibility/` (nouveau), ajouté à `CasaEngine.Editor.MonoGame.sln`.
- **Éditeur** : `CasaEngine.Editor/Extensibility/` (nouveau), `GameEditor.Plugins.cs` (nouveau), points d'accroche dans `GameEditor.cs`, `ComponentEditorRegistry.cs`, content browser.
- **Dépendances** : aucune nouvelle dépendance externe.
- **Changements liés** : la tâche 2.5 attend la tâche A.1 d'E3, et la tâche 4.4 sa tâche D.1 ; l'ordre sur les fichiers communs avec E1, E3 et E4 est fixé dans `design.md`, décision 11 ; les changements G2 et G3 du jeu en sont les premiers utilisateurs.

## Documentation Impact

- **Engine** : nouveau `docs/engine/project-plugins.md` ; clé `Plugins` dans `docs/engine/application-and-game-loop.md` ; schémas et loaders d'un plugin dans `docs/engine/asset-handles-and-bitmap-fonts.md` (« Typed data »).
- **Editor** : nouveau `docs/editor/editor-plugins.md` ; `docs/editor/scripting-and-coroutines-editor.md` (Build Scripts avec plugins).
- **Architecture** : `docs/architecture/scripting-and-coroutines.md` (chargement, contexte, rechargement), `docs/architecture/editor-shell.md` (registres).
- **Tutorials** : nouveau `docs/tutorials/project-plugin.md`, construit sur le sample.
- **ADR** : ADR-0406 (plugins de projet : format, contexte unique, erreurs) et ADR-0407 (contrat d'extension de l'éditeur).
- **Screenshots** : une capture de l'éditeur avec le panneau et l'éditeur de composant du sample.
- **Examples** : `Projects/PluginSample` ; les extraits des documents viennent de ses fichiers.
- **Documentation validation** : `python -I Tools/check_docs.py --strict`, index des dossiers, lignes S07 et shell de l'éditeur dans `docs/documentation-coverage.md`.
