using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The life of the editor modules without the editor: order, isolated failures, complete removal (ADR-0407).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorPluginHostTests : IDisposable
{
    private static readonly EditorHistoryContext WorldHistory = new(EditorHistoryContextKind.World, "plugin-host-tests");

    private readonly PluginTestProject _project = new();
    private readonly PluginManager _manager = new() { FailurePolicy = PluginFailurePolicy.Continue };
    private readonly EditorPluginModuleLoader _loader;
    private readonly EditorExtensionRegistries _registries = new();
    private readonly EditorSelection _selection = new();
    private readonly EditorHistoryService _history = new();
    private readonly List<string> _openedPanels = new();
    private readonly EditorPluginHost _host;

    public EditorPluginHostTests()
    {
        _loader = new EditorPluginModuleLoader(_manager);
        _host = new EditorPluginHost(
            _registries,
            () => new EditorSession(_selection, () => null, () => false),
            new EditorHistoryAdapter(_history, WorldHistory),
            _openedPanels.Add);
    }

    public void Dispose()
    {
        _host.Deactivate();
        _manager.Unload();
        _project.Dispose();
    }

    [Fact]
    public void Modules_StartInLoadOrder_AndStopInReverse()
    {
        Add("Base", ReportingEditor("Base"));
        Add("User", ReportingEditor("User"), "Base");
        _manager.Load(_project.Settings, _project.Path);
        _project.Events.Clear();

        Assert.Empty(Activate());
        Assert.Equal(new[] { "Base", "User" }, _host.ActivePluginIds);
        _host.Deactivate();
        _host.Deactivate();

        Assert.Equal(
            new[] { "Base activate", "User activate", "User deactivate", "User removed", "Base deactivate", "Base removed" }, _project.Events);
        Assert.Empty(_host.ActivePluginIds);
    }

    [Fact]
    public void AModuleThatFailsToStart_LeavesNothing_AndTheOthersGoOn()
    {
        Add("Broken", ReportingEditor("Broken", RegisterMenuAndPanel + "throw new System.InvalidOperationException(\"on purpose\");"));
        Add("Sound", ReportingEditor("Sound", RegisterMenuAndPanel));
        _manager.Load(_project.Settings, _project.Path);

        var failure = Assert.Single(Activate());

        Assert.Equal(("Broken", PluginStage.Activate), (failure.PluginId, failure.Stage));
        Assert.Contains("on purpose", failure.Message);
        Assert.Contains("Broken removed", _project.Events);
        Assert.Equal(new[] { "Sound" }, _host.ActivePluginIds);
        Assert.Equal("Sound", Assert.Single(_registries.Menus.Entries).PluginId);
        Assert.Equal("Sound", Assert.Single(_registries.Panels.Entries).PluginId);
        Assert.All(_manager.Plugins, plugin => Assert.Equal(LoadedPluginState.Loaded, plugin.State));
    }

    [Theory]
    [InlineData("public class Nothing { }", "none")]
    [InlineData("public class One : Two { } public class Two : CasaEngine.Editor.Extensibility.IEditorPlugin { public void Activate(CasaEngine.Editor.Extensibility.IEditorPluginContext context) { } public void Deactivate() { } }", "One, Two")]
    [InlineData("public class Hidden : CasaEngine.Editor.Extensibility.IEditorPlugin { private Hidden() { } public void Activate(CasaEngine.Editor.Extensibility.IEditorPluginContext context) { } public void Deactivate() { } }", "public constructor")]
    public void AModuleWithoutOneUsableEntryPoint_IsRefusedWithTheReason(string source, string reason)
    {
        Add("Wrong", source);
        _manager.Load(_project.Settings, _project.Path);

        Assert.Contains(reason, Assert.Single(Activate()).Message);
    }

    [Fact]
    public void AModuleThatFailsToStop_IsStillRemoved()
    {
        Add("Stubborn", ReportingEditor("Stubborn", RegisterMenuAndPanel, "throw new System.InvalidOperationException();"));
        _manager.Load(_project.Settings, _project.Path);
        Activate();

        _host.Deactivate();

        Assert.Empty(_registries.Menus.Entries);
        Assert.Empty(_registries.Panels.Entries);
    }

    [Fact]
    public void AfterDeactivate_TheCodeOfTheModulesIsUnloaded()
    {
        Add("Gone", ReportingEditor("Gone", RegisterMenuAndPanel + "context.Session.SelectionChanged += () => Events.Add(\"selection\");"));
        _manager.Load(_project.Settings, _project.Path);
        Activate();
        _selection.SetSelectedEntity(new Entity { Name = "Hero" });
        Assert.Contains("selection", _project.Events);

        _host.Deactivate();
        _project.Events.Clear();
        _selection.Clear();

        Assert.Empty(_project.Events);
        Assert.True(_manager.Unload());
    }

    [Fact]
    public void ACommandThatFails_IsLogged_AndTheEditorGoesOn()
    {
        var entry = new PluginMenuEntry("first", "First", new EditorMenuCommand
        {
            Label = "Fail",
            Execute = () => throw new InvalidOperationException(),
            IsEnabled = () => throw new InvalidOperationException(),
        });

        EditorPluginHost.Execute(entry);

        Assert.False(EditorPluginHost.IsEnabled(entry));
    }

    [Fact]
    public void ASelectionOfAnEntityAndItsComponent_IsReportedOnce()
    {
        var session = new EditorSession(_selection, () => null, () => true);
        var reports = 0;
        session.SelectionChanged += () => reports++;
        var entity = new Entity { Name = "Hero", RootComponent = new CasaEngine.Framework.Scene.Entities.Components.LightComponent() };

        _selection.SetSelectedComponent(entity.RootComponent);

        Assert.Equal(1, reports);
        Assert.Same(entity, session.SelectedEntity);
        Assert.Same(entity.RootComponent, session.SelectedComponent);
        Assert.True(session.IsPlaying);
        session.Stop();
        _selection.Clear();
        Assert.Equal(1, reports);
    }

    [Fact]
    public void TheHistoryOfAPlugin_IsTheOneOfItsContext()
    {
        var history = new EditorHistoryAdapter(_history, WorldHistory);
        var value = 0;

        history.BeginGesture("Drag");
        history.Execute(new EditorDelegateCommand("Set", () => value = 1, () => value = 0));
        history.Execute(new EditorDelegateCommand("Set", () => value = 2, () => value = 1));
        history.EndGesture();

        Assert.Equal(2, value);
        _history.GetOrCreate(WorldHistory).Undo();
        Assert.Equal(0, value);
        _history.IsSuspended = true;
        Assert.True(history.IsSuspended);
        history.Execute(new EditorDelegateCommand("Set", () => value = 3, () => value = 0));
        Assert.Equal(0, value);
    }

    [Fact]
    public void APanel_ShowsItsPlugin_ThenSaysItIsUnavailable_ThenShowsItAgain()
    {
        var window = CreateWindow();
        var views = new PluginPanelViews(window, _registries.Panels, panelId => new MGTextBlock(window, "unavailable " + panelId));
        var panelId = PluginPanels.GetPanelId("first", "tools");

        var view = Assert.IsAssignableFrom<MGContentPresenter>(views.GetOrCreate(panelId));
        Assert.Equal("unavailable " + panelId, Assert.IsType<MGTextBlock>(view.Content).Text);

        var contents = new List<DisposableContent>();
        var registration = _registries.Panels.Register("first", CreatePanel(w =>
        {
            contents.Add(new DisposableContent(w));
            return contents[^1];
        }));
        views.Refresh();
        Assert.Same(contents[0], view.Content);
        Assert.Same(view, views.GetOrCreate(panelId));

        registration.Dispose();
        views.Refresh();
        Assert.IsType<MGTextBlock>(view.Content);
        Assert.Equal(1, contents[0].DisposeCount);
    }

    [Fact]
    public void ThePanels_AreCreatedOnlyOnceTheWorldIsOpen()
    {
        var window = CreateWindow();
        var views = new PluginPanelViews(window, _registries.Panels, _ => new MGTextBlock(window, "unavailable"));
        var worldIsOpen = false;
        var created = new List<bool>();
        _registries.Panels.Register("first", CreatePanel(w =>
        {
            created.Add(worldIsOpen);
            return new DisposableContent(w);
        }));
        views.Suspend();
        var view = Assert.IsAssignableFrom<MGContentPresenter>(views.GetOrCreate(PluginPanels.GetPanelId("first", "tools")));
        views.Refresh();
        Assert.Empty(created);

        worldIsOpen = true;
        views.Resume();
        views.Resume();

        Assert.Equal(new[] { true }, created);
        Assert.IsType<DisposableContent>(view.Content);
    }

    [Fact]
    public void APanelWhoseContentFails_IsUnavailable()
    {
        var window = CreateWindow();
        var views = new PluginPanelViews(window, _registries.Panels, _ => new MGTextBlock(window, "unavailable"));
        _registries.Panels.Register("first", CreatePanel(_ => throw new InvalidOperationException()));

        var view = Assert.IsAssignableFrom<MGContentPresenter>(views.GetOrCreate(PluginPanels.GetPanelId("first", "tools")));

        Assert.IsType<MGTextBlock>(view.Content);
    }

    [Fact]
    public void AClosedPanel_AndAPanelTheNewLayoutDoesNotHave_AreDisposed()
    {
        var window = CreateWindow();
        var views = new PluginPanelViews(window, _registries.Panels, _ => new MGTextBlock(window, "unavailable"));
        var content = new DisposableContent(window);
        _registries.Panels.Register("first", CreatePanel(_ => content));
        var panelId = PluginPanels.GetPanelId("first", "tools");

        views.GetOrCreate(panelId);
        views.Release(panelId);
        Assert.Equal(1, content.DisposeCount);

        views.GetOrCreate(panelId);
        views.ReleaseAbsent(_ => true);
        Assert.Equal(1, content.DisposeCount);
        views.ReleaseAbsent(_ => false);
        Assert.Equal(2, content.DisposeCount);
    }

    [Fact]
    public void ThePanelRegistry_AlsoFindsThePanelsThatComeAndGo()
    {
        var added = new EditorPanelDescriptor { Id = "plugin:first:tools", Title = "Tools", Kind = EditorPanelKind.Tool, ContentFactory = () => null };
        var registry = new EditorPanelRegistry(Array.Empty<EditorPanelDescriptor>(), panelId => panelId == added.Id ? added : null);

        Assert.True(registry.TryGetDescriptor(added.Id, out var found));
        Assert.Same(added, found);
        Assert.Same(added, registry.GetDescriptor(added.Id));
        Assert.False(registry.TryGetDescriptor("other", out _));
        Assert.Throws<KeyNotFoundException>(() => registry.GetDescriptor("other"));
    }

    private const string RegisterMenuAndPanel = """
        context.Menus.Register(new CasaEngine.Editor.Extensibility.EditorMenuCommand { Label = "Run", Execute = () => Events.Add("run") });
        context.Panels.Register(new CasaEngine.Editor.Extensibility.EditorPanelContribution { Id = "tools", Title = "Tools", CreateContent = window => null });
        """;

    private static string ReportingEditor(string name, string activate = "", string deactivate = "") => $$"""
        public class {{name}}Editor : CasaEngine.Editor.Extensibility.IEditorPlugin
        {
            public void Activate(CasaEngine.Editor.Extensibility.IEditorPluginContext context)
            {
                Events.Add("{{name}} activate");
                context.Registrations.Add(() => Events.Add("{{name}} removed"));
                {{activate}}
            }

            public void Deactivate()
            {
                Events.Add("{{name}} deactivate");
                {{deactivate}}
            }
        }
        """ + PluginTestProject.EventsSource;

    private static EditorPanelContribution CreatePanel(Func<MGWindow, MGElement> createContent)
        => new() { Id = "tools", Title = "Tools", CreateContent = createContent };

    private static MGWindow CreateWindow() => new(HeadlessUiTestHarness.NewDesktop().Desktop, 0, 0, 320, 240);

    private void Add(string id, string editorSource, params string[] dependencies)
    {
        _project.AddPlugin(id, PluginTestProject.ReportingPlugin(id), dependencies);
        _project.AddEditorModule(id, editorSource, EditorReferences);
    }

    private static readonly string[] EditorReferences =
    {
        typeof(IEditorPlugin).Assembly.Location,
        typeof(IEditorCommand).Assembly.Location,
        typeof(MGElement).Assembly.Location,
        typeof(MGUI.Shared.Helpers.GeneralUtils).Assembly.Location,
    };

    // In its own frame: the modules hold their assemblies.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private IReadOnlyList<PluginFailure> Activate() => _host.Activate(_loader.LoadEditorModules(), _project.Path);

    private sealed class DisposableContent : MGTextBlock, IDisposable
    {
        public DisposableContent(MGWindow window)
            : base(window, "content")
        {
        }

        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;
    }
}
