# Design

## Context

Voir `proposal.md` pour le besoin et les faits de départ. Faits supplémentaires qui contraignent la solution :

- **Launcher.** Le chargeur par défaut est `Assembly.LoadFile` (`CasaEngine/Engine/Plugins/AssemblyManager.cs:16`). Selon Microsoft, il charge dans un nouveau contexte et ne résout pas les dépendances depuis le dossier du fichier ([N1]). Deux plugins liés ne peuvent donc pas passer par lui.
- **Identité des types.** Deux types de même nom ne sont le même type que s'ils viennent de la même instance d'assembly. Un contexte ne charge qu'une version par nom simple, et une référence réussit seulement si la version chargée est égale ou supérieure ([N2]).
- **Déchargement.** Il est coopératif : une référence, un thread ou un abonnement restant l'empêche ([N3]). `ScriptAssemblyHost.Unload` le vérifie déjà et avertit (`ScriptAssemblyHost.cs:75-98`).
- **Fragilité de l'index des types.** `ElementFactory.BuildTypeCache` appelle `GetTypes()` sans tolérance (`ElementFactory.cs:394-398`). Un assembly enregistré dont une dépendance manque casserait la résolution de tous les composants. Il faut donc le valider avant de l'enregistrer.
- **Noms de composants.** Un composant est trouvé par nom simple, premier trouvé (`ElementFactory.cs:394-418`). Plusieurs plugins augmentent le risque de collision.
- **Ordre de démarrage.** Les plugins sont initialisés avant le catalogue (`ProjectSettingsHelper.cs:63-76`), et avant les renderers et les loaders d'assets (`CasaEngineGame.cs:538-541`, `:656`). Ce changement garde cet ordre.
- **Réglages globaux.** `GameSettings.ProjectSettings` est réutilisé d'un projet à l'autre (`GameSettings.cs:10`). Une clé absente doit donc vider la liste.
- **Rechargement actuel.** L'éditeur capture le monde, vide l'historique du monde, puis recharge (`GameEditor.cs:1436-1487`).

- **Schémas de données typées.** `TypedDataSchemaRegistry.Register` refuse un doublon et n'a pas de retrait (`TypedDataSchemaRegistry.cs:17-25`). Un `TypedDataAsset` garde son schéma, donc le type du plugin, même hors du registre (`TypedDataAsset.cs`).
- **Loaders d'assets.** Même problème : `RegisterAssetLoader` fait un `Dictionary.Add`, sans retrait (`AssetContentManager.cs:48-51`).
- **Cache d'assets.** `CollectUnreferenced` ne libère que les assets sans prise. `Release` ne connaît que l'identifiant : si un asset tenu est retiré puis relu, l'ancienne prise rendrait celle du nouveau.
- **Cache JSON.** `TypedDataSchema<T>.Read` et `TypedDataAssetSerializer.SerializeData` appellent `JsonSerializer` sans options. Les métadonnées des types sont gardées par l'instance d'options ([N4]). L'instance par défaut vit autant que le processus : elle devrait donc retenir le type du plugin. Non mesuré ; la tâche 1.6 le vérifie.

- **Zéro négatif perdu.** `TypedDataJson.ReadNumber` (`TypedDataSchemaRegistry.cs`) rend un entier pour un littéral sans point, et un décimal sinon. Essai fait sur .NET 10 avec les mêmes appels : `-0.0` devient le décimal `0.0`, et `JsonElement.DeepEquals` répond vrai, donc le repli en texte brut ne sert pas. `System.Text.Json` écrit `-0.0f` et `-0.0` sous la forme `-0`, que la branche des entiers transforme en `0`. La lecture et l'écriture perdent donc le signe. Le projet cible .NET 9 ; le test de 1.6 le confirmera.

### Ce que font les autres moteurs (relu le 2026-12-23 sur les pages officielles)

| Moteur | Fait vérifié | Ce qu'on en retient |
|---|---|---|
| Unreal | Un plugin a un nombre quelconque de modules, et déclare ses dépendances en activant d'autres plugins. Un module ne dépend que de son niveau ou d'un niveau supérieur. Le projet active ses plugins dans son `.uproject` ([U1]). | Liste dans le projet, dépendances dans le manifeste. |
| Unreal | `Runtime` se charge partout sauf dans les programmes, `Editor` seulement au démarrage de l'éditeur ([U2]). Un module éditeur n'est compilé que pour l'éditeur. L'exemple officiel fait dépendre le module éditeur du module runtime. `StartupModule` et `ShutdownModule` enregistrent et nettoient ([U3]). | Deux types de module, sens unique, nettoyage symétrique. |
| Unity | Un package sépare `Runtime/*.asmdef` et `Editor/*.Editor.asmdef`, avec des références explicites ([Y1]). Un assembly d'éditeur n'inclut que la plateforme Editor ([Y2]). Les scripts d'un dossier `Editor` n'existent pas dans le jeu construit ([Y3]). | Deux dossiers, deux assemblies. |
| Unity | Les références circulaires sont interdites. Le code du projet (assemblies prédéfinis) peut utiliser les assemblies personnalisés, pas l'inverse ([Y4]). | `GameplayDllName` peut utiliser les plugins, pas l'inverse. |
| Godot | `_enter_tree()` initialise, `_exit_tree()` nettoie ([G1]). Il faut retirer soi-même docks et plugins d'inspecteur à la désactivation ([G2]). | L'oubli est possible : chez nous, l'hôte retire tout lui-même. |

Non trouvé : une phrase officielle qui interdit explicitement à un module runtime Unreal de dépendre d'un module éditeur. Notre interdiction vient de la décision de l'auteur, pas de cette source.

