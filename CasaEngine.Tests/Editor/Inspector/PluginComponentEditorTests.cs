using CasaEngine.Core.Serialization;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The component editors of the plugins in the Details panel. The registries and the history are global state, hence the collection.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginComponentEditorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "plugin-component-editor-tests");

    private readonly EditorPluginContext _plugin = new(EditorExtensionRegistries.Current, "sample", "Sample", "", "", null, null, null);

    public PluginComponentEditorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        _plugin.Registrations.Dispose();
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    [Fact]
    public void A_Plugin_Editor_Of_The_Same_Type_Comes_Before_The_Built_In_One()
    {
        var light = new LightComponent();
        Assert.IsType<LightComponentEditor>(Create(light));

        Register(typeof(LightComponent), (_, _) => { });
        Assert.IsType<PluginComponentEditor>(Create(light));

        _plugin.Registrations.Dispose();
        Assert.IsType<LightComponentEditor>(Create(light));
    }

    [Fact]
    public void The_Closest_Type_Wins_Whoever_Registered_It()
    {
        Register(typeof(SceneComponent), (_, _) => { });

        // LightComponent is closer than SceneComponent; a plain scene component has nothing closer.
        Assert.IsType<LightComponentEditor>(Create(new LightComponent()));
        Assert.IsType<PluginComponentEditor>(Create(new ProbeSceneComponent()));

        Register(typeof(ProbeLightComponent), (_, _) => { });
        Assert.IsType<PluginComponentEditor>(Create(new ProbeLightComponent()));
    }

    [Fact]
    public void A_Value_Written_By_The_Plugin_Can_Be_Undone()
    {
        var light = new LightComponent { Intensity = 1f };
        int applied = 0;
        Register(typeof(LightComponent), (builder, context) =>
            builder.Category("Sample").Property("Power", context.CreateProperty("Power", () => light.Intensity, value => light.Intensity = value, () => applied++)));

        InspectorTree tree = Create(light).BuildTree();
        Assert.True(tree.TryFind("Sample/Power", out InspectorNode node));
        Assert.True(Assert.IsAssignableFrom<IInspectorProperty<float>>(node.Property).TrySetValue(4f));

        Assert.Equal(4f, light.Intensity);
        Assert.Equal("Edit Light Power", Stack.UndoDescription);

        Stack.Undo();
        Assert.Equal(1f, light.Intensity);
        Assert.Equal(2, applied);
    }

    [Fact]
    public void Add_Properties_Lists_The_Properties_Less_The_Excluded_Ones()
    {
        var component = new ProbeSceneComponent();
        Register(typeof(ProbeSceneComponent), (builder, context) =>
            Assert.True(context.AddProperties(builder, context.Component, "Probe", nameof(ProbeSceneComponent.Hidden))));

        InspectorTree tree = Create(component).BuildTree();

        Assert.True(tree.TryFind("Probe/Shown", out _));
        Assert.False(tree.TryFind("Probe/Hidden", out _));
    }

    [Fact]
    public void Request_Refresh_Reaches_The_Panel()
    {
        int refreshes = 0;
        Register(typeof(ProbeSceneComponent), (_, context) => context.RequestRefresh());

        ComponentEditorRegistry.Create(null, new ProbeSceneComponent(), () => refreshes++, Context).BuildTree();

        Assert.Equal(1, refreshes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Failing_Editor_Gives_Way_To_The_Generic_One(bool failInFactory)
    {
        ((IEditorPluginContext)_plugin).ComponentEditors.Register(typeof(ProbeSceneComponent), () => failInFactory
            ? throw new InvalidOperationException("factory")
            : new DelegateEditor((builder, _) =>
            {
                builder.Category("Half done");
                throw new InvalidOperationException("build");
            }));

        InspectorTree tree = Create(new ProbeSceneComponent()).BuildTree();

        Assert.True(tree.TryFind("Properties/Shown", out _));
        Assert.False(tree.TryFind("Half done", out _));
    }

    private void Register(Type componentType, Action<InspectorBuilder, IComponentEditorContext> build)
        => ((IEditorPluginContext)_plugin).ComponentEditors.Register(componentType, () => new DelegateEditor(build));

    private static ComponentEditorBase Create(EntityComponent component)
        => ComponentEditorRegistry.Create(null, component, historyContext: Context);

    private sealed class DelegateEditor(Action<InspectorBuilder, IComponentEditorContext> build) : IComponentEditor
    {
        public void Build(InspectorBuilder builder, IComponentEditorContext context) => build(builder, context);
    }

    private sealed class ProbeLightComponent : LightComponent;

    private sealed class ProbeSceneComponent : SceneComponent
    {
        [SerializedProperty("shown")]
        public float Shown { get; set; }

        [SerializedProperty("hidden")]
        public float Hidden { get; set; }

        public override EntityComponent Clone() => new ProbeSceneComponent { Shown = Shown, Hidden = Hidden };
    }
}
