using CasaEngine.EditorServices.Configuration;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Engine;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The load, the failures and the stop of the plugins of a project (ADR-0406).</summary>
// The failures are tested in an unloadable context: a broken assembly of the default kind would stay in the test process.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginManagerTests : IDisposable
{
    private readonly PluginTestProject _project = new();
    private readonly PluginManager _manager = new() { IsCollectible = true };
    private readonly RecordingLogger _logs = new();

    public PluginManagerTests()
    {
        Logs.AddLogger(_logs);
    }

    [Fact]
    public void Plugins_StartAfterTheirDependencies_AndStopInReverse_WithTheGameplayAssemblyLast()
    {
        string shared = _project.AddPlugin("Shared", PluginTestProject.ReportingPlugin("Shared") + " public class SharedType { public static object Make() => new SharedType(); }");
        _project.Settings.Plugins.Clear();
        _project.AddPlugin("User", PluginTestProject.ReportingPlugin("User", "Events.Add((SharedType)SharedType.Make() != null ? \"User shares\" : \"no\");"), new[] { "Shared" }, shared);
        _project.Settings.Plugins.Add(new ProjectPluginReference { Path = "Plugins/Shared/Shared.casaplugin" });
        _project.AddGameplayAssembly("ManagerGameplay", PluginTestProject.ReportingPlugin("Game", "new SharedType();"), shared);

        Load();
        Assert.Equal(new[] { "Shared", "User" }, _manager.Plugins.Select(plugin => plugin.Id));
        Assert.All(_manager.Plugins, plugin => Assert.Equal(LoadedPluginState.Loaded, plugin.State));
        Assert.Equal(new[] { "Shared start", "User start", "User shares", "Game start" }, _project.Events);
        _project.Events.Clear();

        Assert.True(_manager.Unload());

        Assert.Equal(new[] { "Game stop", "Game undo", "User stop", "User undo", "Shared stop", "Shared undo" }, _project.Events);
        Assert.Empty(_manager.Plugins);
    }

    [Fact]
    public void ThePluginContext_DescribesThePlugin()
    {
        _project.AddPlugin("Described", PluginTestProject.ReportingPlugin("Described",
            "Events.Add(context.PluginId + \"|\" + context.PluginDirectory + \"|\" + context.ProjectPath + \"|\" + string.Join(\",\", context.LaunchArguments));"));

        _manager.Load(_project.Settings, _project.Path, new[] { "--a", "b" });

        Assert.Contains($"Described|{Path.Combine(_project.Path, "Plugins", "Described")}|{_project.Path}|--a,b", _project.Events);
    }

    [Fact]
    public void AFailedInitialization_IsUndone_AndDoesNotStopTheOthers()
    {
        _manager.FailurePolicy = PluginFailurePolicy.Continue;
        _project.AddPlugin("Broken", PluginTestProject.ReportingPlugin("Broken", "throw new System.InvalidOperationException(\"on purpose\");")
            + " public class BrokenManagerComponent : CasaEngine.Framework.Scene.Entities.Components.EntityComponent { public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => null; }");
        _project.AddPlugin("User", PluginTestProject.ReportingPlugin("User"), new[] { "Broken" });
        _project.AddPlugin("Free", PluginTestProject.ReportingPlugin("Free"));

        Load();

        Assert.Equal(new[] { "Broken start", "Broken undo", "Free start" }, _project.Events);
        AssertFailed("Broken", PluginStage.Initialize, "on purpose");
        AssertFailed("User", PluginStage.Dependency, "'Broken' failed");
        Assert.Equal(LoadedPluginState.Loaded, State("Free"));
        Assert.Null(ElementFactory.FindTypeBySimpleName("BrokenManagerComponent"));
        Assert.Contains(_logs.Errors, error => error.Contains("Broken") && error.Contains("on purpose"));
        Assert.True(_manager.Unload());
    }

    [Fact]
    public void TheThrowPolicy_TriesEveryPlugin_ThenListsEveryFailure_AndLeavesNothingActive()
    {
        _project.AddPlugin("First", PluginTestProject.ReportingPlugin("First", "throw new System.Exception(\"one\");"));
        _project.AddManifest("Second", new JObject { ["FormatVersion"] = 2, ["Id"] = "Second" });
        _project.AddPlugin("Third", PluginTestProject.ReportingPlugin("Third"));

        var error = Assert.Throws<PluginLoadException>(Load);

        Assert.Equal(new[] { "Second", "First" }, error.Failures.Select(failure => failure.PluginId));
        Assert.Contains("one", error.Message);
        Assert.Contains("version 2", error.Message);
        Assert.Equal(new[] { "First start", "First undo", "Third start", "Third stop", "Third undo" }, _project.Events);
        Assert.Empty(_manager.Plugins);
    }

    [Fact]
    public void AMissingTypeDependency_FailsBeforeAnyRegistration_AndTheOtherComponentsStillResolve()
    {
        _manager.FailurePolicy = PluginFailurePolicy.Continue;
        string missing = PluginTestCompiler.Compile(Path.Combine(_project.Path, "Elsewhere"), "ManagerMissing", "public class Base { }");
        _project.AddPlugin("Incomplete", PluginTestProject.ReportingPlugin("Incomplete") + " public class Derived : Base { }", null, missing);

        Load();

        AssertFailed("Incomplete", PluginStage.Types, "ManagerMissing");
        Assert.Empty(_project.Events);
        Assert.Equal(typeof(LightComponent).Name, ElementFactory.FindTypeBySimpleName(nameof(LightComponent))!.Name);
    }

    [Fact]
    public void AMissingAssembly_IsAFailure_ThatOffersTheBuild_OnlyWhenThereIsAProjectToBuild()
    {
        _manager.FailurePolicy = PluginFailurePolicy.Continue;
        _project.AddManifest("Absent", Manifest("Absent"));
        var buildable = Manifest("Buildable");
        buildable["Runtime"]!["Csproj"] = "Buildable.csproj";
        string manifestPath = _project.AddManifest("Buildable", buildable);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(manifestPath)!, "Buildable.csproj"), "<Project/>");

        Load();

        AssertFailed("Absent", PluginStage.Load, "Absent.dll");
        AssertFailed("Buildable", PluginStage.Load, "Build Scripts");
        Assert.DoesNotContain("Build Scripts", Find("Absent").Error.Message);
    }

    [Fact]
    public void SeveralImplementationsOfIPlugin_AreAFailure_AndNoneIsValid()
    {
        _manager.FailurePolicy = PluginFailurePolicy.Continue;
        _project.AddPlugin("Several", PluginTestProject.ReportingPlugin("One") + " public class TwoPlugin : CasaEngine.Engine.Plugins.IPlugin { public void Initialize() { } }");
        _project.AddPlugin("None", "public class Nothing { }");

        Load();

        AssertFailed("Several", PluginStage.Types, "TwoPlugin");
        Assert.Equal(LoadedPluginState.Loaded, State("None"));
    }

    [Fact]
    public void AReferenceToAnUndeclaredPlugin_OrToTheGameplayAssembly_IsRefused()
    {
        _manager.FailurePolicy = PluginFailurePolicy.Continue;
        string first = _project.AddPlugin("First", PluginTestProject.ReportingPlugin("First") + " public class FirstType { }");
        string second = _project.AddPlugin("Undeclared", "public class User : FirstType { }", null, first);
        File.Copy(first, Path.Combine(Path.GetDirectoryName(second)!, Path.GetFileName(first)));
        string gameplay = _project.AddGameplayAssembly("ManagerRefusedGameplay", PluginTestProject.ReportingPlugin("Game") + " public class GameType { }");
        _project.AddPlugin("Reversed", "public class User : GameType { }", null, gameplay);

        Load();

        AssertFailed("Undeclared", PluginStage.Dependency, "'First'");
        AssertFailed("Reversed", PluginStage.Dependency, "ManagerRefusedGameplay");
        Assert.Equal(new[] { "First start", "Game start" }, _project.Events);
    }

    [Fact]
    public void ADisabledPlugin_IsListedAndNotLoaded_AndAnEditorOnlyPluginLoadsWithoutAMessage()
    {
        _project.AddPlugin("Off", PluginTestProject.ReportingPlugin("Off"));
        _project.Settings.Plugins[0].Enabled = false;
        _project.AddManifest("EditorOnly", new JObject { ["FormatVersion"] = 1, ["Id"] = "EditorOnly", ["Editor"] = new JObject { ["Assembly"] = "Binaries/Editor/Missing.dll" } });

        Load();

        Assert.Equal(new[] { "EditorOnly", "Off" }, _manager.Plugins.Select(plugin => plugin.Id));
        Assert.Equal(LoadedPluginState.Loaded, State("EditorOnly"));
        Assert.Equal(LoadedPluginState.Disabled, State("Off"));
        Assert.Empty(_project.Events);
        Assert.Empty(_logs.Errors);
        Assert.Empty(_logs.Warnings);
    }

    [Fact]
    public void ATakenComponentName_IsAWarningWithBothTypes_AndTheFirstIsKept()
    {
        const string component = " : CasaEngine.Framework.Scene.Entities.Components.EntityComponent { public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => null; } }";
        _project.AddPlugin("Kept", "namespace Kept { public class TakenNameComponent" + component);
        _project.AddPlugin("Hidden", "namespace Hidden { public class TakenNameComponent" + component);

        Load();

        var warning = Assert.Single(_logs.Warnings);
        Assert.Contains("Kept.TakenNameComponent", warning);
        Assert.Contains("Hidden.TakenNameComponent", warning);
        Assert.Equal("Kept.TakenNameComponent", KeptComponent());
        Assert.True(_manager.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string KeptComponent() => ElementFactory.FindTypeBySimpleName("TakenNameComponent")!.FullName;

    [Fact]
    public void AProjectFile_GoesThroughTheManagerOnlyWithAnEnabledPlugin()
    {
        string previousPath = EngineEnvironment.ProjectPath;
        string file = Path.Combine(_project.Path, "Project.json");
        try
        {
            _project.AddPlugin("Routed", PluginTestProject.ReportingPlugin("Routed"));
            _project.AddGameplayAssembly("ManagerRoutedGameplay", PluginTestProject.ReportingPlugin("Game"));
            ProjectSettingsJsonWriter.Save(file, _project.Settings);
            GameSettings.PluginManager.IsCollectible = true;
            ProjectSettingsHelper.Load(file);
            Assert.Equal(new[] { "Routed start", "Game start" }, _project.Events);
            Assert.Single(GameSettings.PluginManager.Plugins);

            _project.Events.Clear();
            _project.Settings.Plugins[0].Enabled = false;
            ProjectSettingsJsonWriter.Save(file, _project.Settings);
            ProjectSettingsHelper.Load(file);

            Assert.Equal(new[] { "Game stop", "Game undo", "Routed stop", "Routed undo", "Game start" }, _project.Events);
            Assert.Empty(GameSettings.PluginManager.Plugins);
        }
        finally
        {
            ProjectSettingsJsonWriter.Save(file, new ProjectSettings());
            ProjectSettingsHelper.Load(file);
            GameSettings.AssemblyManager.UnregisterScriptAssembly();
            GameSettings.PluginManager.IsCollectible = false;
            EngineEnvironment.ProjectPath = previousPath;
        }
    }

    private static JObject Manifest(string id) => new()
    {
        ["FormatVersion"] = 1,
        ["Id"] = id,
        ["Runtime"] = new JObject { ["Assembly"] = $"Binaries/Runtime/{id}.dll" },
    };

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Load() => _manager.Load(_project.Settings, _project.Path);

    private LoadedPlugin Find(string id) => _manager.Plugins.Single(plugin => plugin.Id == id);

    private LoadedPluginState State(string id) => Find(id).State;

    private void AssertFailed(string id, PluginStage stage, string message)
    {
        var plugin = Find(id);
        Assert.Equal(LoadedPluginState.Failed, plugin.State);
        Assert.Equal(stage, plugin.Error.Stage);
        Assert.Contains(message, plugin.Error.Message);
    }

    public void Dispose()
    {
        _logs.IsActive = false;
        _manager.Unload();
        _project.Dispose();
    }

    private sealed class RecordingLogger : ILogger
    {
        public bool IsActive { get; set; } = true;
        public List<string> Warnings { get; } = new();
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg)
        {
            if (IsActive)
            {
                Warnings.Add(msg);
            }
        }

        public void WriteError(string msg)
        {
            if (IsActive)
            {
                Errors.Add(msg);
            }
        }
    }
}
