# Scaffolding of the gameplay C# project

> **Status:** Partial
> **Verified against:** `6d3557a9`; the English texts of the generated files against `16a193154 + this change`; the escaping of the engine path against `9d964da6a + this change`
> **Verification:** manual check missing
> **Summary:** `CreateProject` generates a gameplay Visual Studio project (csproj, sln, starter code) that references the editor installation DLLs, wires the project settings and builds once. The NuGet migration (phase 2) is design only.
> **Code:** `EditorGameplayProjectScaffolder`, `EditorProjectAuthoringService`, `EditorScriptReloadCoordinator`

The editor generates a gameplay Visual Studio project (`.csproj` + `.sln` + starter code), wires the settings, and the existing pipeline (build on Play, hot reload, canonical DLL; see [play-in-editor.md](play-in-editor.md)) works without a manual step. How to use it from the editor is in [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md); the internals of the build and the reload are in [the architecture page](../architecture/scripting-and-coroutines.md).

Phase 1 (the csproj references the DLLs of the editor installation) is implemented. Phase 2 (migration of the engine reference to NuGet packages) does not exist in the code: see [gameplay-csproj-scaffolding-design-notes.md](gameplay-csproj-scaffolding-design-notes.md), which also holds the positioning against Unity, Godot, Stride and Flax, and the open risks.

## Pipeline

| Link | Role |
| --- | --- |
| `EditorProjectAuthoringService.CreateProject` | writes the project `.json`, `DefaultWorld`, the asset catalog, calls the scaffolder, wires the settings, runs the first build |
| `EditorGameplayProjectScaffolder.Scaffold` | generates `Gameplay/`, the `.sln` and the starter sources |
| `EditorGameplayProjectScaffolder.EnsureEnginePathProps` | writes or regenerates `CasaEngine.EnginePath.props` |
| `ProjectSettings.GameplayCsprojName` / `GameplayDllName` | set by `CreateProject` from the result of the scaffolder |
| `EditorScriptBuildService` | out-of-process `dotnet build` into `.casaeditor/script-build/<date-time>-<id>/` |
| `EditorScriptReloadCoordinator` | rebuild + reload on Play (`TryRebuildAndReload`); `TryBuildCanonicalDll` (build + refresh of the canonical DLL without loading); `RefreshCanonicalGameplayDll` copies `dll` + `pdb` to `GameplayDllName` |
| `AssemblyManager.Load` | loads the canonical DLL and creates the `IPlugin`; calls `Initialize(PluginContext)` if it implements `IPluginWithContext` ([launch-arguments.md](../engine/launch-arguments.md)) |

The hand-written projects (for example `Projects/CasaEngine.RPGDemo`, `Projects/SandBoxGame`) use a `ProjectReference` to the engine sources: this mode stays supported for development inside the repository.

## Principles

1. **Generated once, owned by the user**: `.csproj`, `.sln`, `.gitignore` and starter sources are only created by `Scaffold`. When the gameplay csproj already exists, `Scaffold` rewrites none of them (`ScaffoldResult.Skipped = true`).
2. **The engine reference is isolated** in `CasaEngine.EnginePath.props`, machine-local, git-ignored. It is the only file the editor rewrites after the scaffolding (`EnsureEnginePathProps`).
3. **No new build mechanism**: the scaffolding produces what `EditorScriptBuildService` and `EditorScriptReloadCoordinator` consume.
4. **Fail-soft**: a project without a gameplay csproj (assets only) stays valid; opening it does not generate one (`EnsureGameplayEnginePathProps` returns if `GameplayCsprojName` is empty or if the file does not exist).

## Generated structure

```text
MyProject/
├── MyProject.json
├── DefaultWorld.world
├── AssetInfos.json
├── MyProject.sln                       (generated once, owned by the user)
└── Gameplay/
    ├── MyProject.Gameplay.csproj       (generated once, owned by the user)
    ├── CasaEngine.EnginePath.props     (machine-local, regenerable by the editor)
    ├── .gitignore                      (bin/, obj/, CasaEngine.EnginePath.props)
    ├── GamePlugin.cs                   (minimal IPluginWithContext)
    └── Scripts/
        └── SampleProxy.cs              (sample GameplayProxy)
```

The project name is turned into a C# identifier (`SanitizeIdentifier`): every character that is neither a letter, nor a digit, nor `_` becomes `_`, a leading digit is prefixed with `_`, an empty result becomes `Game`. The name of the `.sln` keeps the raw project name.

