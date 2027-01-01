using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The reload of all the plugins: order of the steps, refusals, and nothing of the old code left behind (ADR-0406).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed partial class EditorPluginReloadCoordinatorTests : IDisposable
{
    private const string Schema = "test.reloaded-rules";
    private static readonly Guid DocumentId = Guid.Parse("3a6c4c0e-6f1c-4b55-8f7e-5d1e0a9c7b11");

    private readonly PluginTestProject _project = new();
    private readonly PluginManager _manager = new() { FailurePolicy = PluginFailurePolicy.Continue };
    private readonly EditorPluginReloadCoordinator _coordinator;
    private readonly AssetContentManager _assets;
    private string _source = PluginTestProject.ReportingPlugin("Reloaded");
    private bool _buildFails;
    private Exception _buildError;
    private int _builds;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public EditorPluginReloadCoordinatorTests()
    {
        EngineEnvironment.ProjectPath = _project.Path;
        _coordinator = new EditorPluginReloadCoordinator(_manager, new EditorPluginModuleLoader(_manager), new EditorPluginBuildService(Build));
        _project.AddManifest("Reloaded", new JObject
        {
            ["FormatVersion"] = 1,
            ["Id"] = "Reloaded",
            ["Runtime"] = new JObject { ["Assembly"] = "Binaries/Runtime/Reloaded.Runtime.dll", ["Csproj"] = "Source/Reloaded.Runtime.csproj" },
        });
        Directory.CreateDirectory(Path.Combine(_project.Path, "Plugins", "Reloaded", "Source"));
        File.WriteAllText(Path.Combine(_project.Path, "Plugins", "Reloaded", "Source", "Reloaded.Runtime.csproj"), "<Project />");

        var info = new AssetInfo(DocumentId) { FileName = "rules.typeddata" };
        _assets = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, _project.Path, id => id == DocumentId ? info : null) };
        AssetLoaderRegistry.RegisterLoaders(_assets);
        GameSettings.PluginAssets.Attach(_assets);
    }

    public void Dispose()
    {
        _manager.Unload();
        GameSettings.PluginAssets.Detach(_assets);
        _project.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
    }

    [Fact]
    public void TheSteps_ComeInOrder()
    {
        Assert.True(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
        Assert.True(Reload());
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
        _project.Events.Clear();

        Assert.True(Reload());

        Assert.Equal(new[] { "build", "release", "Reloaded stop", "Reloaded undo", "Reloaded start", "restore" }, _project.Events);
    }

    [Fact]
    public void AFailedBuild_KeepsTheCurrentPlugins()
    {
        Reload();
        _project.Events.Clear();
        _buildFails = true;

        Assert.False(Reload());

        Assert.Equal(new[] { "build" }, _project.Events);
        Assert.Equal(LoadedPluginState.Loaded, Assert.Single(_manager.Plugins).State);
    }

    // The author goes on working while the modules are built.
    [Fact]
    public void AModificationMadeDuringTheBuild_RefusesTheLoad_AndLeavesNoBuild()
    {
        Reload();
        var modified = new List<string>();
        _coordinator.AddUnsavedCheck(() => modified);
        var modules = _coordinator.PrepareReload(_project.Settings, _project.Path);
        var build = _coordinator.Compile(modules, _project.Path);
        _project.Events.Clear();
        modified.Add("rules");
        string refusal = null;

        Assert.False(_coordinator.Load(build, _project.Settings, _project.Path, () => _project.Events.Add("release"), () => { }, message => refusal = message));

        Assert.Contains("rules", refusal);
        Assert.Empty(_project.Events);
        Assert.False(Directory.Exists(Path.GetDirectoryName(build.Outputs[0].BuiltAssemblyPath)));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(InvalidOperationException))]
    public void ABuildThatCannotRun_IsReported_AndNothingIsReleased(Type exceptionType)
    {
        Reload();
        _project.Events.Clear();
        _buildError = (Exception)Activator.CreateInstance(exceptionType, "the disk is full");
        string refusal = null;

        Assert.False(Reload(message => refusal = message));

        Assert.Contains("the disk is full", refusal);
        Assert.Equal(new[] { "build" }, _project.Events);
        Assert.Equal(LoadedPluginState.Loaded, Assert.Single(_manager.Plugins).State);

        _buildError = null;
        Assert.True(Reload());
    }

    [Fact]
    public void ACompilerThatCannotBeStarted_IsReported_AndNothingIsReleased()
    {
        Reload();
        _project.Events.Clear();
        var coordinator = new EditorPluginReloadCoordinator(_manager, new EditorPluginModuleLoader(_manager), new EditorPluginBuildService(
            (csproj, folder, file) => EditorScriptBuildService.BuildWithCompiler(Path.Combine(_project.Path, "no-such-compiler.exe"), csproj, folder, file)));
        string refusal = null;

        Assert.False(coordinator.TryReload(_project.Settings, _project.Path,
            () => _project.Events.Add("release"), () => _project.Events.Add("restore"), message => refusal = message));

        Assert.Contains("dotnet could not be started", refusal);
        Assert.Empty(_project.Events);
        Assert.Equal(LoadedPluginState.Loaded, Assert.Single(_manager.Plugins).State);
    }

    [Fact]
    public void SomethingUnsaved_RefusesBeforeTheBuild_WithEveryName()
    {
        Reload();
        _project.Events.Clear();
        _coordinator.AddUnsavedCheck(() => new[] { "Easy rules" });
        _coordinator.AddUnsavedCheck(() => Array.Empty<string>());
        _coordinator.AddUnsavedCheck(() => new[] { "Track", "Walk mesh" });
        string refusal = null;

        Assert.False(Reload(message => refusal = message));

        Assert.Empty(_project.Events);
        Assert.Contains("Easy rules, Track, Walk mesh", refusal);
    }

    [Fact]
    public void CodeThatBuildsButDoesNotLoad_IsReported_AndTheNextReloadRepairs()
    {
        _source = PluginTestProject.ReportingPlugin("Reloaded", "throw new System.InvalidOperationException(\"on purpose\");");
        Assert.False(Reload());
        Assert.Equal("restore", _project.Events[^1]);
        Assert.Contains("on purpose", Assert.Single(_manager.Plugins).Error.Message);

        // The sources did not change, so nothing is rebuilt before the next Play: the failure must still be known.
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
        Assert.Contains("on purpose", Assert.Single(_coordinator.FindNotRunning()).Message);

        _source = PluginTestProject.ReportingPlugin("Reloaded");
        Assert.True(Reload());
        Assert.Empty(_coordinator.FindNotRunning());
    }

    [Fact]
    public void AnEditorThatCannotLetGo_RefusesTheReload_AndKeepsThePluginsRunning()
    {
        Reload();
        _project.Events.Clear();
        string refusal = null;

        // The capture of the open world can refuse an entity: nothing was released then, so nothing is to be restored.
        Assert.False(_coordinator.TryReload(_project.Settings, _project.Path,
            () => throw new InvalidOperationException("the world cannot be captured"), () => _project.Events.Add("restore"), message => refusal = message));

        Assert.Equal(new[] { "build" }, _project.Events);
        Assert.Equal(LoadedPluginState.Loaded, Assert.Single(_manager.Plugins).State);
        Assert.Contains("the world cannot be captured", refusal);
    }

    [Fact]
    public void AModuleBuiltOutsideTheEditor_IsOutOfDate_UntilItIsReloaded()
    {
        Reload();
        string installed = Path.Combine(_project.Path, "Plugins", "Reloaded", "Binaries", "Runtime", "Reloaded.Runtime.dll");

        // An IDE replaces the module: it is newer than its sources, but the editor still runs the previous one.
        File.SetLastWriteTimeUtc(installed, DateTime.UtcNow.AddMinutes(1));

        Assert.True(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
        Assert.True(Reload());
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
    }

    [Fact]
    public void ARemovedSource_MakesTheRunningModuleOutOfDate()
    {
        string source = Path.Combine(_project.Path, "Plugins", "Reloaded", "Source", "Code.cs");
        File.WriteAllText(source, string.Empty);
        Reload();
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));

        File.Delete(source);

        Assert.True(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
        Assert.True(Reload());
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
    }

    [Fact]
    public void TheSourceListOfTheRunningModule_IsKeptInMemory()
    {
        Reload();
        string list = Path.Combine(_project.Path, ".casaeditor", "script-build", "Reloaded.Runtime.sources.txt");

        // Another editor on the same project writes its own list, or the file is lost.
        File.WriteAllText(list, "another list");
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
        File.Delete(list);
        Assert.False(_coordinator.IsOutOfDate(_project.Settings, _project.Path));
    }

    [Fact]
    public void AStaticSubscription_IsNotDoubledByAReload()
    {
        _source = PluginTestProject.ReportingPlugin("Reloaded", """
            System.EventHandler handler = (sender, e) => Events.Add("saved");
            CasaEngine.Tests.Plugins.ReloadProbe.Raised += handler;
            context.Registrations.Add(() => CasaEngine.Tests.Plugins.ReloadProbe.Raised -= handler);
            """);
        Reload();
        Reload();
        Reload();
        _project.Events.Clear();

        ReloadProbe.Raise();

        Assert.Equal(new[] { "saved" }, _project.Events);
    }

    [Fact]
    public void TwoReloads_OfAPluginWithASchemaALoaderAndAComponent_LeaveNoOldCode_AndKeepTheValues()
    {
        File.WriteAllText(Path.Combine(_project.Path, "rules.typeddata"),
            $$$"""{"id":"{{{DocumentId}}}","schema":"{{{Schema}}}","version":1,"data":{"Count":3},"provenance":{}}""");
        _source = PluginTestProject.ReportingPlugin("Reloaded", $"""
            context.Assets.RegisterTypedDataSchema<ReloadedRules>("{Schema}", 1);
            context.Assets.RegisterAssetLoader(typeof(ReloadedAsset), new ReloadedLoader());
            """) + """
            public class ReloadedRules { public int Count { get; set; } }
            public class ReloadedAsset { }
            public class ReloadedLoader : CasaEngine.Framework.Assets.IAssetLoader
            {
                public object LoadAsset(string fileName, CasaEngine.Framework.Assets.AssetContentManager assetContentManager) => new ReloadedAsset();
                public bool IsFileSupported(string fileName) => false;
            }
            public class ReloadedComponent : CasaEngine.Framework.Scene.Entities.Components.SceneComponent
            {
                [CasaEngine.Core.Serialization.SerializedProperty("speed")]
                public float Speed { get; set; }
                public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => new ReloadedComponent { Speed = Speed };
            }
            """;
        Assert.True(Reload());
        JObject snapshot = CreateSnapshot(12.5f);

        for (int reload = 0; reload < 2; reload++)
        {
            WeakReference previous = UseTheLoadedCode(snapshot, 12.5f);

            Assert.True(Reload());

            Assert.False(previous.IsAlive, $"the code before reload {reload} is still alive");
        }

        UseTheLoadedCode(snapshot, 12.5f);
    }

    // The helpers below run in their own frames: a local of the test would keep the collectible context alive in a Debug build.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private JObject CreateSnapshot(float speed)
    {
        var component = (SceneComponent)Activator.CreateInstance(FindType("ReloadedComponent"))!;
        component.GetType().GetProperty("Speed")!.SetValue(component, speed);
        var world = new World { Name = "Reloaded", FileName = "Reloaded.world" };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference
        {
            AssetId = Guid.Empty,
            Entity = new Entity { Name = "Hero", RootComponent = component },
        });
        return EditorWorldPlaySnapshot.Capture(world);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference UseTheLoadedCode(JObject snapshot, float expectedSpeed)
    {
        var entity = new Entity();
        entity.Load((JObject)snapshot["entity_references"]![0]!["entity"]!);
        var type = entity.RootComponent.GetType();
        Assert.Same(_manager.Plugins[0].RuntimeAssembly, type.Assembly);
        Assert.Equal(expectedSpeed, type.GetProperty("Speed")!.GetValue(entity.RootComponent));

        typeof(EditorPluginReloadCoordinatorTests).GetMethod(nameof(ReadDocument), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(FindType("ReloadedRules"))
            .Invoke(this, null);
        return new WeakReference(type.Assembly);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ReadDocument<T>() where T : class
    {
        using var document = _assets.Acquire<TypedDataAsset>(DocumentId);
        Assert.Equal(3, typeof(T).GetProperty("Count")!.GetValue(document.Asset.ReadData<T>()));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private Type FindType(string name) => _manager.Plugins[0].RuntimeAssembly.GetType(name)!;

    private bool Reload(Action<string> reportRefusal = null)
        => _coordinator.TryReload(_project.Settings, _project.Path, () => _project.Events.Add("release"), () => _project.Events.Add("restore"), reportRefusal);

    private ScriptBuildResult Build(string csprojPath, string outputFolder, string assemblyFileName)
    {
        _project.Events.Add("build");
        if (_buildError != null)
        {
            throw _buildError;
        }

        if (_buildFails)
        {
            return new ScriptBuildResult { Success = false, BuildDirectory = outputFolder, Errors = new[] { "error on purpose" } };
        }

        string assembly = PluginTestCompiler.Compile(outputFolder, Path.GetFileNameWithoutExtension(assemblyFileName),
            _source + $" public class Build{++_builds} {{ }}", typeof(ReloadProbe).Assembly.Location);
        return new ScriptBuildResult { Success = true, BuildDirectory = outputFolder, OutputAssemblyPath = assembly };
    }
}

/// <summary>A static event of the host, as an engine event is for a plugin.</summary>
public static class ReloadProbe
{
    public static event EventHandler Raised;

    public static void Raise() => Raised?.Invoke(null, EventArgs.Empty);
}
