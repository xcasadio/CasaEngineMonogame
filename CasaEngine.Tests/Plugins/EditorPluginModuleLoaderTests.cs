using CasaEngine.EditorServices.Configuration;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>How the editor loads the modules of the plugins: checks, copies, and the move from a project to another.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorPluginModuleLoaderTests : IDisposable
{
    private readonly PluginTestProject _project = new();
    private readonly PluginManager _manager = new() { FailurePolicy = PluginFailurePolicy.Continue };
    private readonly EditorPluginModuleLoader _loader;
    private readonly List<string> _warnings = new();
    private readonly WarningLogger _logger;

    public EditorPluginModuleLoaderTests()
    {
        _loader = new EditorPluginModuleLoader(_manager);
        _logger = new WarningLogger(_warnings);
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        _logger.IsActive = false;
        _manager.Unload();
        _project.Dispose();
    }

    [Fact]
    public void ModulesAreLoadedFromCopies_SoTheirFilesStayReplaceable()
    {
        string runtime = _project.AddPlugin("Copied", PluginTestProject.ReportingPlugin("Copied") + " public class CopiedType { }");
        string editor = _project.AddEditorModule("Copied", "public class CopiedEditor { public CopiedType Edited; }", runtime);

        Load();
        AssertEditorTypeSharesTheRuntimeModule();

        // Open files could not be written.
        File.WriteAllBytes(runtime, File.ReadAllBytes(runtime));
        File.Delete(editor);
        Assert.True(_manager.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AssertEditorTypeSharesTheRuntimeModule()
    {
        var module = Assert.Single(_loader.LoadEditorModules());
        Assert.Null(module.Failure);
        Assert.Same(_manager.Plugins[0].RuntimeAssembly, module.Assembly!.GetType("CopiedEditor")!.GetField("Edited")!.FieldType.Assembly);
    }

    [Fact]
    public void APrivateDependency_IsCopiedWithTheModule()
    {
        string library = PluginTestCompiler.Compile(Path.Combine(_project.Path, "Library"), "PrivateLibrary", "public class PrivateType { public static string Name => \"private\"; }");
        string runtime = _project.AddPlugin("Owner", PluginTestProject.ReportingPlugin("Owner", "Events.Add(PrivateType.Name);"), null, library);
        File.Copy(library, Path.Combine(Path.GetDirectoryName(runtime)!, "PrivateLibrary.dll"));

        Load();

        Assert.Null(_manager.Plugins[0].Error);
        Assert.Contains("private", _project.Events);
    }

    [Fact]
    public void ARuntimeModuleThatReferencesTheEditor_IsRefusedWithTheName()
    {
        _project.AddPlugin("Inverted", "public class Wrong { public CasaEngine.EditorServices.History.IEditorCommand Command; }", null,
            typeof(EditorProjectAuthoringService).Assembly.Location);

        Load();

        Assert.Equal(LoadedPluginState.Failed, _manager.Plugins[0].State);
        Assert.Contains("'CasaEngine.EditorServices'", _manager.Plugins[0].Error.Message);
    }

    [Fact]
    public void ARuntimeModuleThatReferencesAnEditorModule_IsRefusedWithTheName()
    {
        _project.AddPlugin("First", PluginTestProject.ReportingPlugin("First"));
        string editor = _project.AddEditorModule("First", "public class FirstEditor { }");
        _project.AddPlugin("Second", "public class Wrong { public FirstEditor Editor; }", new[] { "First" }, editor);

        Load();

        Assert.Equal(LoadedPluginState.Loaded, _manager.Plugins[0].State);
        Assert.Contains("'First.Editor'", _manager.Plugins[1].Error.Message);
    }

    [Fact]
    public void AnEditorModuleThatReferencesTheEditorExecutable_IsLoadedWithAWarning()
    {
        _project.AddPlugin("Reaching", PluginTestProject.ReportingPlugin("Reaching"));
        _project.AddEditorModule("Reaching", "public class ReachingEditor { public CasaEngine.Editor.EditorSelection Selection; }",
            typeof(CasaEngine.Editor.EditorSelection).Assembly.Location);

        Load();
        AssertAllEditorModulesLoaded();

        Assert.Contains(_warnings, warning => warning.Contains("'Reaching'") && warning.Contains("not a supported API"));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AssertAllEditorModulesLoaded()
        => Assert.All(_loader.LoadEditorModules(), module => Assert.Null(module.Failure));

    [Fact]
    public void AnEditorModuleThatReferencesAnUndeclaredPlugin_IsRefused_AndTheRuntimePartStays()
    {
        string shared = _project.AddPlugin("Shared", "public class SharedType { }");
        _project.AddPlugin("User", PluginTestProject.ReportingPlugin("User"));
        _project.AddEditorModule("User", "public class UserEditor { public SharedType Shared; }", shared);

        Load();
        var module = Assert.Single(_loader.LoadEditorModules());

        Assert.Equal(PluginStage.Dependency, module.Failure!.Stage);
        Assert.Contains("'Shared.Runtime'", module.Failure.Message);
        Assert.Equal(LoadedPluginState.Loaded, module.Plugin.State);
    }

    [Fact]
    public void TwoModulesInOneFolder_AreRefused()
    {
        string runtime = _project.AddPlugin("Mixed", PluginTestProject.ReportingPlugin("Mixed"));
        string manifest = Path.Combine(_project.Path, "Plugins", "Mixed", "Mixed.casaplugin");
        var json = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(manifest));
        json["Editor"] = new Newtonsoft.Json.Linq.JObject { ["Assembly"] = "Binaries/Runtime/Tools/Mixed.Editor.dll" };
        File.WriteAllText(manifest, json.ToString());

        Load();

        Assert.True(File.Exists(runtime));
        Assert.Contains("Editor.Assembly", _manager.Plugins[0].Error.Message);
        Assert.Empty(_project.Events);
    }

    [Fact]
    public void AMissingEditorAssembly_FailsOnlyTheEditorModule()
    {
        _project.AddPlugin("Unbuilt", PluginTestProject.ReportingPlugin("Unbuilt"));
        File.Delete(_project.AddEditorModule("Unbuilt", "public class UnbuiltEditor { }"));

        Load();

        Assert.Contains("not found", Assert.Single(_loader.LoadEditorModules()).Failure!.Message);
        Assert.Equal(new[] { "Unbuilt start" }, _project.Events);
    }

    [Fact]
    public void MovingBetweenAProjectWithPluginsAndOneWithASingleAssembly_LeavesNoCodeBehind()
    {
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var previousLoader = GameSettings.AssemblyManager.AssemblyLoader;
        var manager = GameSettings.PluginManager;
        try
        {
            GameSettings.AssemblyManager.AssemblyLoader = EditorScriptAssemblyService.LoadShadowCopy;
            _ = new EditorPluginModuleLoader(manager);

            _project.AddPlugin("Moved", PluginTestProject.ReportingPlugin("Moved"));
            string pluginProject = SaveProject("WithPlugins.json", _project.Settings);

            using var single = new SingleAssemblyProject();
            string singleProject = SaveProject("Single.json", single.Settings, single.Path);

            EditorProjectAuthoringService.LoadProject(singleProject);
            Assert.True(EditorScriptAssemblyService.IsLoaded);
            Assert.Empty(manager.Plugins);

            EditorProjectAuthoringService.LoadProject(pluginProject);
            Assert.False(EditorScriptAssemblyService.IsLoaded);
            Assert.Equal("Moved", Assert.Single(manager.Plugins).Id);
            Assert.Equal(new[] { "Single start", "Single stop", "Single undo", "Moved start" }, _project.Events);

            EditorProjectAuthoringService.LoadProject(singleProject);
            Assert.True(EditorScriptAssemblyService.IsLoaded);
            Assert.Empty(manager.Plugins);

            EditorProjectAuthoringService.ClearProject();
            Assert.Equal(new[] { "Moved stop", "Moved undo", "Single start", "Single stop", "Single undo" }, _project.Events.Skip(4));
        }
        finally
        {
            manager.Unload();
            EditorScriptAssemblyService.Unload();
            manager.IsCollectible = false;
            manager.PrepareModule = null;
            manager.Loading = null;
            GameSettings.ProjectSettings.Plugins.Clear();
            GameSettings.ProjectSettings.GameplayDllName = string.Empty;
            GameSettings.AssemblyManager.AssemblyLoader = previousLoader;
            EngineEnvironment.ProjectPath = previousProjectPath;
        }
    }

    private string SaveProject(string name, ProjectSettings settings, string folder = null)
    {
        string path = Path.Combine(folder ?? _project.Path, name);
        ProjectSettingsJsonWriter.Save(path, settings);
        return path;
    }

    private void Load() => _manager.Load(_project.Settings, _project.Path);

    private sealed class SingleAssemblyProject : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-single-project-");

        public SingleAssemblyProject()
        {
            PluginTestCompiler.Compile(Path, "SingleGameplay", PluginTestProject.ReportingPlugin("Single"));
        }

        public string Path => _root.FullName;

        public ProjectSettings Settings { get; } = new() { GameplayDllName = "SingleGameplay.dll" };

        public void Dispose()
        {
            try
            {
                _root.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private sealed class WarningLogger(List<string> warnings) : ILogger
    {
        public bool IsActive { get; set; } = true;

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
            if (IsActive)
            {
                warnings.Add(msg);
            }
        }

        public void WriteError(string msg)
        {
        }
    }
}