## Goals / Non-Goals

**Goals**

- Plusieurs plugins par projet, avec un ordre déterministe et des erreurs isolées et lisibles.
- Un même type vu partout comme le même type : moteur, plugins, DLL de gameplay, partie éditeur.
- Un contrat d'éditeur petit, testable sans lancer l'éditeur.
- Un nettoyage garanti par l'hôte, même si le plugin oublie.
- Aucun effet sur un projet sans plugin.

**Non-Goals**

- Isoler les plugins entre eux, ou charger deux versions d'une même bibliothèque.
- Recharger un seul plugin (décision 8).
- Un bac à sable : un plugin est du code de confiance du projet.
- Les éléments « Hors périmètre » de `proposal.md`.

## Decisions

### 1. Fichiers et formats

Disposition recommandée :

```text
MyGame/
  MyGame.json
  Plugins/Spinner/
    Spinner.casaplugin
    Source/Spinner.Runtime/Spinner.Runtime.csproj
    Source/Spinner.Editor/Spinner.Editor.csproj
    Binaries/Runtime/Spinner.Runtime.dll      (généré)
    Binaries/Editor/Spinner.Editor.dll        (généré, jamais livré)
```

Projet (extrait, les clés existantes ne changent pas) :

```json
{
  "ProjectName": "MyGame",
  "GameplayDllName": "",
  "Plugins": [
    { "Path": "Plugins/Spinner/Spinner.casaplugin" },
    { "Path": "Plugins/Weather/Weather.casaplugin", "Enabled": false }
  ]
}
```

Manifeste `Weather.casaplugin` :

```json
{
  "FormatVersion": 1,
  "Id": "Sample.Weather",
  "DisplayName": "Weather",
  "Dependencies": [ "Sample.Spinner" ],
  "Runtime": {
    "Assembly": "Binaries/Runtime/Weather.Runtime.dll",
    "Csproj": "Source/Weather.Runtime/Weather.Runtime.csproj"
  },
  "Editor": {
    "Assembly": "Binaries/Editor/Weather.Editor.dll",
    "Csproj": "Source/Weather.Editor/Weather.Editor.csproj"
  }
}
```

Règles :

- `Path` est relatif au dossier du projet. `Enabled` vaut `true` par défaut et n'est écrit que s'il vaut `false`. `Plugins` n'est écrit que si la liste n'est pas vide.
- `FormatVersion`, `Id` et au moins un module sont obligatoires. `Id` suit `[A-Za-z][A-Za-z0-9_.-]*`, comparé sans casse. `DisplayName` vaut `Id` par défaut.
- `Assembly` est relatif au manifeste et reste dans le dossier du plugin. `Csproj` est facultatif et peut en sortir, comme `GameplayCsprojName` le fait déjà (`Projects/RPGDemo/RPGDemo.json`).
- Les dossiers des deux `Assembly` sont distincts et non imbriqués. C'est ce qui permet d'exclure la partie éditeur par dossier.
- Une clé inconnue est ignorée avec un avertissement. Une `FormatVersion` inconnue est une erreur.

La liste est explicite. La découverte par balayage de dossiers est écartée : un dossier oublié changerait le jeu sans trace dans le projet.

Deux emplacements fixes, `Runtime` et `Editor`, plutôt qu'une liste de modules typés : cela couvre la décision de l'auteur. Une `FormatVersion` 2 pourra généraliser.

### 2. Contrats runtime (`CasaEngine.Engine.Plugins`)

| Nom | Rôle |
|---|---|
| `ProjectPluginReference` | `Path`, `Enabled`. Élément de `ProjectSettings.Plugins`. |
| `PluginManifest`, `PluginModuleDescriptor`, `PluginManifestReader` | Lecture et validation. Le lecteur runtime ignore la section `Editor`, sans contrôler ses fichiers. |
| `PluginLoadPlan` | Tri et diagnostics, logique pure. |
| `PluginAssemblyHost` | Un contexte, plusieurs modules. |
| `PluginManager` | `Load`, `Unload`, `Plugins`, `FailurePolicy`. Exposé par `GameSettings.PluginManager`, à côté d'`AssemblyManager`. |
| `LoadedPlugin` | `Id`, `DisplayName`, `Directory`, `State` (`Loaded`, `Disabled`, `Failed`), `Error`. |
| `PluginRegistrationScope` | `Add(IDisposable)`, `Add(Action)`. Défait en ordre inverse, une seule fois, et continue si un élément échoue. |
| `IPluginWithShutdown : IPlugin` | `Shutdown()`, facultatif. |
| `IPluginAssetRegistry` | Schémas typés et loaders d'un plugin (décision 12). |
| `HostAssetRegistry : IPluginAssetRegistry` | Même contrat, posé directement sur un `AssetContentManager`, pour un hôte qui ne charge pas le plugin (décision 12). |
| `PluginAssetRegistrations` | Côté hôte : garde les déclarations et les applique au gestionnaire de contenu. Exposé par `GameSettings.PluginAssets`. |
| `PluginLoadException` | Porte tous les échecs. |

`IPlugin` et `IPluginWithContext` restent le point d'entrée d'un module runtime. `PluginContext` reçoit quatre membres additifs : `PluginId`, `PluginDirectory`, `Registrations`, et `Assets` (décision 12). Son constructeur actuel reste.

```csharp
public sealed class SpinnerPlugin : IPluginWithContext, IPluginWithShutdown
{
    public void Initialize() { }

    public void Initialize(PluginContext context)
        => context.Registrations.Add(SomeRegistry.Subscribe(OnSomething));

    public void Shutdown() { }
}
```

