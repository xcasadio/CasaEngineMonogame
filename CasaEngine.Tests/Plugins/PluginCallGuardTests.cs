using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>An exception of the code of a plugin never leaves the call the editor made (ADR-0407).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginCallGuardTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "plugin-call-guard-tests");

    private readonly EditorPluginContext _plugin = new(EditorExtensionRegistries.Current, "sample", "Sample", "", "", null, null, null);
    private readonly LightComponent _light = new() { Intensity = 1f };
    private bool _fails;

    public void Dispose()
    {
        _plugin.Registrations.Dispose();
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Fact]
    public void ASelectionHandlerThatFails_StopsNeitherTheEditorNorTheOtherHandlers()
    {
        var selection = new EditorSelection();
        var session = new EditorSession(selection, () => null, () => false);
        var reports = 0;
        session.SelectionChanged += () => throw new InvalidOperationException("on purpose");
        session.SelectionChanged += () => reports++;

        selection.SetSelectedEntity(new Entity { Name = "Hero" });

        Assert.Equal(1, reports);
    }

    [Fact]
    public void AnUndoAndARedoThatFail_AreLogged_AndTheHistoryGoesOn()
    {
        var history = new EditorHistoryService();
        history.SetActiveContext(Context);
        var adapter = new EditorHistoryAdapter(history, Context);
        var value = 0;
        adapter.Execute(new EditorDelegateCommand("Set", () => Write(1), () => Write(0)));

        _fails = true;
        Assert.True(history.Undo());
        Assert.True(history.CanRedo);
        Assert.True(history.Redo());
        Assert.True(history.CanUndo);
        Assert.Throws<InvalidOperationException>(() => adapter.Execute(new EditorDelegateCommand("Refused", () => Write(2), () => { })));
        Assert.Equal("Set", history.UndoDescription);

        _fails = false;
        history.Undo();
        Assert.Equal(0, value);

        void Write(int newValue) => value = _fails ? throw new InvalidOperationException("on purpose") : newValue;
    }

    [Fact]
    public void AValueThatCannotBeRead_KeepsItsLastValue()
    {
        var property = CreateIntensity();
        Assert.Equal(1f, property.GetValue());

        _fails = true;
        _light.Intensity = 2f;
        Assert.Equal(1f, property.GetValue());

        _fails = false;
        Assert.Equal(2f, property.GetValue());
    }

    [Fact]
    public void AValueThatCannotBeWritten_IsRefused_AndLeavesNoUndo()
    {
        var property = CreateIntensity();
        _ = property.GetValue();
        _fails = true;

        Assert.False(property.TrySetValue(4f));

        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
        Assert.Equal(1f, _light.Intensity);
    }

    [Fact]
    public void AValueThatCannotBeRead_IsNotWritten_AndNoOldValueIsMadeUp()
    {
        var property = CreateIntensity(() => false);
        _light.Intensity = 2f;
        _fails = true;

        // Never read: what is shown is not a value the component had.
        Assert.False(property.TrySetValue(4f));
        Assert.Equal(2f, _light.Intensity);

        _fails = false;
        Assert.Equal(2f, property.GetValue());
        _light.Intensity = 3f;
        _fails = true;
        Assert.Equal(2f, property.GetValue());
        Assert.False(property.TrySetValue(4f));

        Assert.Equal(3f, _light.Intensity);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);

        _fails = false;
        Assert.True(property.TrySetValue(4f));
        EditorHistoryService.Current.GetOrCreate(Context).Undo();
        Assert.Equal(3f, _light.Intensity);
    }

    [Fact]
    public void DetailsThatFailWhileTheyAreShown_GiveWayToTheGenericOnes()
    {
        ((IEditorPluginContext)_plugin).ComponentEditors.Register(typeof(LightComponent), () => new IntensityEditor(() => true, enabled: () => _fails
            ? throw new InvalidOperationException("on purpose")
            : true));
        var window = new MGWindow(HeadlessUiTestHarness.NewDesktop().Desktop, 0, 0, 640, 480);
        var details = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
        details.CreateContent();
        var entity = new Entity { Name = "Lamp", RootComponent = _light };
        details.SyncSelection(entity, _light);
        details.Update();
        Assert.True(details.ComponentInspector.Tree.TryFind("Sample/Power", out _));

        _fails = true;
        details.Update();

        Assert.False(details.ComponentInspector.Tree.TryFind("Sample/Power", out _));
        Assert.NotEmpty(details.ComponentInspector.Tree.Roots);
    }

    [Fact]
    public void APanelThatFailsAtEveryUpdate_IsReplaced_AndOneThatFailsOnceStays()
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 320, 240);
        desktop.Windows.Add(window);
        var registries = new EditorExtensionRegistries();
        var failures = 0;
        var content = new FailingContent(window, () => failures-- > 0);
        registries.Panels.Register("first", new EditorPanelContribution { Id = "tools", Title = "Tools", CreateContent = _ => content });
        var views = new PluginPanelViews(window, registries.Panels, _ => new MGTextBlock(window, "unavailable"));
        var view = (MGUI.Core.UI.Containers.MGSingleContentHost)views.GetOrCreate(PluginPanels.GetPanelId("first", "tools"));
        window.SetContent(view);

        Advance(3);
        Assert.True(content.Updates > 0);
        failures = 1;
        Advance(3);
        Assert.Same(content, view.Content);

        failures = int.MaxValue;
        Advance(4);
        Assert.Equal("unavailable", Assert.IsType<MGTextBlock>(view.Content).Text);
        Assert.True(content.IsDisposed);

        void Advance(int frames)
        {
            for (var frame = 0; frame < frames; frame++)
            {
                HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, _time += 16);
            }
        }
    }

    private int _time;

    private IInspectorProperty<float> CreateIntensity(Func<bool> writeFails = null)
    {
        ((IEditorPluginContext)_plugin).ComponentEditors.Register(typeof(LightComponent), () => new IntensityEditor(() => _fails, null, writeFails));
        InspectorTree tree = ComponentEditorRegistry.Create(null, _light, historyContext: Context).BuildTree();
        Assert.True(tree.TryFind("Sample/Power", out InspectorNode node));
        return Assert.IsAssignableFrom<IInspectorProperty<float>>(node.Property);
    }

    private sealed class IntensityEditor(Func<bool> fails, Func<bool> enabled, Func<bool> writeFails = null) : IComponentEditor
    {
        public void Build(InspectorBuilder builder, IComponentEditorContext context)
        {
            var light = (LightComponent)context.Component;
            var property = context.CreateProperty("Power", () => enabled == null ? Check(light.Intensity, fails) : light.Intensity, value => light.Intensity = Check(value, writeFails ?? fails));
            builder.Category("Sample").Property("Power", enabled == null ? property : property.WithIsEnabled(enabled));
        }

        private static float Check(float value, Func<bool> fails) => fails() ? throw new InvalidOperationException("on purpose") : value;
    }

    private sealed class FailingContent(MGWindow window, Func<bool> fails) : MGTextBlock(window, "content"), IDisposable
    {
        public int Updates { get; private set; }

        public bool IsDisposed { get; private set; }

        public override void UpdateSelf(ElementUpdateArgs UA)
        {
            Updates++;
            base.UpdateSelf(UA);
            if (fails())
            {
                throw new InvalidOperationException("on purpose");
            }
        }

        public void Dispose() => IsDisposed = true;
    }
}
