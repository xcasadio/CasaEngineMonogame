using System.ComponentModel;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The editor's bindings of the MGUI inspector (ADR-0308, plan T2.1): a value committed in the inspector is one entry of the
/// editor history, undo restores it, an unchanged value adds no entry and a suspended history refuses the value; the runtime
/// inspection attributes become ranges, steps and the "Advanced" group; asset ids and color-like vectors get their editors.
/// The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorInspectorBindingTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "editor-inspector-binding-tests");

    public EditorInspectorBindingTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private sealed class Sample
    {
        public Vector3 TintValue { get; set; }

        [DisplayName("Fog Color")]
        public Vector3 Fog { get; set; }

        public Vector3 Offset { get; set; }

        public Guid MaterialAssetId { get; set; }

        public Guid Identifier { get; set; }
    }

    private static InspectorTree Build(object target, IInspectorValueWriter writer)
    {
        InspectorBuilder builder = new();
        InspectorReflection.AddProperties(builder.Category("Component"), target, EditorInspectorOptions.Create(writer));
        return builder.Build();
    }

    private static IInspectorProperty<T> Find<T>(InspectorTree tree, string id)
    {
        Assert.True(tree.TryFind(id, out InspectorNode node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    [Fact]
    public void A_Committed_Value_Is_One_History_Entry_That_Undo_Restores()
    {
        var light = new LightComponent { Intensity = 1f };
        var applied = new List<string>();
        var writer = new EditorInspectorValueWriter(Context, (_, name) => $"Edit Light {name}", (_, name) => applied.Add(name));
        IInspectorProperty<float> intensity = Find<float>(Build(light, writer), "Component/Intensity");

        Assert.True(intensity.TrySetValue(2.5f));

        EditorHistoryStack stack = EditorHistoryService.Current.GetOrCreate(Context);
        Assert.Equal(2.5f, light.Intensity);
        Assert.True(stack.CanUndo);
        Assert.Equal("Edit Light Intensity", stack.UndoDescription);
        Assert.Single(applied);

        stack.Undo();
        Assert.Equal(1f, light.Intensity);
        Assert.False(stack.CanUndo);
        stack.Redo();
        Assert.Equal(2.5f, light.Intensity);
        Assert.Equal(["Intensity", "Intensity", "Intensity"], applied);
    }

    [Fact]
    public void An_Unchanged_Value_Adds_No_Entry()
    {
        var light = new LightComponent { Intensity = 1f };
        IInspectorProperty<float> intensity = Find<float>(Build(light, new EditorInspectorValueWriter(Context)), "Component/Intensity");

        Assert.True(intensity.TrySetValue(1f));

        Assert.False(EditorHistoryService.Current.TryGet(Context, out EditorHistoryStack stack) && stack.CanUndo);
    }

    [Fact]
    public void A_Suspended_History_Refuses_The_Value()
    {
        var light = new LightComponent { Intensity = 1f };
        IInspectorProperty<float> intensity = Find<float>(Build(light, new EditorInspectorValueWriter(Context)), "Component/Intensity");
        EditorHistoryService.Current.IsSuspended = true;

        Assert.False(intensity.TrySetValue(3f));

        Assert.Equal(1f, light.Intensity);
    }

    [Fact]
    public void An_Empty_History_Context_Is_Refused()
        => Assert.Throws<ArgumentException>(() => new EditorInspectorValueWriter(EditorHistoryContext.Empty));

    [Fact]
    public void The_Runtime_Attributes_Become_Ranges_Steps_And_The_Advanced_Group()
    {
        InspectorTree tree = Build(new LightComponent(), new EditorInspectorValueWriter(Context));

        InspectorPropertyMetadata outerCone = Find<float>(tree, "Component/OuterConeAngleDegrees").Metadata;
        Assert.True(outerCone.HasRange);
        Assert.Equal(0.0, outerCone.Minimum);
        Assert.Equal(89.0, outerCone.Maximum);
        Assert.Equal(0.1, Find<float>(tree, "Component/Intensity").Metadata.Step);
        Assert.Same(InspectorPropertyMetadata.None, Find<Color>(tree, "Component/Color").Metadata);

        Assert.True(tree.TryFind("Component/Advanced", out InspectorNode advanced));
        Assert.False(advanced.IsExpandedByDefault);
        Find<Color>(tree, "Component/Advanced/SpecularColor");
    }

    [Fact]
    public void The_Inspector_Shows_The_Properties_The_Editor_Edits()
    {
        InspectorTree tree = Build(new LightComponent(), new EditorInspectorValueWriter(Context));

        Assert.False(tree.TryFind("Component/Owner", out _));
        Assert.False(tree.TryFind("Component/Name", out _));
        Assert.False(tree.TryFind("Component/Direction", out _));
        Assert.False(tree.TryFind("Component/InnerConeAngleRadians", out _));
        Find<LightType>(tree, "Component/Type");
        Find<bool>(tree, "Component/CastShadows");
    }

    [Fact]
    public void Asset_Ids_And_Color_Like_Vectors_Get_Their_Editors()
    {
        InspectorTree tree = Build(new Sample(), new EditorInspectorValueWriter(Context));

        Assert.Equal(EditorInspectorOptions.AssetEditorKey, Find<Guid>(tree, "Component/MaterialAssetId").EditorKey);
        Assert.Null(Find<Guid>(tree, "Component/Identifier").EditorKey);
        Assert.Equal(InspectorEditorRegistry.ColorEditorKey, Find<Vector3>(tree, "Component/TintValue").EditorKey);
        Assert.Equal(InspectorEditorRegistry.ColorEditorKey, Find<Vector3>(tree, "Component/Fog").EditorKey);
        Assert.Null(Find<Vector3>(tree, "Component/Offset").EditorKey);

        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        Assert.Equal((InspectorValueEditorFactory)EditorAssetValueEditor.Create, registry.Resolve(Find<Guid>(tree, "Component/MaterialAssetId")));
        Assert.NotEqual((InspectorValueEditorFactory)EditorAssetValueEditor.Create, registry.Resolve(Find<Guid>(tree, "Component/Identifier")));
    }
}
