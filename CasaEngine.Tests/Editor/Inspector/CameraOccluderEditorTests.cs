using CasaEngine.Editor.Runtime;
using System.ComponentModel;
using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The camera occluder and its target in the editor (ADR-0394 D13): both can be added to an entity, and the generic inspector
/// shows their settings in the "Camera Occlusion" category, with a description and a default value. The editor history is
/// global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraOccluderEditorTests : IDisposable
{
    private const string Category = "Camera Occlusion";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "camera-occluder-editor-tests");

    public CameraOccluderEditorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static InspectorTree Build(EntityComponent component)
        => ComponentEditorRegistry.Create(null, component, null, Context).BuildTree();

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    [Fact]
    public void BothComponents_CanBeAddedToAnEntity()
    {
        IReadOnlyDictionary<string, Type> addable = EditorWorldOperations.ComponentTypes;

        Assert.Equal(typeof(CameraOccluderComponent), addable["Camera Occluder"]);
        Assert.Equal(typeof(CameraOcclusionTargetComponent), addable["Camera Occlusion Target"]);
    }

    [Theory]
    [InlineData(typeof(CameraOccluderComponent), new[]
    {
        nameof(CameraOccluderComponent.Response), nameof(CameraOccluderComponent.Test), nameof(CameraOccluderComponent.BlockSegment),
        nameof(CameraOccluderComponent.BlockCameraVolume), nameof(CameraOccluderComponent.CameraRadius),
        nameof(CameraOccluderComponent.TargetClearance), nameof(CameraOccluderComponent.ShowDelaySeconds),
        nameof(CameraOccluderComponent.FadeOutSeconds), nameof(CameraOccluderComponent.FadeInSeconds),
    })]
    [InlineData(typeof(CameraOcclusionTargetComponent), new[]
    {
        nameof(CameraOcclusionTargetComponent.TargetEntityName), nameof(CameraOcclusionTargetComponent.Bone),
        nameof(CameraOcclusionTargetComponent.Offset),
    })]
    public void EverySetting_IsARowOfItsCategory_WithADescriptionAndADefault(Type type, string[] settings)
    {
        var component = (EntityComponent)Activator.CreateInstance(type)!;
        InspectorTree tree = Build(component);

        foreach (string setting in settings)
        {
            string id = "Properties/" + Category + "/" + setting;
            Assert.True(tree.TryFind(id, out InspectorNode node), id);
            Assert.NotNull(node.Property);

            PropertyInfo property = type.GetProperty(setting)!;
            Assert.False(string.IsNullOrWhiteSpace(property.GetCustomAttribute<DescriptionAttribute>()?.Description), setting);
            DefaultValueAttribute defaultValue = property.GetCustomAttribute<DefaultValueAttribute>();
            if (defaultValue != null)
            {
                Assert.Equal(defaultValue.Value, property.GetValue(component));
            }
        }
    }

    [Fact]
    public void ASetting_IsWrittenThroughTheHistory()
    {
        var marker = new CameraOccluderComponent();
        InspectorTree tree = Build(marker);
        Assert.True(tree.TryFind("Properties/" + Category + "/" + nameof(CameraOccluderComponent.ShowDelaySeconds), out InspectorNode node));
        var delay = Assert.IsAssignableFrom<IInspectorProperty<float>>(node.Property);

        Assert.True(delay.TrySetValue(1.5f));
        Assert.Equal(1.5f, marker.ShowDelaySeconds);

        Stack.Undo();
        Assert.NotEqual(1.5f, marker.ShowDelaySeconds);
    }
}