### `MyProject.Gameplay.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="CasaEngine.EnginePath.props" Condition="Exists('CasaEngine.EnginePath.props')" />
  <PropertyGroup>
    <TargetFramework>net9.0-windows</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <OutputType>Library</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <AssemblyName>MyProject.Gameplay</AssemblyName>
    <RootNamespace>MyProject.Gameplay</RootNamespace>
  </PropertyGroup>
  <Target Name="EnsureCasaEnginePath" BeforeTargets="ResolveAssemblyReferences" Condition="'$(CasaEnginePath)' == ''">
    <Error Text="CasaEnginePath is not found: open the project in the CasaEngine editor (CasaEngine.EnginePath.props is written again), or set the CASAENGINE_PATH environment variable." />
  </Target>
  <ItemGroup>
    <Reference Include="CasaEngine">
      <HintPath>$(CasaEnginePath)\CasaEngine.dll</HintPath>
      <Private>false</Private>
    </Reference>
    <!-- same for MonoGame.Framework and Newtonsoft.Json -->
  </ItemGroup>
</Project>
```

- **Explicit TFM**: `EditorGameplayProjectScaffolder.TargetFramework` = `net9.0-windows`, kept by hand in line with `DotNetVersion` / `WindowsTargetFramework` of the `Directory.Build.props` of the repository: the generated project lives outside the repository and does not inherit it. The TFM is fixed to Windows, x64.
- **References**: `CasaEngine`, `MonoGame.Framework`, `Newtonsoft.Json` (`EngineReferenceAssemblies`). No other DLL of the editor folder (for example `MGUI.Core`) is referenced: the user adds it by hand.
- **`Private=false`**: the engine DLLs are not copied into `bin/`. `ScriptAssemblyHost.ScriptLoadContext` (collectible) returns `null` for an assembly already loaded in the default context (compared by simple name), so the shared assemblies keep the identity of the default context; the other dependencies are resolved by `AssemblyDependencyResolver` (`deps.json`).
- No `MonoGame.Content.Builder.Task` in the generated csproj.

### `CasaEngine.EnginePath.props` (machine-local)

```xml
<!-- Generated by the CasaEngine editor. Machine-local: do not commit, do not edit. -->
<Project>
  <PropertyGroup>
    <CasaEnginePath Condition="'$(CASAENGINE_PATH)' != ''">$(CASAENGINE_PATH)</CasaEnginePath>
    <CasaEnginePath Condition="'$(CasaEnginePath)' == ''">C:\path\to\CasaEngine.Editor</CasaEnginePath>
  </PropertyGroup>
</Project>
```

(The path of the last property is an example. A project generated by an older editor keeps the French comment until the props file is written again, and its French error message.)

- The hard-coded path is `AppContext.BaseDirectory` at the time of the generation. The file is written and read through the XML API, so a folder name that holds `&`, `'` or an accent gives a valid file that holds that exact path. The characters MSBuild would interpret, `%`, `$` and `@`, are written as `%25`, `%24` and `%40`, which MSBuild reads back as the folder name. One case stays broken: `%` followed by two hexadecimal digits (`a%20b`), which MSBuild still reads as a character (seen on 2026-12-31: the references are not found). The build of a project that lies under such a folder is refused with a message. A props file that is not valid XML, as an older editor wrote for a path with `&`, is written again.
- The environment variable `CASAENGINE_PATH` has priority (CI, machine without editor, moved installation).
- **Regeneration on open**: `EditorProjectAuthoringService.LoadProject` calls `EnsureEnginePathProps` when the gameplay csproj exists. The file is rewritten (info log) if it is missing or if the hard-coded path it holds is no longer a folder that contains `CasaEngine.dll`. An error at this step is a warning, it does not prevent the project from opening.
- A Visual Studio build outside the editor, after the installation was moved, fails with the message of the `EnsureCasaEnginePath` target.

### `MyProject.sln`

Generated from a text template (format 12.00, a single project, project GUID drawn at the scaffolding by `Guid.NewGuid()`), offline, without `dotnet new`.

### Starter code

`GamePlugin.cs`: class `GamePlugin : IPluginWithContext` (namespace `MyProject.Gameplay`), which `AssemblyManager.Load` looks for, with an empty `Initialize()` that the engine does not call and an empty `Initialize(PluginContext context)`, called in its place: `context.LaunchArguments` carries the arguments that follow the project file on the command line of the launcher, empty in the editor (ADR-0330, [launch-arguments.md](../engine/launch-arguments.md)).