Un module runtime sans `IPlugin` est valide : il peut n'apporter que des composants. Plus d'une implémentation concrète est une erreur, car le choix serait arbitraire. La DLL de `GameplayDllName` garde sa règle actuelle : première trouvée, avertissement si aucune.

### 3. Projets existants

- Sans plugin activé, `ProjectSettingsHelper.Load` appelle `AssemblyManager.Load` comme aujourd'hui, avec le même chargeur, les mêmes messages et les mêmes exceptions. L'éditeur garde `EditorScriptAssemblyService` et `EditorScriptReloadCoordinator`.
- Seul ajout : `AssemblyManager.ReleaseRegistrations()` défait la portée de la DLL. Elle est appelée au début de `AssemblyManager.Load`, donc avant le déchargement de l'ancienne DLL, au début de `ProjectSettingsHelper.Load` et par `ClearProject`. Cette portée est vide pour tout plugin existant.
- `PluginContext.Assets` marche aussi avec `GameplayDllName` seul.
- Avec au moins un plugin activé, `GameplayDllName` reste permis. Sa DLL est chargée dans le contexte commun, après tous les plugins. Elle peut utiliser leurs types. Un plugin ne peut pas dépendre d'elle, comme dans Unity ([Y4]).
- Un jeu qui veut une partie éditeur pour son gameplay déclare ce gameplay comme plugin, et vide `GameplayDllName`. Les données ne changent pas : les scripts sont résolus par nom complet et les composants par nom simple, sans nom d'assembly.

Une clé `EditorDllName` à côté de `GameplayDllName` est écartée : ce serait un second modèle, limité à un seul plugin.

### 4. Ordre de chargement et dépendances

1. Lire les manifestes des plugins activés, dans l'ordre du projet.
2. Trier : une dépendance passe avant son utilisateur ; à égalité, l'ordre du projet décide.
3. Pour chaque plugin : charger l'assembly runtime, valider, enregistrer dans `ElementFactory`, créer le `IPlugin`, l'initialiser.
4. Charger la DLL de `GameplayDllName`, si elle existe.
5. Dans l'éditeur seulement, après `ProjectLoaded` et avant le chargement du monde initial : charger et activer les modules éditeur, dans le même ordre.

L'arrêt suit l'ordre inverse : modules éditeur, DLL de gameplay, plugins.

Un module runtime référence les modules runtime de ses `Dependencies`. Un module éditeur référence son module runtime, et les modules runtime et éditeur de ses `Dependencies`. Dans les `.csproj`, ces références portent `Private=false`. Une référence vers un plugin non déclaré est une erreur, sinon l'ordre serait dû au hasard.

### 5. Un seul contexte

`PluginAssemblyHost` crée un seul `AssemblyLoadContext` par projet pour tous les modules, runtime et éditeur. La résolution d'une dépendance suit cet ordre :

1. un module de plugin déjà chargé dans ce contexte, par nom simple ;
2. un assembly fourni par l'hôte : déjà chargé dans le contexte par défaut, ou présent dans la liste `TRUSTED_PLATFORM_ASSEMBLIES` du processus. Le contexte rend alors `null` et le contexte par défaut répond ;
3. une dépendance privée, par l'`AssemblyDependencyResolver` du module demandeur, puis de chaque module déjà chargé.

L'étape 2 va plus loin que `ScriptAssemblyHost`, qui ne regarde que les assemblies déjà chargés (`ScriptAssemblyHost.cs:32-38`). Sinon une copie d'un assembly du moteur pas encore chargé, posée à côté du plugin, deviendrait un second exemplaire.

- Si deux plugins apportent des versions différentes d'une même dépendance, la première chargée sert à tous si elle est suffisante. Sinon le second plugin échoue avec les deux versions dans le message.
- Si un module porte le nom d'un assembly déjà fourni par l'hôte, la copie de l'hôte est utilisée et un message le dit. C'est le cas d'un exécutable qui référence le module à la compilation.
- Les bibliothèques natives passent par les mêmes résolveurs (`LoadUnmanagedDll`).
- Le contexte est non déchargeable dans le launcher, déchargeable dans l'éditeur.

Un contexte par plugin est écarté : il faudrait déléguer entre contextes pour partager les types, et un contexte ne se décharge pas tant qu'un autre le référence. Le gain, recharger un seul plugin, disparaît dès qu'il a des dépendants.

### 6. Erreurs

Chaque plugin est traité à part. Un échec porte l'identifiant, l'étape (manifeste, dépendance, chargement, types, initialisation, activation) et la cause.

| Cas | Effet |
|---|---|
| Manifeste absent ou invalide, `Id` en double | Le plugin échoue. Pour un `Id` en double, le premier est gardé. |
| Dépendance absente, désactivée ou en échec | Le plugin échoue et nomme la dépendance. |
| Cycle | Tous les membres du cycle échouent, le cycle est écrit. |
| DLL absente, ou `GetTypes()` incomplet | Le plugin échoue avant tout enregistrement dans `ElementFactory`. |
| Exception dans `Initialize` | Ses enregistrements sont défaits, son assembly est retiré d'`ElementFactory`. |
| Schéma ou loader déjà déclaré par un autre plugin ou par le moteur | `Register...` lève une exception qui nomme la clé et son propriétaire. Le plugin échoue comme ci-dessus. |
| Exception dans `Activate` (éditeur) | Ses enregistrements d'éditeur sont défaits. Sa partie runtime reste active. |
| Nom simple de composant déjà pris | Avertissement avec les deux types et celui qui est gardé. La règle de résolution ne change pas. |

