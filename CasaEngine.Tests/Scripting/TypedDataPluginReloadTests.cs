using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>
/// The editor reloads the gameplay plugin in a collectible context (ADR-0428): documents already in memory are read with
/// the new types, and the previous assembly is released at the latest at the next read of a document.
/// </summary>
// Everything that touches a type of the script assembly runs in a NoInlining helper, see ScriptAssemblyHostTests.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TypedDataPluginReloadTests : IDisposable
{
    private const string Schema = "test.rules";
    private const string DocumentFile = "rules.typeddata";
    private static readonly Guid AssetId = Guid.Parse("c5f6a4d2-08d5-4f0e-8a71-1a1c6f0c9e11");

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-plugin-reload-");
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly AssemblyManager _assemblies = new() { AssemblyLoader = EditorScriptAssemblyService.LoadShadowCopy };
    private readonly EngineRuntimeContext _context;
    private readonly AssetContentManager _assets;

    public TypedDataPluginReloadTests()
    {
        EngineEnvironment.ProjectPath = _root.FullName;
        File.WriteAllText(Path.Combine(_root.FullName, DocumentFile), new JObject
        {
            ["id"] = AssetId.ToString("D"),
            ["schema"] = Schema,
            ["version"] = 1,
            ["data"] = new JObject { ["Count"] = 5, ["Label"] = "five" },
            ["provenance"] = new JObject(),
        }.ToString());
        _context = new EngineRuntimeContext(null, _root.FullName,
            id => id == AssetId ? new AssetInfo(AssetId) { FileName = DocumentFile } : null);
        _assets = new AssetContentManager { RuntimeContext = _context };
        AssetLoaderRegistry.RegisterLoaders(_assets);
    }

    [Fact]
    public void A_held_document_is_read_with_the_type_of_the_reloaded_plugin()
    {
        LoadPlugin("Held", "public int Count { get; set; }");
        using var held = _assets.Acquire<TypedDataAsset>(AssetId);
        Assert.Equal("5", ReadProperty(held.Asset, "Count"));

        LoadPlugin("Held", "public string Label { get; set; }");

        Assert.Equal("five", ReadProperty(held.Asset, "Label"));
    }

    [Fact]
    public void A_held_document_whose_schema_is_gone_fails_with_the_schema_and_its_version()
    {
        LoadPlugin("Gone", "public int Count { get; set; }");
        using var held = _assets.Acquire<TypedDataAsset>(AssetId);

        LoadPlugin("Gone", "public int Count { get; set; }", declares: false);

        var error = Assert.Throws<InvalidDataException>(() => ReadProperty(held.Asset, "Count"));
        Assert.Contains($"'{Schema}' version 1", error.Message);
        Assert.Contains(AssetId.ToString(), error.Message);
    }

    [Fact]
    public void A_held_document_that_no_longer_fits_the_type_fails_with_the_document_and_its_schema()
    {
        LoadPlugin("Changed", "public string Label { get; set; }");
        using var held = _assets.Acquire<TypedDataAsset>(AssetId);
        Assert.Equal("five", ReadProperty(held.Asset, "Label"));

        LoadPlugin("Changed", "public int Label { get; set; }");

        var error = Assert.Throws<InvalidDataException>(() => ReadProperty(held.Asset, "Label"));
        Assert.Contains(AssetId.ToString(), error.Message);
        Assert.Contains($"'{Schema}' version 1", error.Message);
        Assert.IsType<System.Text.Json.JsonException>(error.InnerException);
    }

    [Fact]
    public void The_previous_assembly_is_collected_when_no_document_was_loaded()
    {
        LoadPlugin("Declared", "public int Count { get; set; }");
        var previous = TrackLoadedAssembly();

        LoadPlugin("Declared", "public int Count { get; set; }");

        Assert.True(IsCollected(previous), "the previous gameplay assembly is still referenced after the reload");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void The_previous_assembly_is_collected_at_the_next_read_of_a_held_document(bool reads, bool edits)
    {
        LoadPlugin("Collected", "public int Count { get; set; }");
        using var held = _assets.Acquire<TypedDataAsset>(AssetId);
        if (reads)
        {
            ReadProperty(held.Asset, "Count");
        }

        if (edits)
        {
            Edit(held.Asset);
        }

        var previous = TrackLoadedAssembly();
        LoadPlugin("Collected", "public int Count { get; set; }");

        // System.Text.Json drops the accessors of the old type at a later access, once they have been idle for a while.
        Thread.Sleep(TimeSpan.FromSeconds(1.5));
        ReadProperty(held.Asset, "Count");

        Assert.True(IsCollected(previous), "the previous gameplay assembly is still referenced after the reload");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void LoadPlugin(string name, string properties, bool declares = true)
    {
        string directory = Path.Combine(_root.FullName, Guid.NewGuid().ToString("N"));
        string path = ScriptAssemblyCompiler.CompileScriptAssembly(directory, name, version: 1, $$"""
            using CasaEngine.Engine.Plugins;

            namespace TestPlugins;

            public class Rules
            {
                {{properties}}
            }

            public class SchemaPlugin : IPluginWithContext
            {
                public void Initialize()
                {
                }

                public void Initialize(PluginContext context)
                {
                    {{(declares ? $"context.TypedDataSchemas.Register<Rules>(\"{Schema}\", 1);" : string.Empty)}}
                }
            }
            """);
        _assemblies.Load(path, new PluginContext(Array.Empty<string>(), _root.FullName, _context.TypedDataSchemas));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ReadProperty(TypedDataAsset document, string property)
    {
        var type = EditorScriptAssemblyService.LoadedAssembly!.GetType("TestPlugins.Rules")!;
        object data = Read(document, type);
        return type.GetProperty(property)!.GetValue(data)!.ToString();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Edit(TypedDataAsset document)
    {
        var type = EditorScriptAssemblyService.LoadedAssembly!.GetType("TestPlugins.Rules")!;
        object data = Read(document, type);
        type.GetProperty("Count")!.SetValue(data, 8);
        var edited = (TypedDataAsset)Invoke(typeof(TypedDataAssetSerializer).GetMethod(nameof(TypedDataAssetSerializer.WithData))!, type, null, document, data);
        Assert.Equal(8, type.GetProperty("Count")!.GetValue(Read(edited, type)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static object Read(TypedDataAsset document, Type type)
        => Invoke(typeof(TypedDataAsset).GetMethod(nameof(TypedDataAsset.ReadData))!, type, document);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static object Invoke(MethodInfo method, Type type, object target, params object[] arguments)
        => method.MakeGenericMethod(type).Invoke(target, BindingFlags.DoNotWrapExceptions, null, arguments, null);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference TrackLoadedAssembly() => new(EditorScriptAssemblyService.LoadedAssembly);

    private static bool IsCollected(WeakReference reference)
    {
        for (int i = 0; i < 20 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return !reference.IsAlive;
    }

    public void Dispose()
    {
        _context.TypedDataSchemas.RemovePluginSchemas();
        EditorScriptAssemblyService.Unload();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        try
        {
            _root.Delete(recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
