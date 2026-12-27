using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Plugins;

/// <summary>
/// The code of a plugin after real use of what it adds to the editor (ADR-0406, ADR-0407). The window that showed it stays open, as
/// the main window of the editor does: nothing holds the old code once the editor let go of it. Old code that something else keeps in
/// memory is never called nor found again.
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
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGDesktop _desktop;
    private readonly MGWindow _window;
    private readonly PluginPanelViews _views;
    private readonly EntityDetailsPanel _details;
    private EntityInspectorPanel _debugEntities;
    private int _time;

    public EditorPluginUnloadTests()
    {
        // The editor creates its window before it opens a project. The order matters: the first time System.Xaml resolves an assembly
        // name, for the default resources of the desktop, it keeps every assembly loaded at that moment in a static cache.
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
        _window = new MGWindow(_desktop, 0, 0, 640, 480);
        _desktop.Windows.Add(_window);
        _views = new PluginPanelViews(_window, _registries.Panels, _ => new MGTextBlock(_window, "unavailable"));
        _details = new EntityDetailsPanel(_window, includeComponentTree: false) { HistoryContext = WorldHistory };
        var docks = new MGDockPanel(_window);
        docks.TryAddChild(_details.CreateContent(), Dock.Top);
        docks.TryAddChild(_views.GetOrCreate(PluginPanels.GetPanelId("Used", "container")), Dock.Top);
        docks.TryAddChild(_views.GetOrCreate(PluginPanels.GetPanelId("Used", "tools")), Dock.Top);
        _window.SetContent(docks);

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
    public void APluginThatWasUsed_IsNotHeld_WhileTheWindowStaysOpen()
    {
        UseTheEditorParts();
        Assert.Contains("panel", _project.Events);
        Assert.Contains("component editor", _project.Events);
        Assert.Contains("command", _project.Events);

        LetGoOfThePlugin();

        Assert.True(_manager.Unload());
        GC.KeepAlive(_window);
    }

    [Fact]
    public void APanelDerivedFromAContainerOfMgui_AndTheWindowItOpenedAndClosed_AreNotHeld()
    {
        _views.Refresh();
        Advance();
        Assert.Contains("container updated", _project.Events);
        Assert.Contains("window opened", _project.Events);
        Assert.Contains("window closed", _project.Events);
        Assert.Empty(_window.NestedWindows);

        LetGoOfThePlugin();

        Assert.True(_manager.Unload());
        GC.KeepAlive(_window);
    }

    [Fact]
    public void AnEnumerationShownInTheDetails_IsNotHeld()
    {
        ShowModeInTheDetails();

        LetGoOfThePlugin();

        Assert.True(_manager.Unload());
        GC.KeepAlive(_window);
    }

    [Fact]
    public void ThePropertiesListedForTheRemoteCommands_AreNotHeld()
    {
        ListThePropertiesOfTheComponents();

        LetGoOfThePlugin();

        Assert.True(_manager.Unload());
    }

    [Fact]
    public void AComponentChosenInTheDebugTools_IsNotHeld()
    {
        ChooseInTheDebugTools();

        LetGoOfThePlugin();

        Assert.True(_manager.Unload());
        GC.KeepAlive(_debugEntities);
    }

    /// <summary>GameEditor reloads within one frame: the desktop still has what it drew last, so the code is freed after its next update.</summary>
    [Fact]
    public void CodeUnloadedInTheFrameThatShowedIt_IsFreedSomeFramesLater()
    {
        UseTheEditorParts();
        LetGoOfThePlugin(advance: false);
        Assert.False(_manager.Unload(), "the desktop still has its last frame");

        Assert.Null(_manager.UpdateReleaseCheck());
        Advance();
        Assert.Null(_manager.UpdateReleaseCheck());
        Assert.True(_manager.UpdateReleaseCheck());
        Assert.Null(_manager.UpdateReleaseCheck());
        GC.KeepAlive(_window);
    }

    /// <summary>The entry of the history holds the state, the asset and the counted hold of the plugin until the reload forgets it.</summary>
    [Fact]
    public void ASharedAssetEditedAndSaved_StillInTheHistory_IsNotHeldAfterAReload()
    {
        var edits = new PendingSharedAssetEdits();
        var guard = new SharedAssetReloadGuard(edits, new EditorPluginReloadCoordinator(_manager, _loader));
        _project.Events.Clear();
        EditAndSaveTheAsset(edits);
        Assert.Equal(0, edits.Count);
        Assert.True(_history.GetOrCreate(WorldHistory).CanUndo);
        Assert.Equal(new[] { "acquired", "acquired", "freed" }, _project.Events);

        guard.Release();
        LetGoOfThePlugin();

        Assert.Equal(new[] { "acquired", "acquired", "freed", "freed" }, _project.Events);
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
        _views.Refresh();
        var view = Assert.IsAssignableFrom<MGContentPresenter>(_views.GetOrCreate(PluginPanels.GetPanelId("Used", "tools")));
        Assert.Equal("from the plugin", Assert.IsType<MGTextBlock>(view.Content).Text);

        ShowInTheDetails(CreateComponent());
        Assert.True(_details.ComponentInspector.Tree.TryFind("Used/Speed", out _));

        EditorPluginHost.Execute(Assert.Single(_registries.Menus.Entries));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ShowModeInTheDetails()
    {
        ShowInTheDetails((SceneComponent)ElementFactory.Create<EntityComponent>("UsedModeComponent"));
        var found = new List<MGUI.Core.UI.Inspector.InspectorNode>();
        _details.ComponentInspector.Tree.CollectMatching(found, "Mode");
        Assert.Contains(found, node => node.Property?.ValueType.IsEnum == true);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ListThePropertiesOfTheComponents()
    {
        foreach (var (type, name) in new[] { ("UsedComponent", "Speed"), ("UsedModeComponent", "Mode") })
        {
            var component = (SceneComponent)ElementFactory.Create<EntityComponent>(type);
            var summary = RemoteWorldModel.DescribeComponent(new Entity { RootComponent = component }, component, includeProperties: true);
            Assert.Contains(summary.Properties, property => property.Name == name);

            var listed = Assert.Single(EditorPropertyRules.GetEditableProperties(component), property => property.Name == name);
            var value = listed.PropertyType.IsEnum ? Enum.GetValues(listed.PropertyType).GetValue(1) : 7f;
            Assert.True(EditorWorldOperations.SetProperty(WorldHistory, "Set", component, listed, value));
            Assert.Equal(value, listed.GetValue(component));
        }

        EditorHistoryService.Current.Remove(WorldHistory);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ShowInTheDetails(SceneComponent component)
    {
        _details.SyncSelection(new Entity { Name = "Hero", RootComponent = component }, component);
        Advance();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ChooseInTheDebugTools()
    {
        var world = CreateWorld();
        _debugEntities = new EntityInspectorPanel(_window, () => world);
        _debugEntities.Update();
        _debugEntities.Select(world.Entities.Single().Id);
        Assert.NotEqual(Guid.Empty, _debugEntities.SelectedId);
        world = null;
    }

    /// <summary>What GameEditor does before the modules are unloaded, in the same order.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void LetGoOfThePlugin(bool advance = true)
    {
        _history.ClearCommands();
        _details.SyncSelection(null, null);
        _debugEntities?.Release();
        _host.Deactivate();
        _views.Refresh();
        if (advance)
        {
            Advance();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Advance()
    {
        for (var frame = 0; frame < 3; frame++)
        {
            _details.Update();
            HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _time += 16);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void EditAndSaveTheAsset(PendingSharedAssetEdits edits)
    {
        var component = CreateComponent();
        Assert.True(ViewportHandleProviderRegistry.Current.TryGetProvider(component.GetType(), out var provider));
        using var target = provider.CreateTarget(component);
        var assetId = target.SharedAsset.AssetId;
        var projectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _project.Path;
        AssetCatalog.AddInternal(new AssetInfo(assetId) { Name = "Used", FileName = "Used.gameMode" });
        try
        {
            var session = new ViewportHandleEditSession(_history, WorldHistory, edits, new ViewportHandleSelection(() => null, _ => { }));
            var handle = new ViewportHandleId("used", 0);
            Assert.True(session.Arm(target, handle));
            Assert.True(session.Move(Microsoft.Xna.Framework.Vector3.UnitX));
            Assert.True(session.Commit());
            Assert.Single(edits.GetModifiedAssets());
            Assert.True(edits.TrySaveAll(out var error), error);
            Assert.True(File.Exists(Path.Combine(_project.Path, "Used.gameMode")));
        }
        finally
        {
            AssetCatalog.ClearInternal();
            EngineEnvironment.ProjectPath = projectPath;
        }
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

        public enum UsedMode { Slow, Fast }

        public class UsedModeComponent : CasaEngine.Framework.Scene.Entities.Components.SceneComponent
        {
            [CasaEngine.Core.Serialization.SerializedProperty("mode")]
            public UsedMode Mode { get; set; }
            public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => new UsedModeComponent { Mode = Mode };
        }
        """;

    private const string EditorSource = """
        using System;
        using System.Collections.Generic;
        using CasaEngine.Editor.Extensibility;
        using CasaEngine.EditorServices.ViewportHandles;
        using CasaEngine.Framework.Gameplay;
        using CasaEngine.Framework.Scene.Entities.Components;
        using MGUI.Core.UI;
        using MGUI.Core.UI.Containers;
        using MGUI.Core.UI.Inspector;
        using Microsoft.Xna.Framework;

        public class UsedEditor : IEditorPlugin
        {
            public void Activate(IEditorPluginContext context)
            {
                float value = 0;
                context.Panels.Register(new EditorPanelContribution
                {
                    Id = "tools", Title = "Tools", CreateContent = window => { Events.Add("panel"); return new MGTextBlock(window, "from the plugin"); },
                });
                context.Panels.Register(new EditorPanelContribution { Id = "container", Title = "Container", CreateContent = window => new UsedPanel(window) });
                context.ViewportHandles.Register(typeof(UsedComponent), new UsedHandles());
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

        public class UsedPanel : MGStackPanel
        {
            private UsedWindow _opened;

            public UsedPanel(MGWindow window) : base(window, Orientation.Vertical)
            {
                TryAddChild(new MGTextBlock(window, "in a container"));
                _opened = new UsedWindow(window);
                window.AddNestedWindow(_opened);
                Events.Add("window opened");
            }

            public override void UpdateSelf(ElementUpdateArgs UA)
            {
                Events.Add("container updated");
                base.UpdateSelf(UA);
                if (_opened?.TryCloseWindow() == true)
                {
                    Events.Add("window closed");
                    _opened = null;
                }
            }
        }

        public class UsedWindow : MGWindow
        {
            public UsedWindow(MGWindow parent) : base(parent, 10, 10, 100, 80) => SetContent(new MGTextBlock(this, "in a window"));
        }

        // The writer of the editor knows the type of the asset; its holds and its states are of the plugin.
        public class UsedHandles : IViewportHandleProvider
        {
            public IViewportHandleTarget CreateTarget(EntityComponent component) => new UsedTarget(component, new PlayerStartupSettings { HUDClass = "0" });
        }

        public class UsedHold : IDisposable
        {
            public UsedHold() => Events.Add("acquired");
            public void Dispose() => Events.Add("freed");
        }

        public class UsedState(PlayerStartupSettings asset, string value) : IViewportHandleState
        {
            public string Value => value;
            public bool ContentEquals(IViewportHandleState other) => other is UsedState state && state.Value == value;
            public void Restore() => asset.HUDClass = value;
        }

        public class UsedTarget(EntityComponent component, PlayerStartupSettings asset) : IViewportHandleTarget
        {
            public EntityComponent Component => component;
            public long Version { get; private set; }
            public ViewportSharedAsset SharedAsset { get; } = new(Guid.NewGuid(), "Used", asset, () => new UsedHold());
            public IReadOnlyList<ViewportHandleAction> Actions => [];
            public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles) => handles.Add(Handle);
            public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines) { }
            public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle) { handle = Handle; return true; }
            public string Describe(ViewportHandleId id) => "Used";
            public IViewportHandleState CaptureState() => new UsedState(asset, asset.HUDClass);
            public void BeginEdit() { }
            public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta) { asset.HUDClass = totalWorldDelta.X.ToString(); Version++; return true; }
            public void EndEdit(ViewportHandleEditOutcome outcome) { }
            public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason) { reason = ""; return false; }
            public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection) { newSelection = null; return false; }
            public void Dispose() { }
            private static ViewportHandle Handle => new(new ViewportHandleId("used", 0), Vector3.Zero, ViewportHandleStyle.Primary, true);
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