Ensuite, `PluginManager.FailurePolicy` décide :

- `Throw`, par défaut : après avoir essayé tous les plugins, `PluginLoadException` liste tous les échecs. Un jeu livré ne démarre pas à moitié.
- `Continue`, posé par `GameEditor` à côté d'`AssemblyLoader` (`GameEditor.cs:410`) : le projet s'ouvre et l'auteur peut réparer. Les composants inconnus deviennent des `UnresolvedComponent`, sans perte.

Un plugin d'éditeur peut aussi échouer plus tard. L'hôte entoure chaque appel :

- fabrique de panneau : contenu « panneau indisponible », comme `CreateUnavailablePanelContent` (`GameEditor.cs:3250`) ;
- éditeur de composant : repli sur l'éditeur générique ;
- commande de menu : erreur au journal, avec l'identifiant.

### 7. Contrat d'éditeur : une petite bibliothèque

**Décision : un plugin d'éditeur référence `CasaEngine.Editor.Extensibility`, pas `CasaEngine.Editor`.** Cette bibliothèque référence `CasaEngine`, `CasaEngine.EditorServices` et `MGUI.Core`. `CasaEngine.Editor` la référence et l'implémente.

Pourquoi :

- `CasaEngine.Editor` est un exécutable (`CasaEngine.Editor.csproj`, `WinExe`). Ses types publics n'ont pas été pensés comme un contrat, et `GameEditor.cs` change souvent. Chaque type public deviendrait une API à garder.
- L'accès aux statiques (`EditorHistoryService.Current`, `GameEditor`) permettrait des enregistrements que l'hôte ne sait pas défaire. Le rechargement échouerait.
- Un contrat séparé se teste avec un hôte factice, sans fenêtre ni GPU.

Coût accepté : des adaptateurs, et un contrat à étendre quand il manque quelque chose. Référencer `CasaEngine.Editor` reste techniquement possible, mais donne un avertissement « API non prise en charge ».

Alternative écartée : référencer directement `CasaEngine.Editor`. C'est plus rapide au début, mais le prix est payé à chaque évolution de l'éditeur.

```csharp
namespace CasaEngine.Editor.Extensibility;

public interface IEditorPlugin
{
    void Activate(IEditorPluginContext context);
    void Deactivate();
}

public interface IEditorPluginContext
{
    string PluginId { get; }
    string PluginDirectory { get; }
    string ProjectPath { get; }
    IComponentEditorRegistry ComponentEditors { get; }
    IEditorPanelRegistry Panels { get; }
    IEditorMenuRegistry Menus { get; }
    IAssetTypeRegistry AssetTypes { get; }
    IViewportHandleProviderRegistry ViewportHandles { get; }
    IEditorSession Session { get; }
    IEditorHistory History { get; }
    PluginRegistrationScope Registrations { get; }
}
```

| Registre | Enregistre | Règles |
|---|---|---|
| `IComponentEditorRegistry` | `Register(Type componentType, Func<IComponentEditor> factory)` | Le type le plus proche du composant gagne. À distance égale, le plugin passe avant l'éditeur intégré. Deux plugins pour le même type : le second est refusé. |
| `IEditorPanelRegistry` | `Register(EditorPanelContribution)` : `Id`, `Title`, `CreateContent(MGWindow)` | Panneaux d'outil. L'identifiant réel est `plugin:<PluginId>:<Id>`. Chaque panneau apparaît dans `Windows`. `Open(id)` l'ouvre. |
| `IEditorMenuRegistry` | `Register(EditorMenuCommand)` : `Label`, `Execute`, `IsEnabled` | Dans `Tools`, sous le `DisplayName` du plugin. |
| `IAssetTypeRegistry` | `Register(AssetTypeContribution)` : `Extension`, `DisplayName`, `OpenEditor`, `CreateLabel`, `CreateAsset` | Extension déjà connue du moteur ou d'un plugin : refus. `OpenEditor` et la création sont facultatifs. |
| `IViewportHandleProviderRegistry` | `Register(Type componentType, IViewportHandleProvider provider)` | Façade du registre d'E3, qui fixe les règles de choix et de doublon. |

Chaque `Register` rend un `IDisposable`. L'hôte l'ajoute aussi à `Registrations`, donc un plugin n'a rien à retenir.

- `IComponentEditor.Build(InspectorBuilder, IComponentEditorContext)` ajoute des sections. Le contexte donne `Window`, `Component`, `AddProperties`, `CreateProperty<T>` et `RequestRefresh`. L'adaptateur dérive de `ComponentEditorBase` et réutilise ses méthodes protégées (`ComponentEditorBase.cs:51-190`). L'annulation est donc celle de l'inspecteur actuel.
- `IAssetEditorDocument : IDisposable` porte `CreateContent`, `CreateInspectorContent` (peut rendre `null`), `IsModified`, `ModifiedChanged` et `TrySave`. L'adaptateur produit un `EditorSavableDocument`. Les questions de fermeture, de sortie et de changement de projet s'appliquent donc sans code en plus.
- `IEditorSession` donne `EditWorld`, `SelectedEntity`, `SelectedComponent`, `SelectionChanged` et `IsPlaying`, en lecture seule.
- `IEditorHistory` donne `Execute(IEditorCommand)`, `BeginGesture`, `EndGesture` et `IsSuspended`. Il vise l'historique du monde. Un document d'asset reçoit le sien, avec une nouvelle valeur `PluginAsset` dans `EditorHistoryContextKind` et `EditorDocumentKind`.
- Un plugin enregistre ses fichiers avec `EditorAssetWriterService.SaveDocument` (public, `EditorAssetWriterService.cs:66`).

