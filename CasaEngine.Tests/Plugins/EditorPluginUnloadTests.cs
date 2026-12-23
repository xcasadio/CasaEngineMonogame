using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Plugins;

/// <summary>
/// The code of a plugin after real use of what it adds to the editor (ADR-0406, ADR-0407). A window of MGUI keeps every element
/// created in it for its whole life, so the editor, which has one main window, does keep the old code of a plugin that showed
/// something. These tests prove the two parts that do not depend on MGUI: nothing else holds the old code, and old code that stays
/// in memory is never called nor found again.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorPluginUnloadTests : IDisposable
{
    private static readonly EditorHistoryContext WorldHistory = new(EditorHistoryContextKind.World, "plugin-unload-tests");

    private readonly PluginTestProject _project = new();
    private readonly PluginManager _manager = new() { FailurePolicy = PluginFailurePolicy.Continue };
    private readonly EditorPluginModuleLoader _loader;
    private readonly EditorExtensionRegistries _registries = EditorExtensionRegistries.Current;
    private readonly EditorSelection _selection = new();
    private readonly EditorHistoryService _history = new();
    private readonly EditorPluginHost _host;

    public EditorPluginUnloadTests()
    {
        // The editor creates its window before it opens a project. The order matters: the first time System.Xaml resolves an assembly
        // name, for the default resources of the desktop, it keeps every assembly loaded at that moment in a static cache.
        _ = HeadlessUiTestHarness.NewDesktop();

        _loader = new EditorPluginModuleLoader(_manager);
        _host = new EditorPluginHost(
            _registries,
            () => new EditorSession(_selection, () => null, () => false),
            new EditorHistoryAdapter(_history, WorldHistory),
            _ => { });
        _project.AddPlugin("Used", RuntimeSource(1), null, typeof(ReloadProbe).Assembly.Location);
        _project.AddEditorModule("Used", EditorSource, EditorReferences.Append(RuntimeAssemblyPath).ToArray());
        Start();
    }

    public void Dispose()
    {
        _host.Deactivate();
        _manager.Unload();
        _project.Dispose();
    }

    [Fact]
    public void OnceItsWindowIsGone_NothingElseHoldsAPluginThatWasUsed()
    {
        UseTheEditorParts();
        Assert.Contains("panel", _project.Events);
        Assert.Contains("component editor", _project.Events);
        Assert.Contains("command", _project.Events);

        _history.ClearCommands();
        _host.Deactivate();

        Assert.True(_manager.Unload());
    }

    [Fact]
    public void OldCodeThatStaysInMemory_IsNeverCalledNorFoundAgain()
    {
        var oldWorld = CreateWorld();
        var kept = new List<EntityComponent> { oldWorld.Entities.Single().RootComponent };
        oldWorld.Update(1f / 60f);
        Assert.Equal(new[] { "update 1" }, _project.Events.Where(text => text.StartsWith("update")));

        for (var version = 2; version <= 3; version++)
        {
            oldWorld.Clear();
            _host.Deactivate();
            Assert.False(_manager.Unload(), "the test itself keeps the old code");
            PluginTestCompiler.Compile(Path.GetDirectoryName(RuntimeAssemblyPath), "Used.Runtime", RuntimeSource(version), typeof(ReloadProbe).Assembly.Location);
            Start();
            _project.Events.Clear();

            var world = CreateWorld();
            var component = world.Entities.Single().RootComponent;
            world.Update(1f / 60f);
            oldWorld.Update(1f / 60f);
            ReloadProbe.Raise();

            Assert.Equal(new[] { $"update {version}", $"event {version}" }, _project.Events);
            var type = component.GetType();
            Assert.All(kept, old => Assert.NotSame(type, old.GetType()));
            Assert.Same(_manager.Plugins[0].RuntimeAssembly, type.Assembly);
            Assert.Same(type, Assert.Single(ElementFactory.GetDerivedTypesFrom<EntityComponent>(), found => found.Name == "UsedComponent"));
            Assert.Same(type, EditorWorldOperations.ComponentTypes["UsedComponent"]);
            Assert.Equal(1, _registries.ComponentEditors.Count);
            Assert.Same(type, _registries.ComponentEditors.Find(type).ComponentType);

            kept.Add(component);
            oldWorld = world;
        }
    }

    private string RuntimeAssemblyPath => Path.Combine(_project.Path, "Plugins", "Used", "Binaries", "Runtime", "Used.Runtime.dll");

    // The helpers below run in their own frames: a local of the test would keep the collectible context alive in a Debug build.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Start()
    {
        _manager.Load(_project.Settings, _project.Path);
        Assert.Null(_manager.Plugins[0].Error);
        Assert.Empty(_host.Activate(_loader.LoadEditorModules(), _project.Path));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void UseTheEditorParts()
    {
        var window = new MGWindow(HeadlessUiTestHarness.NewDesktop().Desktop, 0, 0, 640, 480);
        var views = new PluginPanelViews(window, _registries.Panels, _ => new MGTextBlock(window, "unavailable"));
        var view = Assert.IsAssignableFrom<MGContentPresenter>(views.GetOrCreate(PluginPanels.GetPanelId("Used", "tools")));
        Assert.Equal("from the plugin", Assert.IsType<MGTextBlock>(view.Content).Text);

        var entity = new Entity { Name = "Hero", RootComponent = CreateComponent() };
        var details = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = WorldHistory };
        details.CreateContent();
        details.SyncSelection(entity, entity.RootComponent);
        Assert.True(details.ComponentInspector.Tree.TryFind("Used/Speed", out _));

        EditorPluginHost.Execute(Assert.Single(_registries.Menus.Entries));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private World CreateWorld()
    {
        var world = new World { Name = "Used" };
        world.AddEntity(new Entity { Name = "Hero", RootComponent = CreateComponent() });
        world.Update(0f);
        _project.Events.Clear();
        return world;
    }

    private static SceneComponent CreateComponent() => (SceneComponent)ElementFactory.Create<EntityComponent>("UsedComponent");

    private static string RuntimeSource(int version) => PluginTestProject.ReportingPlugin("Used", $$"""
        System.EventHandler handler = (sender, e) => Events.Add("event {{version}}");
        CasaEngine.Tests.Plugins.ReloadProbe.Raised += handler;
        context.Registrations.Add(() => CasaEngine.Tests.Plugins.ReloadProbe.Raised -= handler);
        """) + $$"""
        public class UsedComponent : CasaEngine.Framework.Scene.Entities.Components.SceneComponent
        {
            [CasaEngine.Core.Serialization.SerializedProperty("speed")]
            public float Speed { get; set; }
            public override void Update(float elapsedTime) => Events.Add("update {{version}}");
            public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => new UsedComponent { Speed = Speed };
        }
        """;

    private const string EditorSource = """
        using CasaEngine.Editor.Extensibility;
        using MGUI.Core.UI;
        using MGUI.Core.UI.Inspector;

        public class UsedEditor : IEditorPlugin
        {
            public void Activate(IEditorPluginContext context)
            {
                float value = 0;
                context.Panels.Register(new EditorPanelContribution
                {
                    Id = "tools", Title = "Tools", CreateContent = window => { Events.Add("panel"); return new MGTextBlock(window, "from the plugin"); },
                });
                context.ComponentEditors.Register(typeof(UsedComponent), () => new UsedComponentEditor());
                context.Menus.Register(new EditorMenuCommand
                {
                    Label = "Run",
                    Execute = () =>
                    {
                        Events.Add("command");
                        context.History.Execute(new CasaEngine.EditorServices.History.EditorDelegateCommand("Run", () => value = 1, () => value = 0));
                    },
                });
            }

            public void Deactivate() { }
        }

        public class UsedComponentEditor : IComponentEditor
        {
            public void Build(InspectorBuilder builder, IComponentEditorContext context)
            {
                Events.Add("component editor");
                context.AddProperties(builder, context.Component, "Used");
            }
        }
        """ + PluginTestProject.EventsSource;

    private static readonly string[] EditorReferences =
    {
        typeof(IEditorPlugin).Assembly.Location,
        typeof(IEditorCommand).Assembly.Location,
        typeof(MGElement).Assembly.Location,
        typeof(MGUI.Shared.Helpers.GeneralUtils).Assembly.Location,
    };
}
