using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Tests.Scripting;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The content manager of the editor outlives its Play sessions: the schemas that the plugin declared serve every session, and
/// a script reload puts the new declarations into the same project (ADR-0404).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlaySessionTypedDataTests : IDisposable
{
    private const string Schema = "test.rules";
    private const string DocumentFile = "rules.typeddata";
    private static readonly Guid AssetId = Guid.Parse("2f0b8f63-7c39-4e0e-8b0a-4f7c1a7e9d52");

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-play-schemas-");
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly AssemblyManager _assemblies = new() { AssemblyLoader = EditorScriptAssemblyService.LoadShadowCopy };
    private readonly EngineRuntimeContext _context;
    private readonly AssetContentManager _assets;

    public PlaySessionTypedDataTests()
    {
        EngineEnvironment.ProjectPath = _root.FullName;
        File.WriteAllText(Path.Combine(_root.FullName, DocumentFile), new JObject
        {
            ["id"] = AssetId.ToString("D"),
            ["schema"] = Schema,
            ["version"] = 1,
            ["data"] = new JObject { ["Count"] = 5 },
            ["provenance"] = new JObject(),
        }.ToString());
        _context = new EngineRuntimeContext(null, _root.FullName,
            id => id == AssetId ? new AssetInfo(AssetId) { FileName = DocumentFile } : null);
        _assets = new AssetContentManager { RuntimeContext = _context };
        AssetLoaderRegistry.RegisterLoaders(_assets);
    }

    [Fact]
    public void Three_play_sessions_then_a_script_reload_then_a_fourth_session_load_the_document()
    {
        EditorScriptReloadCoordinator.LoadGameplayAssembly(_assemblies, Compile(), _context);
        var game = CreateEditorGame();
        var controller = new EditorPlaySessionController(() => game);

        for (int session = 0; session < 3; session++)
        {
            PlayAndLoad(controller);
        }

        EditorScriptReloadCoordinator.LoadGameplayAssembly(_assemblies, Compile(), _context);
        PlayAndLoad(controller);
    }

    [Fact]
    public void A_reload_without_a_context_leaves_the_project_untouched()
    {
        EditorScriptReloadCoordinator.LoadGameplayAssembly(_assemblies, Compile(), null);

        Assert.True(_context.TypedDataSchemas.IsEmpty);
    }

    private void PlayAndLoad(EditorPlaySessionController controller)
    {
        Assert.True(controller.StartSession());
        using (var document = _assets.Acquire<TypedDataAsset>(AssetId))
        {
            Assert.Equal(Schema, document.Asset.SchemaId);
        }

        controller.StopSession();

        // What a world change does: the next session reads the file again.
        Assert.Equal(1, _assets.CollectUnreferenced());
    }

    private static CasaEngineGame CreateEditorGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var manager = new GameManager(null);
        manager.SetWorldToLoad(new World { Name = "EditedWorld", ExecutionPolicyOverride = GameplayExecutionPolicies.Runtime });
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, manager);
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        return game;
    }

    private string Compile()
        => ScriptAssemblyCompiler.CompileScriptAssembly(Path.Combine(_root.FullName, Guid.NewGuid().ToString("N")), "PlaySchemas", version: 1, $$"""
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

                public void Initialize(PluginContext context) => context.TypedDataSchemas.Register<Rules>("{{Schema}}", 1);
            }
            """);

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