**Frontière avec E3.** E3 (`add-viewport-component-handles`) possède le contrat `IViewportHandleProvider` et son registre `ViewportHandleProviderRegistry`, placés dans `CasaEngine.EditorServices.ViewportHandles` (sa décision 1, sa tâche A.1). Ce changement n'en définit pas d'autre. `IViewportHandleProviderRegistry` est une simple façade par plugin : elle appelle `ViewportHandleProviderRegistry.Current.Register` et garde le résultat dans `Registrations`. Elle a sa propre tâche (2.5), pour que le reste n'attende pas E3.

**Frontière avec E4.** E4 (`add-game-lifecycle-and-full-play`) possède l'objet de jeu persistant (`GameInstance`). Un module runtime qui a besoin du jeu lui-même passe par lui. Les schémas typés et les loaders n'en dépendent pas : hors de Play, aucune `GameInstance` n'existe alors que l'éditeur lit déjà ces données. Ils passent par `PluginContext.Assets` (décision 12). Ce changement garantit aussi que les classes d'un plugin sont trouvables par `ElementFactory`.

### 8. Rechargement

Tous les plugins se rechargent ensemble, car ils partagent un contexte. `File > Build Scripts` et Play suivent ces étapes :

1. Refuser pendant Play, comme aujourd'hui. Refuser aussi si un document ouvert par un plugin est modifié, ou si un asset partagé modifié par une poignée n'est pas enregistré ; le message le nomme (voir « Refus » ci-dessous).
2. Compiler tous les modules (décision 9). Au premier échec, s'arrêter : rien n'est déchargé, les anciens plugins restent actifs.
3. Capturer le monde, puis vider **tous** les historiques, car une commande peut tenir un type de plugin.
4. Désactiver les modules éditeur en ordre inverse : `Deactivate`, puis portée défaite. Panneaux, documents, menus et éditeurs disparaissent. Les identifiants des panneaux ouverts sont retenus.
5. Arrêter la DLL de gameplay et les plugins en ordre inverse : `Shutdown`, portée défaite, retrait d'`ElementFactory`. Défaire la portée retire aussi les schémas, les loaders et leurs assets en cache (décision 12). Le monde a été vidé à l'étape 3, donc ses prises sont déjà rendues.
6. Décharger le contexte et vérifier. S'il reste vivant : avertissement, et on continue, comme aujourd'hui.
7. Copier les nouveaux binaires, charger, initialiser, activer les modules éditeur, recréer le monde, rouvrir les panneaux. Les modules éditeur passent avant le monde, comme à l'ouverture d'un projet (décision 4).

Une exception dans `Deactivate` ou `Shutdown` est journalisée et n'arrête pas la suite.

**Échecs autour du monde.** La capture de l'étape 3 vient avant toute libération : si elle échoue, le rechargement est refusé avec la raison et rien n'a changé. Si le nouveau code lève une exception en ouvrant le monde à l'étape 7, `ReloadedWorldKeeper` garde le contenu capturé, l'éditeur montre un monde vide et l'erreur, `Save` écrit le contenu gardé, et le rechargement suivant l'ouvre. La même garde couvre l'ouverture du projet et celle d'un monde depuis le Content Browser ; un monde qui ne s'est jamais ouvert n'a que son fichier, qui est relu et jamais écrit, et il ne remplace pas un contenu gardé. Une compilation qui ne peut pas être lancée (disque plein, `dotnet` introuvable) refuse aussi le rechargement avec sa raison.

**Sources changées.** Un module est périmé s'il n'est pas chargé, si son fichier a changé depuis son chargement (compilation par un IDE) ou si une source est plus récente que la version chargée. Play est aussi refusé quand un plugin est en échec ou que le monde n'a pas pu être rouvert.

**Ordre au départ de Play** (`StartPlayMode`), commun à E2, E3 et E4 :

1. abandonner le geste de poignée en cours (E3) ;
2. recharger les scripts si les sources ont changé, avec les refus ci-dessous ;
3. copier le monde ;
4. démarrer la session (E4).

La copie vient après le rechargement, donc elle ne contient que des objets du nouveau code. Un refus ou un échec à l'étape 2 annule Play. `Build Scripts` abandonne aussi le geste avant de recharger. Ce changement livre et teste les étapes 2 et 3 avec la session actuelle. E3 E.3 ajoute l'étape 1, et E4 5.3 teste l'ordre complet.

**Refus.** Le coordinateur reçoit une liste de contrôles. Chacun rend les noms de ce qui n'est pas enregistré. Tous sont lus avant la compilation, et le message réunit tous les noms.

| Contrôle | Tâche |
|---|---|
| Documents ouverts par un plugin | 4.3 |
| Assets partagés modifiés par une poignée de viewport | 4.4 |

Le second lit l'état « à sauver » d'E3 : `PendingSharedAssetEdits` (sa décision 8, sa tâche D.1). **Besoin adressé à E3** : pouvoir lire la liste des assets dont le contenu diffère de l'original, avec leur identifiant. Un asset revenu à son contenu d'origine ne bloque pas. L'auteur débloque la situation en enregistrant le projet ou en annulant.

Pourquoi refuser : l'historique est vidé au rechargement, donc la modification ne serait plus annulable, et l'asset en mémoire peut être d'un type de plugin, qui retiendrait l'ancien contexte. Ce refus ne concerne que les projets à plugins. Un projet à `GameplayDllName` seul suit la règle d'E3 : l'asset reste inscrit. Seule la tâche 4.4 a besoin de cet état.

