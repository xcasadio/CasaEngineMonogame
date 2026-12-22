# Scaffolding du projet C# gameplay

> **Status:** Partial
> **Verified against:** `6d3557a9`
> **Summary:** `CreateProject` generates a gameplay Visual Studio project (csproj, sln, starter code) that references the editor installation DLLs, wires the project settings and builds once. The NuGet migration (phase 2) is design only.
> **Code:** `EditorGameplayProjectScaffolder`, `EditorProjectAuthoringService`, `EditorScriptReloadCoordinator`

L'éditeur génère un projet Visual Studio de gameplay (`.csproj` + `.sln` + code de départ), câble les
settings, et le pipeline existant (build sur Play, hot reload, DLL canonique — voir
[play-in-editor.md](play-in-editor.md)) fonctionne sans étape manuelle.

La phase 1 (le csproj référence les DLL de l'installation de l'éditeur) est implémentée. La phase 2
(migration de la référence moteur vers des packages NuGet) n'existe pas dans le code : voir
[gameplay-csproj-scaffolding-design-notes.md](gameplay-csproj-scaffolding-design-notes.md), qui contient aussi
le positionnement par rapport à Unity, Godot, Stride et Flax, et les risques ouverts.

## Pipeline

| Maillon | Rôle |
| --- | --- |
| `EditorProjectAuthoringService.CreateProject` | écrit le `.json` projet, `DefaultWorld`, le catalogue d'assets, appelle le scaffolder, câble les settings, lance le premier build |
| `EditorGameplayProjectScaffolder.Scaffold` | génère `Gameplay/`, le `.sln` et les sources de départ |
| `EditorGameplayProjectScaffolder.EnsureEnginePathProps` | écrit ou régénère `CasaEngine.EnginePath.props` |
| `ProjectSettings.GameplayCsprojName` / `GameplayDllName` | renseignés par `CreateProject` à partir du résultat du scaffolder |
| `EditorScriptBuildService` | `dotnet build` hors process vers `.casaeditor/script-build/<timestamp>/` |
| `EditorScriptReloadCoordinator` | rebuild + rechargement sur Play (`TryRebuildAndReload`) ; `TryBuildCanonicalDll` (build + rafraîchissement de la DLL canonique sans chargement) ; `RefreshCanonicalGameplayDll` copie `dll` + `pdb` vers `GameplayDllName` |
| `AssemblyManager.Load` | charge la DLL canonique et instancie l'`IPlugin` ; appelle `Initialize(PluginContext)` s'il implémente `IPluginWithContext` ([launch-arguments.md](../engine/launch-arguments.md)) |

Les projets écrits à la main (ex. `Projects/CasaEngine.RPGDemo`, `Projects/SandBoxGame`) utilisent un
`ProjectReference` vers les sources du moteur : ce mode reste supporté pour le développement dans le repo.

## Principes

1. **Généré une fois, possédé par l'utilisateur** : `.csproj`, `.sln`, `.gitignore` et sources de
   départ ne sont créés que par `Scaffold`. Quand le csproj gameplay existe déjà, `Scaffold` n'en réécrit aucun
   (`ScaffoldResult.Skipped = true`).
2. **La référence moteur est isolée** dans `CasaEngine.EnginePath.props`, machine-local, gitignoré. C'est le seul
   fichier que l'éditeur réécrit après le scaffolding (`EnsureEnginePathProps`).
3. **Aucun nouveau mécanisme de build** : le scaffolding produit ce que `EditorScriptBuildService` et
   `EditorScriptReloadCoordinator` consomment.