`Scripts/SampleProxy.cs`: a `SampleProxy : GameplayProxy` (namespace `MyProject.Gameplay.Scripts`) whose overrides (`InitializeWithWorld`, `Update`, `Draw`, `OnHit`, `OnHitEnded`, `OnBeginPlay`, `OnEndPlay`) are empty and whose `Clone` returns a new `SampleProxy`. It is assigned to an entity through `script_class_name`, by its **full name** (namespace included, exact case, [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md)). `ElementFactory.CreateScriptObject` resolves the type in the registered script assemblies (`ElementFactory.RegisterScriptAssembly`, called by `EditorScriptAssemblyService` on the editor side and by `AssemblyManager` on the runtime side): a short or unknown name throws `ScriptTypeResolutionException`, except in the editor preview, where it is logged as a warning and the owner keeps no script.

## Wiring of the settings and first build

At the end of `CreateProject`, after the scaffolding:

- `GameplayCsprojName = "Gameplay/MyProject.Gameplay.csproj"`;
- `GameplayDllName = "MyProject.Gameplay.dll"` (canonical DLL at the root of the project, maintained by `RefreshCanonicalGameplayDll`);
- if `GameSettings.ProjectSettings` is not the instance passed through `runtimeContext`, the two values are also copied into `GameSettings.ProjectSettings`, then `SaveProject` and the catalog are saved;
- **first build** (parameter `buildGameplayProject`, `true` by default) through `EditorScriptReloadCoordinator.TryBuildCanonicalDll`: build and refresh of the canonical DLL **without** loading an assembly, so as not to lock the file through the default loader. Fail-soft: a failure (no .NET SDK, and so on) or an exception is logged as a warning, the project stays usable and the next Play tries again.

A project that has a gameplay csproj and was never built here (no `.casaeditor/script-build` and no `.casaeditor/plugin-build` folder) opens without error: the Logs panel says `Gameplay scripts not built yet, Play builds them`. Once a build has run, a failed one included, a missing DLL is logged as the error `Gameplay assembly not found`. The same holds with enabled plugins ([editor-plugins.md](editor-plugins.md)).

`RefreshCanonicalGameplayDll` copies only `dll` + `pdb`; the NuGet dependencies of the gameplay stay in `.casaeditor/script-build/<date-time>-<id>/`.

## Impact on the existing code

- `ContentBrowserConfig.ExcludedDirectories` is `bin`, `obj`, `.git`, `.casaeditor`, `.vs`.
- The standalone runtime loads `GameplayDllName` with `AssemblyManager.Load`, with the default loader `Assembly.LoadFile`.
- The .NET SDK is required on the machine for `EditorScriptBuildService`.
- Tests: `CasaEngine.Tests/EditorServices/EditorGameplayProjectScaffolderTests.cs` and `EditorProjectAuthoringServiceTests.cs` (the latter call `CreateProject` with `buildGameplayProject: false`). `Scaffold_WithRealEngineInstallation_ProducesACsprojThatCompiles` generates a project and builds it with `EditorScriptBuildService`; it passed on 2026-12-23, as did the 19 test cases of `EditorProjectAuthoringServiceTests`.

## Limitations

- Not verified: `New Project` in the running editor, and the opening of the generated `.sln` in Visual Studio. The generation and the build are covered by the tests above only.
- The first build of `CreateProject` is not covered by a test that goes through `CreateProject` (see the design notes).
- `CreateProject` refuses a folder that already holds `AssetInfos.json`, `DefaultWorld.world` or `<Name>.json` (`EditorProjectAuthoringService.FindExistingProjectFile`). Outside the Debug configuration it swallows every other exception without a log (the first build has its own `catch`, which logs a warning) (D13). See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).

## Entry points in the code

| Item | File |
| --- | --- |
| Project creation, regeneration of the props on open | `CasaEngine.EditorServices/EditorProjectAuthoringService.cs` |
| Scaffolder | `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs` |
| Gameplay settings | `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs` |
| Out-of-process build | `CasaEngine.EditorServices/Scripting/EditorScriptBuildService.cs` |
| Rebuild/reload orchestration | `CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs` |
| Collectible ALC | `CasaEngine/Engine/Plugins/ScriptAssemblyHost.cs` |
| Runtime loading (`IPlugin`) | `CasaEngine/Engine/Plugins/AssemblyManager.cs` |
| Resolution of the script types | `CasaEngine/Framework/Assets/ElementFactory.cs` |
| Content browser exclusions | `CasaEngine.Editor/ContentBrowser/ContentBrowserConfig.cs` |
| Example of a manual csproj (in-repository mode) | `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj` |