Si le nouveau code compile mais échoue au chargement, il n'y a pas de retour à l'ancien. Le monde reste ouvert avec des composants non résolus, et un nouveau `Build Scripts` répare.

La même séquence d'arrêt sert à la fermeture d'un projet (`EditorProjectAuthoringService.ClearProject`) et de l'éditeur. En entrant dans un projet à plugins, l'éditeur décharge aussi l'ancienne DLL d'`EditorScriptAssemblyService`.

Limite connue, déjà présente : un document `.entity` ouvert garde des composants de l'ancien assembly. Le déchargement est alors incomplet. Mesuré par 4.3 : l'inspecteur du document tient le composant affiché.

**Limite : l'ancien code peut rester en mémoire.** Il est libéré quelques images après le rechargement : l'interface garde ce qu'elle a dessiné jusqu'à sa mise à jour suivante. L'éditeur regarde donc une seconde fois trois images plus tard, et n'avertit qu'à ce moment. Il faut MGUI 83f8ea3d : avant, un élément restait abonné à sa fenêtre.

- **Mesure** (2026-12-24, jouée par un agent, copie de `PluginSample`, éditeur Debug) : neuf rechargements de suite, panneau affiché, composant sélectionné et modifié dans six d'entre eux : ancien code libéré à chaque fois. La mémoire privée monte quand même de 416 à 484 Mo, environ 8,5 Mo par rechargement ; la mémoire de travail reste entre 281 et 293 Mo. La cause de cette hausse n'est pas connue.
- **Cas non expliqué** : la première ouverture puis fermeture de la liste d'une énumération de plugin dans une session garde une version de l'ancien code. Vu dans trois sessions ; dans la seule où le geste a été refait, le code a été libéré. Aucune référence managée trouvée dans l'image mémoire.
- **Autres cas** : une liaison qui convertit un type de plugin (`TypeDescriptor` garde chaque type demandé) ; un hôte dont le contenu est mis à null ; le dernier élément cliqué, jusqu'au clic suivant du même bouton.
- **Effet** : l'ancien code gardé ne reçoit plus rien et n'est plus trouvé par les recherches de types (`EditorPluginUnloadTests`). Redémarrer l'éditeur rend la mémoire.
- Un projet à `GameplayDllName` seul écrit déjà un avertissement du même genre au rechargement. Sa cause n'a pas été analysée.

Autre cache, hors du moteur : `System.Xaml` garde les assemblies chargés au moment où il résout un nom d'assembly pour la première fois. L'éditeur crée sa fenêtre avant d'ouvrir un projet, donc il n'est pas touché. Un test doit suivre le même ordre.

### 9. Compilation

- Les modules avec `Csproj` sont compilés par `EditorScriptBuildService.Build`, un par un : tous les runtime dans l'ordre du plan, puis `GameplayCsprojName`, puis tous les éditeurs.
- Chaque module a son dossier de sortie : `.casaeditor/plugin-build/<date>-<pid>/<Id>/<Runtime|Editor>/`. La compilation précédente est supprimée quand la suivante est installée, une compilation ratée tout de suite.
- La copie vers `Binaries/` n'a lieu qu'après le succès de **toutes** les compilations. Elle prend les DLL, `.pdb`, `.deps.json` et `runtimes/`, sauf les assemblies du moteur. Un `.csproj` sans `Private=false` est ainsi toléré.
- Si la copie échoue parce qu'un fichier est tenu, l'éditeur avertit et charge la sortie de compilation, comme aujourd'hui (`EditorScriptReloadCoordinator.cs:168-171`).
- Un module sans `Csproj` est utilisé tel quel.
- « À jour » compare les sources de chaque `.csproj` à la DLL du module, avec la règle actuelle (`EditorScriptReloadCoordinator.cs:22-65`).
- À l'ouverture d'un projet, une DLL absente dont le `Csproj` existe n'est pas compilée d'office. Le plugin échoue et le message propose `Build Scripts`.
- `CasaEngine.EnginePath.props` est aussi écrit à côté de chaque `Csproj` de plugin qui l'importe.

L'éditeur charge toujours une copie fantôme du dossier entier du module, dépendances privées comprises. Les fichiers de `Binaries/` restent donc remplaçables. Les copies d'un éditeur sont dans un seul dossier temporaire, marqué par un fichier gardé ouvert ; l'éditeur suivant supprime les dossiers dont le marqueur est libre.

### 10. La partie éditeur reste hors du jeu livré

Quatre barrières :

1. **Lecture.** Le runtime ne lit pas la section `Editor`. L'absence des fichiers éditeur n'est ni une erreur ni un avertissement.
2. **Dossiers.** Les binaires éditeur sont seuls dans leur dossier. Une règle suffit à les exclure :

   ```xml
   <None Update="Content\Plugins\**\Binaries\Editor\**;Content\Plugins\**\Source\**">
     <CopyToOutputDirectory>Never</CopyToOutputDirectory>
   </None>
   ```

3. **Références.** L'éditeur refuse un module runtime qui référence `CasaEngine.Editor`, `CasaEngine.Editor.Extensibility`, `CasaEngine.EditorServices` ou un module éditeur. L'erreur apparaît chez l'auteur, pas chez le joueur.
4. **Preuve.** Un test charge le sample avec la politique du launcher, après suppression de `Binaries/Editor`.

Le moteur n'a pas d'outil de packaging. L'exclusion finale reste une règle du projet qui livre. Un hôte dont le `.csproj` copie tout `Content\**` doit ajouter la règle ci-dessus.

### 11. Fichiers et parallélisme

