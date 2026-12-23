using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Assets.Sprites;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The schemas and loaders of the plugins: declared once, applied to each game, withdrawn with the plugin (ADR-0393).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginAssetRegistrationTests : IDisposable
{
    private const string Schema = "test.plugin-rules";
    private static readonly Guid DocumentId = Guid.Parse("7c0a4a52-0c4e-4d0f-9d0b-2f1f7f0b8d01");

    private readonly PluginAssetRegistrations _registrations = new();
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-plugin-registrations-");

    [Fact]
    public void ADeclaration_WaitsForTheContentManager()
    {
        RegisterModule(CreateRegistry("first"));
        var manager = Project();
        Assert.False(HasSchema(manager));

        _registrations.Attach(manager);

        Assert.True(HasSchema(manager));
        Assert.Contains(typeof(ModuleAsset), manager.LoaderTypes);
    }

    [Fact]
    public void ADeclaration_IsAppliedAtOnce_ToAnAttachedManager()
    {
        var manager = Project();
        _registrations.Attach(manager);

        RegisterModule(CreateRegistry("first"));

        Assert.True(HasSchema(manager));
        _registrations.Detach(manager);
        var later = CreateRegistry("second");
        later.RegisterTypedDataSchema<Rules>("test.later", 1);
        Assert.Throws<InvalidDataException>(() => manager.TypedDataSchemas.Resolve("test.later", 1));
    }

    [Fact]
    public void AKeyOfAnotherPlugin_IsRefusedAtOnce_WithBothNames()
    {
        RegisterModule(CreateRegistry("first"));
        var second = CreateRegistry("second");

        var schemaError = Assert.Throws<InvalidOperationException>(() => second.RegisterTypedDataSchema<Rules>(Schema, 1));
        var loaderError = Assert.Throws<InvalidOperationException>(() => second.RegisterAssetLoader(typeof(ModuleAsset), new ModuleAssetLoader()));

        Assert.All(new[] { schemaError, loaderError }, error =>
        {
            Assert.Contains("Plugin 'first'", error.Message);
            Assert.Contains("Plugin 'second'", error.Message);
        });
        Assert.Contains(Schema, schemaError.Message);
        second.RegisterTypedDataSchema<Rules>(Schema, 2);
    }

    [Theory]
    [InlineData(typeof(SpriteData))]
    [InlineData(typeof(TypedDataAsset))]
    public void AnEngineType_IsRefusedAtTheDeclaration(Type engineType)
    {
        var error = Assert.Throws<InvalidOperationException>(() => CreateRegistry("first").RegisterAssetLoader(engineType, new ModuleAssetLoader()));

        Assert.Contains("Plugin 'first'", error.Message);
        Assert.Contains(engineType.FullName!, error.Message);
    }

    [Fact]
    public void AKeyTheHostRegisteredItself_IsRefusedAtTheAttachment_AndNothingIsApplied()
    {
        var registry = CreateRegistry("first");
        registry.RegisterAssetLoader(typeof(ModuleAsset), new ModuleAssetLoader());
        registry.RegisterTypedDataSchema<Rules>(Schema, 1);
        var manager = Project();
        new HostAssetRegistry(manager).RegisterTypedDataSchema<Rules>(Schema, 1);

        var error = Assert.Throws<InvalidOperationException>(() => _registrations.Attach(manager));

        Assert.Contains("Plugin 'first'", error.Message);
        Assert.Contains(Schema, error.Message);
        Assert.DoesNotContain(typeof(ModuleAsset), manager.LoaderTypes);
        Assert.True(HasSchema(manager));
    }

    [Fact]
    public void ThePluginAndADirectHost_ReadTheSameDocumentByTheSameFunction()
    {
        WriteDocument(3);
        var pluginManager = Project();
        var hostManager = Project();
        RegisterModule(CreateRegistry("first"));
        _registrations.Attach(pluginManager);
        RegisterModule(new HostAssetRegistry(hostManager));

        using var fromPlugin = pluginManager.Acquire<TypedDataAsset>(DocumentId);
        using var fromHost = hostManager.Acquire<TypedDataAsset>(DocumentId);

        Assert.Equal(3, fromPlugin.Asset.ReadData<Rules>().Count);
        Assert.Equal(3, fromHost.Asset.ReadData<Rules>().Count);
    }

    [Fact]
    public void UndoingTheScope_WithdrawsEverything_AndNamesThePluginAndTheAssetStillHeld()
    {
        WriteDocument(3);
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        var scope = new PluginRegistrationScope("first");
        RegisterModule(_registrations.CreateRegistry("Plugin 'first'", scope));
        var manager = Project();
        _registrations.Attach(manager);
        using var held = manager.Acquire<TypedDataAsset>(DocumentId);

        scope.Dispose();
        logger.IsActive = false;

        Assert.False(HasSchema(manager));
        Assert.DoesNotContain(typeof(ModuleAsset), manager.LoaderTypes);
        string warning = Assert.Single(logger.Warnings, message => message.Contains(DocumentId.ToString()));
        Assert.Contains("Plugin 'first'", warning);
        RegisterModule(CreateRegistry("second"));
        Assert.True(HasSchema(manager));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APluginThatStopsOrFails_LeavesNoRegistration(bool fails)
    {
        using var project = new PluginTestProject();
        project.AddPlugin("Rules", PluginTestProject.ReportingPlugin("Rules",
            "context.Assets.RegisterTypedDataSchema<PluginRules>(\"test.plugin-rules\", 1);" + (fails ? "throw new System.InvalidOperationException();" : string.Empty))
            + " public class PluginRules { public int Count { get; set; } }");
        var plugins = new PluginManager { IsCollectible = true, FailurePolicy = PluginFailurePolicy.Continue };
        var manager = Project();
        GameSettings.PluginAssets.Attach(manager);
        try
        {
            plugins.Load(project.Settings, project.Path);
            Assert.Equal(!fails, HasSchema(manager));

            Assert.True(plugins.Unload());
            Assert.False(HasSchema(manager));
        }
        finally
        {
            plugins.Unload();
            GameSettings.PluginAssets.Detach(manager);
        }
    }

    [Fact]
    public void AProjectWithASingleAssembly_ReloadsTwiceTheSameSchema_AndUnloadsTheOldCode()
    {
        string source = Path.Combine(_root.FullName, "Gameplay");
        Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(source, "SchemaGameplay.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net9.0-windows</TargetFramework></PropertyGroup>
              <ItemGroup><Reference Include="CasaEngine"><HintPath>{typeof(IPlugin).Assembly.Location}</HintPath><Private>false</Private></Reference></ItemGroup>
            </Project>
            """);
        File.WriteAllText(Path.Combine(source, "Game.cs"), """
            public sealed class GameRules { public int Count { get; set; } }

            public sealed class GamePlugin : CasaEngine.Engine.Plugins.IPluginWithContext
            {
                public void Initialize() { }
                public void Initialize(CasaEngine.Engine.Plugins.PluginContext context)
                    => context.Assets.RegisterTypedDataSchema<GameRules>("test.plugin-rules", 1);
            }
            """);
        WriteDocument(3);

        string previousPath = EngineEnvironment.ProjectPath;
        var previousLoader = GameSettings.AssemblyManager.AssemblyLoader;
        var manager = Project();
        GameSettings.PluginAssets.Attach(manager);
        try
        {
            EngineEnvironment.ProjectPath = _root.FullName;
            GameSettings.AssemblyManager.AssemblyLoader = EditorScriptAssemblyService.LoadShadowCopy;
            GameSettings.ProjectSettings.GameplayDllName = "SchemaGameplay.dll";
            GameSettings.ProjectSettings.GameplayCsprojName = "Gameplay/SchemaGameplay.csproj";

            WeakReference previous = null;
            for (int reload = 0; reload < 3; reload++)
            {
                Assert.True(EditorScriptReloadCoordinator.TryRebuildAndReload(null));
                Assert.False(previous?.IsAlive ?? false, $"the code before reload {reload} is still alive");
                previous = ReadDocumentWithTheLoadedCode(manager);
            }
        }
        finally
        {
            GameSettings.AssemblyManager.ReleaseRegistrations();
            EditorScriptAssemblyService.Unload();
            GameSettings.PluginAssets.Detach(manager);
            GameSettings.AssemblyManager.AssemblyLoader = previousLoader;
            GameSettings.ProjectSettings.GameplayDllName = string.Empty;
            GameSettings.ProjectSettings.GameplayCsprojName = string.Empty;
            EngineEnvironment.ProjectPath = previousPath;
        }
    }

    // In its own frame: a local of the test would keep the collectible context alive in a Debug build.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ReadDocumentWithTheLoadedCode(AssetContentManager manager)
    {
        var dataType = EditorScriptAssemblyService.LoadedAssembly!.GetType("GameRules")!;
        typeof(PluginAssetRegistrationTests).GetMethod(nameof(ReadDocument), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(dataType)
            .Invoke(null, new object[] { manager });
        return new WeakReference(dataType.Assembly);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReadDocument<T>(AssetContentManager manager) where T : class
    {
        using var document = manager.Acquire<TypedDataAsset>(DocumentId);
        Assert.NotNull(document.Asset.ReadData<T>());
    }

    private static void RegisterModule(IPluginAssetRegistry assets)
    {
        assets.RegisterTypedDataSchema<Rules>(Schema, 1);
        assets.RegisterAssetLoader(typeof(ModuleAsset), new ModuleAssetLoader());
    }

    private static bool HasSchema(AssetContentManager manager)
    {
        try
        {
            return manager.TypedDataSchemas.Resolve(Schema, 1) != null;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private IPluginAssetRegistry CreateRegistry(string pluginId)
        => _registrations.CreateRegistry($"Plugin '{pluginId}'", new PluginRegistrationScope(pluginId));

    private void WriteDocument(int count)
        => File.WriteAllText(Path.Combine(_root.FullName, "rules.typeddata"),
            $$$"""{"id":"{{{DocumentId}}}","schema":"{{{Schema}}}","version":1,"data":{"Count":{{{count}}}},"provenance":{}}""");

    private AssetContentManager Project()
    {
        var info = new AssetInfo(DocumentId) { FileName = "rules.typeddata" };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => id == DocumentId ? info : null),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        return manager;
    }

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

    private sealed class Rules
    {
        public int Count { get; set; }
    }

    private sealed class ModuleAsset
    {
    }

    private sealed class ModuleAssetLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new ModuleAsset();

        public bool IsFileSupported(string fileName) => false;
    }

    private sealed class WarningLogger : ILogger
    {
        public bool IsActive { get; set; } = true;
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteError(string msg) { }

        public void WriteWarning(string msg)
        {
            if (IsActive)
            {
                Warnings.Add(msg);
            }
        }
    }
}