4. **Fail-soft** : un projet sans csproj gameplay (assets purs) reste valide ; l'ouverture ne le régénère pas
   (`EnsureGameplayEnginePathProps` sort si `GameplayCsprojName` est vide ou si le fichier n'existe pas).

## Structure générée

```text
MonProjet/
├── MonProjet.json
├── DefaultWorld.world
├── AssetInfos.json
├── MonProjet.sln                       (généré une fois, possédé par l'utilisateur)
└── Gameplay/
    ├── MonProjet.Gameplay.csproj       (généré une fois, possédé par l'utilisateur)
    ├── CasaEngine.EnginePath.props     (machine-local, régénérable par l'éditeur)
    ├── .gitignore                      (bin/, obj/, CasaEngine.EnginePath.props)
    ├── GamePlugin.cs                   (IPluginWithContext minimal)
    └── Scripts/
        └── SampleProxy.cs              (GameplayProxy d'exemple)
```

Le nom du projet est transformé en identifiant C# (`SanitizeIdentifier`) : tout caractère qui n'est ni lettre,
ni chiffre, ni `_` devient `_`, un chiffre en tête est préfixé par `_`, un résultat vide devient `Game`. Le nom
du `.sln` reprend le nom brut du projet.

### `MonProjet.Gameplay.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="CasaEngine.EnginePath.props" Condition="Exists('CasaEngine.EnginePath.props')" />
  <PropertyGroup>
    <TargetFramework>net9.0-windows</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <OutputType>Library</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <AssemblyName>MonProjet.Gameplay</AssemblyName>
    <RootNamespace>MonProjet.Gameplay</RootNamespace>
  </PropertyGroup>
  <Target Name="EnsureCasaEnginePath" BeforeTargets="ResolveAssemblyReferences" Condition="'$(CasaEnginePath)' == ''">
    <Error Text="CasaEnginePath est introuvable : ouvrez le projet dans l'éditeur CasaEngine (le fichier CasaEngine.EnginePath.props sera régénéré) ou définissez la variable d'environnement CASAENGINE_PATH." />
  </Target>
  <ItemGroup>
    <Reference Include="CasaEngine">
      <HintPath>$(CasaEnginePath)\CasaEngine.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <!-- idem pour MonoGame.Framework et Newtonsoft.Json -->
  </ItemGroup>
</Project>
```

- **TFM explicite** : `EditorGameplayProjectScaffolder.TargetFramework` = `net9.0-windows`, maintenu à la main
  en accord avec `DotNetVersion` / `WindowsTargetFramework` du `Directory.Build.props` du repo : le projet
  généré vit hors du repo et n'en hérite pas. Le TFM est figé Windows, x64.
- **Références** : `CasaEngine`, `MonoGame.Framework`, `Newtonsoft.Json` (`EngineReferenceAssemblies`). Aucune
  autre DLL du dossier éditeur (par exemple `MGUI.Core`) n'est référencée : l'utilisateur l'ajoute à la main.
- **`Private=false`** : les DLL moteur ne sont pas copiées dans `bin/`. `ScriptAssemblyHost.ScriptLoadContext`
  (collectible) renvoie `null` pour une assembly déjà chargée dans le contexte par défaut (comparaison par nom
  simple), donc les assemblies partagées gardent leur identité du contexte par défaut ; les autres dépendances
  se résolvent par `AssemblyDependencyResolver` (`deps.json`).
- Pas de `MonoGame.Content.Builder.Task` dans le csproj généré.

### `CasaEngine.EnginePath.props` (machine-local)

```xml
<!-- Généré par l'éditeur CasaEngine. Machine-local : ne pas committer, ne pas éditer. -->
<Project>
  <PropertyGroup>
    <CasaEnginePath Condition="'$(CASAENGINE_PATH)' != ''">$(CASAENGINE_PATH)</CasaEnginePath>
    <CasaEnginePath Condition="'$(CasaEnginePath)' == ''">C:\chemin\vers\CasaEngine.Editor</CasaEnginePath>
  </PropertyGroup>
</Project>
```

- Le chemin en dur est `AppContext.BaseDirectory` au moment de la génération.
- La variable d'environnement `CASAENGINE_PATH` a priorité (CI, machine sans éditeur, installation déplacée).
- **Régénération à l'ouverture** : `EditorProjectAuthoringService.LoadProject` appelle `EnsureEnginePathProps`
  quand le csproj gameplay existe. Le fichier est réécrit (log info) s'il manque ou si le chemin en dur qu'il
  contient n'est plus un dossier contenant `CasaEngine.dll`. Une erreur à cette étape est un avertissement, elle
  n'empêche pas l'ouverture.
- Un build Visual Studio hors éditeur après déplacement de l'installation échoue avec le message de la cible
  `EnsureCasaEnginePath`.

### `MonProjet.sln`

Généré par template texte (format 12.00, un seul projet, GUID de projet tiré au scaffolding par
`Guid.NewGuid()`), hors ligne, sans `dotnet new`.

### Code de départ

`GamePlugin.cs` : classe `GamePlugin : IPluginWithContext` (namespace `MonProjet.Gameplay`), que `AssemblyManager.Load`
recherche, avec un `Initialize()` vide que le moteur n'appelle pas et un `Initialize(PluginContext context)` vide, appelé
à sa place : `context.LaunchArguments` porte les arguments qui suivent le fichier de projet sur la ligne de commande du
lanceur, vides dans l'éditeur (ADR-0330, [launch-arguments.md](../engine/launch-arguments.md)).

`Scripts/SampleProxy.cs` : un `SampleProxy : GameplayProxy` (namespace `MonProjet.Gameplay.Scripts`) dont les
overrides (`InitializeWithWorld`, `Update`, `Draw`, `OnHit`, `OnHitEnded`, `OnBeginPlay`, `OnEndPlay`) sont vides
et dont `Clone` renvoie un nouveau `SampleProxy`. Il s'assigne à une entité via `script_class_name`, par son
**nom complet** (namespace compris, casse exacte, ADR-0075). `ElementFactory.CreateScriptObject` résout le type
dans les assemblies de script enregistrées (`ElementFactory.RegisterScriptAssembly`, appelée par
`EditorScriptAssemblyService` côté éditeur et par `AssemblyManager` côté runtime) : un nom court ou inconnu lève
`ScriptTypeResolutionException`.

## Câblage des settings et premier build

À la fin de `CreateProject`, après le scaffolding :

- `GameplayCsprojName = "Gameplay/MonProjet.Gameplay.csproj"` ;
- `GameplayDllName = "MonProjet.Gameplay.dll"` (DLL canonique à la racine du projet, entretenue par
  `RefreshCanonicalGameplayDll`) ;
- si `GameSettings.ProjectSettings` n'est pas l'instance passée par `runtimeContext`, les deux valeurs sont
  aussi copiées dans `GameSettings.ProjectSettings`, puis `SaveProject` et le catalogue sont sauvegardés ;
- **premier build** (paramètre `buildGameplayProject`, `true` par défaut) via
  `EditorScriptReloadCoordinator.TryBuildCanonicalDll` : build et rafraîchissement de la DLL canonique **sans**
  chargement d'assembly, pour ne pas verrouiller le fichier via le chargeur par défaut. Fail-soft : un échec
  (pas de SDK .NET, etc.) ou une exception est loggé en avertissement, le projet reste utilisable et le Play
  suivant retentera.

`RefreshCanonicalGameplayDll` ne copie que `dll` + `pdb` ; les dépendances NuGet propres au gameplay restent
dans `.casaeditor/script-build/<timestamp>/`.

## Impacts sur l'existant

- `ContentBrowserConfig.ExcludedDirectories` vaut `bin`, `obj`, `.git`, `.casaeditor`, `.vs`.
- Le runtime standalone charge `GameplayDllName` par `AssemblyManager.Load`, avec le chargeur par défaut
  `Assembly.LoadFile`.
- Le SDK .NET est requis sur la machine pour `EditorScriptBuildService`.
- Tests : `CasaEngine.Tests/EditorServices/EditorGameplayProjectScaffolderTests.cs` et
  `EditorProjectAuthoringServiceTests.cs` (ces derniers appellent `CreateProject` avec
  `buildGameplayProject: false`).

## Points d'entrée dans le code

| Élément | Fichier |
| --- | --- |
| Création de projet, régénération du props à l'ouverture | `CasaEngine.EditorServices/EditorProjectAuthoringService.cs` |
| Scaffolder | `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs` |
| Settings gameplay | `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs` |
| Build hors process | `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs` |
| Orchestration rebuild/reload | `CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs` |
| ALC collectible | `CasaEngine/Engine/Plugins/ScriptAssemblyHost.cs` |
| Chargement runtime (`IPlugin`) | `CasaEngine/Engine/Plugins/AssemblyManager.cs` |
| Résolution des types scripts | `CasaEngine/Framework/Assets/ElementFactory.cs` |
| Exclusions content browser | `CasaEngine.Editor/ContentBrowser/ContentBrowserConfig.cs` |
| Exemple de csproj manuel (mode in-repo) | `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj` |