`GameEditor.cs` est commun à E2, E3 et E4. Le code des plugins va dans `GameEditor.Plugins.cs`. Une seule tâche de ce changement (4.1) pose tous les appels d'une ligne dans `GameEditor.cs`. Les suivantes ne modifient que le fichier partiel.

L'ordre d'intégration sur les fichiers communs est fixé entre les changements :

| Fichier | Ordre |
|---|---|
| `ProjectSettings.cs`, `ProjectSettingsHelper.cs` | E4 4.1, puis 1.2 et 1.5 |
| `CasaEngineGame.cs` | E4 1.1, 1.4, 1.5, puis 1.7 |
| `AssetLoaderRegistry.cs` | E1 3.1 puis 1.6, ou l'inverse, jamais ensemble |
| `GameEditor.cs` | 4.1 à 4.4, puis E3 E.2 et E.3, puis E4 5.3 à 5.5 (et 5.1, 5.2 s'ils le modifient) |

`WorldViewportPanel.cs` n'est pas modifié par ce changement. E3 E.1 peut donc avancer en même temps que le lot 4.

### 12. Schémas typés et loaders d'un plugin

```csharp
public interface IPluginAssetRegistry
{
    IDisposable RegisterTypedDataSchema<T>(string schemaId, int version) where T : class;
    IDisposable RegisterAssetLoader(Type assetType, IAssetLoader loader);
}

public void Initialize(PluginContext context)
    => context.Assets.RegisterTypedDataSchema<SpinnerRules>("sample.spinner-rules", version: 1);
```

**Déclarer, puis appliquer.** L'appel enregistre une déclaration dans `GameSettings.PluginAssets`, et son retrait dans la portée du plugin. Le plugin ne reçoit pas le gestionnaire de contenu.

| Moment | Effet |
|---|---|
| Aucun gestionnaire attaché (launcher : les plugins sont initialisés avant les loaders, `CasaEngineGame.cs:538-541` puis `:656`) | La déclaration attend. Les doublons sont refusés tout de suite. |
| `CasaEngineGame.Initialize`, juste après `AssetLoaderRegistry.RegisterLoaders` (`:656`) et avant la première lecture d'asset (`:659`) | Le jeu attache son gestionnaire. Toutes les déclarations sont appliquées, dans l'ordre de chargement. |
| Gestionnaire déjà attaché (éditeur : projet ouvert ou plugins rechargés après la création du jeu hébergé) | La déclaration est appliquée immédiatement. |
| `CasaEngineGame.Dispose` | Le gestionnaire est détaché. |

L'ordre entre la création du jeu hébergé et l'ouverture du projet n'a donc pas d'importance. Conséquence pour un plugin : il ne lit aucun asset dans `Initialize`.

**Doublons.** Une clé de schéma ou un type de loader n'a qu'un propriétaire. Un type déjà pris par le moteur est refusé dès la déclaration : `AssetLoaderRegistry` publie en interne la liste des types qu'il inscrit. Si l'hôte a inscrit lui-même la même clé avant l'attache, l'attache lève une exception qui nomme la clé et le plugin.

**Retrait par l'hôte**, quand la portée est défaite (arrêt, rechargement, fermeture du projet, échec d'`Initialize`), sur chaque gestionnaire attaché :

1. libérer, parmi les documents qui portent ce schéma ou les assets du type de ce loader, ceux que personne ne tient. Les autres assets du cache ne sont pas touchés. Un `Dispose` qui échoue est écrit au journal et n'arrête rien ;
2. retirer les autres du cache ;
3. pour ceux encore tenus, avertir avec le plugin et l'identifiant de l'asset, sans les libérer sous leur utilisateur ;
4. retirer le schéma ou le loader, dans tous les cas. Une nouvelle inscription de la même clé réussit alors.

Une prise rendue après le retrait n'a plus d'effet : chaque `AssetHandle` garde le bail reçu, et non le seul identifiant. Sinon elle diminuerait le compte du nouvel asset de même identifiant.

**Cache JSON.** Chaque `TypedDataSchema<T>` possède ses `JsonSerializerOptions`, avec les réglages par défaut et son propre résolveur de types. La lecture et `TypedDataAssetSerializer` les utilisent. Le format ne change pas. Un test de déchargement vérifie l'effet.

Mesuré par 1.6 : ces options sont nécessaires, mais ne suffisent pas. `System.Text.Json` garde encore les accesseurs du type environ une seconde, et ne les lâche qu'à un usage suivant. Au déchargement dans l'éditeur, si un schéma a été retiré et que le contexte vit encore, l'hôte attend donc (moins de 2 s en tout), utilise une fois `JsonSerializer` sur un type du moteur, puis vérifie de nouveau. Sinon, aucun coût. Si le contexte vit toujours : l'avertissement actuel, et le rechargement continue. Cela repose sur un comportement **mesuré sur .NET 9.0.23, non documenté**. Décision technique de l'orchestrateur du 2026-12-23, pas de l'auteur. *Écartés* : la réflexion sur les membres internes de `System.Text.Json`, et un résolveur écrit à la main.

Pendant qu'un ancien contexte vit encore, le nouveau chargement n'est pas touché : `ElementFactory` ne lit que les assemblies inscrits. Deux recherches parcourent tous les assemblies du processus. Celle des commandes distantes est corrigée par 2.6. Celle de MGUI (`ThemeDefinitionBuilder.ResolveControlType`) n'est pas modifiée. **Limite** : un thème qui nomme une classe de contrôle définie par un plugin peut échouer avec « Multiple control types matched » tant que l'ancien contexte vit.

