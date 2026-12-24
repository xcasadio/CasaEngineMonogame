using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Tests.Scripting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary>
/// The gameplay plugin declares the typed data schemas of its project when it initializes (ADR-0406): real gameplay
/// assemblies, loaded through a project file as the launcher and the editor do.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginDataSchemaTests : IDisposable
{
    private const string Schema = "test.rules";
    private const string DocumentFile = "rules.typeddata";
    private static readonly Guid AssetId = Guid.Parse("7a3dfb51-5b1c-4f0a-9c55-0d8ac5a1b0f1");

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-plugin-schemas-");
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly List<string> _assemblies = new();
    private readonly List<AssetContentManager> _managers = new();

    [Fact]
    public void A_schema_declared_by_the_plugin_loads_documents_even_when_the_manager_is_created_later()
    {
        string project = CreateProject("Declares", PluginSource(Register(1)));
        var context = CreateContext(project);

        ProjectSettingsHelper.Load(project, context);

        // The editor creates its content manager after the plugin of its first project ran.
        var manager = CreateManager(context);
        using var document = manager.Acquire<TypedDataAsset>(AssetId);
        Assert.Equal(5, ReadCount(document.Asset, "Declares"));
    }

    [Fact]
    public void Loading_the_same_project_twice_replaces_the_declarations()
    {
        string project = CreateProject("Twice", PluginSource(Register(1)));
        var context = CreateContext(project);

        var manager = CreateManager(context);

        ProjectSettingsHelper.Load(project, context);
        ProjectSettingsHelper.Load(project, context);

        Assert.True(Has(manager));
    }

    [Fact]
    public void Two_versions_of_a_schema_are_accepted_and_an_abandoned_one_is_removed()
    {
        var context = CreateContext(CreateProject("Versions1", PluginSource(Register(1) + Register(2))));
        var manager = CreateManager(context);
        ProjectSettingsHelper.Load(ProjectFile("Versions1"), context);
        Assert.True(Has(manager));
        Assert.True(Has(manager, Schema, 2));

        CreateProject("Versions2", PluginSource(Register(2)));
        ProjectSettingsHelper.Load(ProjectFile("Versions2"), context);

        Assert.False(Has(manager));
        Assert.True(Has(manager, Schema, 2));
    }

    [Fact]
    public void A_schema_declared_twice_refuses_the_project_names_the_schema_and_leaves_nothing()
    {
        string project = CreateProject("Duplicate", PluginSource(Register(1, "test.other") + Register(1) + Register(1)));
        var context = CreateContext(project);
        var manager = CreateManager(context);

        var error = Assert.Throws<InvalidOperationException>(() => ProjectSettingsHelper.Load(project, context));

        Assert.Contains($"'{Schema}' version 1", error.Message);
        Assert.False(Has(manager));
        Assert.False(Has(manager, "test.other"));
    }

    [Fact]
    public void A_plugin_that_throws_leaves_no_schema_and_its_corrected_version_loads()
    {
        string broken = CreateProject("Broken", PluginSource(Register(1) + "throw new System.NotSupportedException(\"broken\");"));
        var context = CreateContext(broken);
        var manager = CreateManager(context);
        Assert.Throws<NotSupportedException>(() => ProjectSettingsHelper.Load(broken, context));
        Assert.False(Has(manager));

        ProjectSettingsHelper.Load(CreateProject("Corrected", PluginSource(Register(1))), context);

        Assert.True(Has(manager));
    }

    [Fact]
    public void The_schemas_of_the_host_stay_when_the_plugin_is_loaded_again_and_cannot_be_declared_by_it()
    {
        string project = CreateProject("Host", PluginSource(Register(1)));
        var context = CreateContext(project);
        var manager = CreateManager(context);
        manager.TypedDataSchemas.Register<HostRules>("host.rules", 1);

        ProjectSettingsHelper.Load(project, context);
        ProjectSettingsHelper.Load(project, context);
        Assert.True(Has(manager, "host.rules"));

        string conflict = CreateProject("HostConflict", PluginSource(Register(1, "host.rules")));
        Assert.Throws<InvalidOperationException>(() => ProjectSettingsHelper.Load(conflict, context));
        Assert.Equal(typeof(HostRules), manager.TypedDataSchemas.Resolve("host.rules", 1).DataType);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Missing.dll")]
    public void A_next_project_without_a_plugin_does_not_keep_the_schemas(string dllName)
    {
        string project = CreateProject("First", PluginSource(Register(1)));
        var context = CreateContext(project);
        var manager = CreateManager(context);
        ProjectSettingsHelper.Load(project, context);
        Assert.True(Has(manager));

        ProjectSettingsHelper.Load(WriteProjectFile("Second", dllName), context);

        Assert.False(Has(manager));
    }

    [Fact]
    public void A_project_created_in_the_editor_does_not_keep_the_schemas_of_the_previous_plugin()
    {
        string project = CreateProject("BeforeCreate", PluginSource(Register(1)));
        var context = CreateContext(project);
        var manager = CreateManager(context);
        ProjectSettingsHelper.Load(project, context);
        string previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
        string previousDll = GameSettings.ProjectSettings.GameplayDllName;
        try
        {
            EditorProjectAuthoringService.CreateProject("Created", _root.CreateSubdirectory("created").FullName, context, buildGameplayProject: false);
        }
        finally
        {
            EditorProjectAuthoringService.ClearProject();
            GameSettings.ProjectSettings.GameplayCsprojName = previousCsproj;
            GameSettings.ProjectSettings.GameplayDllName = previousDll;
        }

        Assert.False(Has(manager));
    }

    private static string Register(int version, string schema = Schema)
        => $"context.Assets.RegisterTypedDataSchema<Rules>(\"{schema}\", {version});\n";

    private static string PluginSource(string initialize) => $$"""
        using CasaEngine.Engine.Plugins;

        namespace TestPlugins;

        public class Rules
        {
            public int Count { get; set; }
        }

        public class SchemaPlugin : IPluginWithContext
        {
            public void Initialize()
            {
            }

            public void Initialize(PluginContext context)
            {
                {{initialize}}
            }
        }
        """;

    private string ProjectFile(string name) => Path.Combine(_root.FullName, name, "Project.json");

    private string CreateProject(string name, string pluginSource)
    {
        string directory = Path.Combine(_root.FullName, name);
        _assemblies.Add(ScriptAssemblyCompiler.CompileScriptAssembly(directory, name, version: 1, pluginSource));
        return WriteProjectFile(name, name + ".dll");
    }

    private string WriteProjectFile(string name, string dllName)
    {
        string directory = Directory.CreateDirectory(Path.Combine(_root.FullName, name)).FullName;
        File.WriteAllText(Path.Combine(directory, DocumentFile), new JObject
        {
            ["id"] = AssetId.ToString("D"),
            ["schema"] = Schema,
            ["version"] = 1,
            ["data"] = new JObject { ["Count"] = 5 },
            ["provenance"] = new JObject(),
        }.ToString());
        File.WriteAllText(ProjectFile(name), new JObject
        {
            ["WindowTitle"] = name,
            ["ProjectName"] = name,
            ["FirstScreenName"] = "",
            ["FirstWorldLoaded"] = "",
            ["GameplayDllName"] = dllName,
        }.ToString());
        return ProjectFile(name);
    }

    private static EngineRuntimeContext CreateContext(string project)
        => new(new ProjectSettings(), Path.GetDirectoryName(project),
            id => id == AssetId ? new AssetInfo(AssetId) { FileName = DocumentFile } : null);

    // As the game does: the plugins' declarations are applied to its content manager.
    private AssetContentManager CreateManager(EngineRuntimeContext context)
    {
        var manager = new AssetContentManager { RuntimeContext = context };
        AssetLoaderRegistry.RegisterLoaders(manager);
        GameSettings.PluginAssets.Attach(manager);
        _managers.Add(manager);
        return manager;
    }

    private static bool Has(AssetContentManager manager, string schema = Schema, int version = 1)
    {
        try
        {
            return manager.TypedDataSchemas.Resolve(schema, version) != null;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private int ReadCount(TypedDataAsset document, string assemblyName)
    {
        var assembly = Assembly.LoadFile(Path.Combine(_root.FullName, assemblyName, assemblyName + ".dll"));
        var type = assembly.GetType("TestPlugins.Rules")!;
        object data = typeof(TypedDataAsset).GetMethod(nameof(TypedDataAsset.ReadData))!.MakeGenericMethod(type).Invoke(document, null);
        return (int)type.GetProperty("Count")!.GetValue(data)!;
    }

    public void Dispose()
    {
        GameSettings.AssemblyManager.ReleaseRegistrations();
        foreach (var manager in _managers)
        {
            GameSettings.PluginAssets.Detach(manager);
        }

        EngineEnvironment.ProjectPath = _previousProjectPath;
        foreach (string path in _assemblies)
        {
            ElementFactory.UnregisterScriptAssembly(Assembly.LoadFile(path));
        }

        try
        {
            _root.Delete(recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The default loader keeps the gameplay assemblies open for the life of the process.
        }
    }

    public sealed class HostRules
    {
        public int Count { get; set; }
    }
}