Limites : un objet d'un type de plugin mis en cache par `Register` ou `Replace` sans loader déclaré n'est pas connu de l'hôte. Le plugin confie alors son retrait à `Registrations`. Une prise ou un objet lu par `ReadData` et gardé dans un champ statique retient toujours l'ancien contexte.

**Hôte qui ne charge pas le plugin.** Un exécutable, un cuiseur d'assets ou un banc d'essai peut référencer l'assembly du jeu à la compilation, sans passer par `PluginManager`. Il appelle alors la même fonction d'inscription que le plugin :

```csharp
// In the game assembly: the only place that lists the schemas.
public static class SampleAssets
{
    public static void Register(IPluginAssetRegistry assets)
        => assets.RegisterTypedDataSchema<SpinnerRules>("sample.spinner-rules", version: 1);
}

// Plugin host.                        // Direct host, before its first asset is read.
SampleAssets.Register(context.Assets); SampleAssets.Register(new HostAssetRegistry(game.AssetContentManager));
```

- `HostAssetRegistry` inscrit tout de suite sur le gestionnaire reçu. Celui du jeu existe dès la construction de `CasaEngineGame` (`:43`), donc l'appel peut précéder `Initialize`. Un outil sans jeu passe son propre `AssetContentManager`.
- Mêmes refus : clé déjà prise, ou type de loader du moteur. Mêmes retraits, par les `IDisposable` rendus. Un exécutable qui ne recharge rien peut les ignorer.
- Un hôte choisit **un** des deux chemins. Si le projet qu'il ouvre charge aussi le plugin, il n'appelle pas la fonction. Faire les deux est une erreur qui nomme la clé ; aucun doublon n'est toléré en silence.
- `IPluginAssetRegistry` et `HostAssetRegistry` arrivent dès la tâche 1.6, sans attendre le gestionnaire de plugins.

**Zéro négatif.** `ReadNumber` garde le littéral en texte brut (`JRaw`, le mécanisme existant) quand il commence par `-` et que sa valeur est nulle, avant la branche des entiers. Le document, `ReadData`, `TypedDataAssetSerializer` et la sauvegarde gardent ainsi le signe. Un réel dont la forme décimale se relit avec d'autres bits garde aussi son littéral (1.9 : `-27384270077297920000.0` se relit un bit à côté de `-2.738427007729792E+19`). Les autres nombres ne changent pas.

`TypedDataSchemas.Register` et `AssetContentManager.RegisterAssetLoader` restent publics et inchangés pour le code de l'hôte. Un plugin qui les appelle directement n'est pas nettoyé.

*Écarté* : donner le gestionnaire à `Initialize`, car il n'est pas prêt dans le launcher. *Écarté* : vider tout le cache au rechargement, car les textures et les modèles du moteur seraient relus pour rien.

## Risks / Trade-offs

- **Un type de plugin reste référencé après le rechargement** → l'hôte défait toutes les portées ; tests de déchargement par registre ; avertissement et limite documentée.
- **Caches par type dans MGUI ou dans l'inspecteur** → corrigé dans MGUI 83f8ea3d et par 7.15 et 7.16, sauf les cas listés dans « Limite : l'ancien code peut rester en mémoire » (décision 8).
- **Compiler plusieurs projets gèle l'éditeur plus longtemps** → même comportement synchrone qu'aujourd'hui, seulement si les sources ont changé. La compilation asynchrone est une suite possible.
- **Une dépendance native ne se décharge pas toujours** → la copie fantôme évite de bloquer `Binaries/`.
- **Contrat d'éditeur trop étroit** → ajouts de membres par nouvelles interfaces, pour ne pas casser un plugin existant.
- **Un asset d'un type de plugin reste tenu pendant le rechargement** (panneau d'aperçu, champ statique) → avertissement qui nomme l'asset ; l'ancien contexte reste en mémoire, le nouveau code est actif.
- **`System.Text.Json` peut avoir d'autres caches internes** → mesuré par le test de déchargement de 1.6. S'il échoue malgré des options par schéma : ⚠️, question, arrêt.
- **Conflits avec E3 et E4 dans `GameEditor.cs`** → ordre fixé en décision 11. Contrepartie : 1.7 attend E4 1.5.

## Migration Plan

Rien à migrer : la clé est facultative. Pour adopter les plugins, un projet crée un manifeste, l'ajoute à `Plugins`, et vide `GameplayDllName` si son gameplay devient un plugin. Le retour arrière est l'opération inverse ; les mondes et les assets ne changent pas.

## Points ouverts

Aucun.

## Sources

Pages officielles, lues avec un outil de lecture web.

[U1]: https://dev.epicgames.com/documentation/en-us/unreal-engine/plugins-in-unreal-engine
[U2]: https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Projects/EHostType__Type
[U3]: https://dev.epicgames.com/documentation/en-us/unreal-engine/setting-up-editor-modules-for-customizing-the-editor-in-unreal-engine
[Y1]: https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/cus-pkg-development/cus-asmdef
[Y2]: https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/assembly-definition-files/assembly-definitions-creating
[Y3]: https://docs.unity.com/en-us/engine/6000.0/manual/get-started/project-configuration/special-folders
[Y4]: https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/script-compilation/assembly-definition-files/assembly-definitions-referencing
[G1]: https://docs.godotengine.org/en/stable/tutorials/plugins/editor/making_plugins.html
[G2]: https://docs.godotengine.org/en/stable/classes/class_editorplugin.html
[N1]: https://learn.microsoft.com/en-us/dotnet/api/system.reflection.assembly.loadfile
[N2]: https://learn.microsoft.com/en-us/dotnet/core/dependency-loading/understanding-assemblyloadcontext
[N3]: https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability
[N4]: https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/configure-options
