using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The component editors give their sections to the MGUI inspector (plan T2.2): Transform rows go through the history, the
/// Light section follows the light type, the Camera section keeps its ranges. The trees are built without a window (no section
/// built by hand); the editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ComponentEditorInspectorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "component-editor-inspector-tests");

    public ComponentEditorInspectorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static InspectorTree Build(EntityComponent component, Action refreshRequested = null)
    {
        ComponentEditorBase editor = ComponentEditorRegistry.Create(null, component, refreshRequested, Context);
        return editor.BuildTree();
    }

    private static IInspectorProperty<T> Find<T>(InspectorTree tree, string id)
    {
        Assert.True(tree.TryFind(id, out InspectorNode node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    [Fact]
    public void The_Transform_Rows_Write_Through_The_History()
    {
        var light = new LightComponent();
        InspectorTree tree = Build(light);

        Assert.True(Find<Vector3>(tree, "Transform/Position").TrySetValue(new Vector3(1, 2, 3)));
        Assert.Equal(new Vector3(1, 2, 3), light.LocalTransform.Position);
        Assert.Equal("Edit Light Position", Stack.UndoDescription);

        // The row writes yaw, pitch and roll (Quaternion.CreateFromYawPitchRoll) and reads them back with GetYawPitchRoll.
        Assert.True(Find<Vector3>(tree, "Transform/Rotation").TrySetValue(new Vector3(0.5f, 0, 0)));
        Assert.Equal(Quaternion.CreateFromYawPitchRoll(0.5f, 0, 0), light.LocalTransform.Orientation);

        Stack.Undo();
        Stack.Undo();
        Assert.Equal(Vector3.Zero, light.LocalTransform.Position);
        Assert.Equal(Quaternion.Identity, light.LocalTransform.Orientation);
    }

    [Fact]
    public void Changing_The_Yaw_Leaves_The_Pitch_And_The_Roll()
    {
        var light = new LightComponent();
        InspectorTree tree = Build(light);
        IInspectorProperty<Vector3> rotation = Find<Vector3>(tree, "Transform/Rotation");
        Vector3 read = rotation.GetValue();

        Assert.True(rotation.TrySetValue(new Vector3(0.5f, read.Y, read.Z)));

        Assert.Equal(0f, rotation.GetValue().Y, 1e-5f);
        Assert.Equal(0f, rotation.GetValue().Z, 1e-5f);
        Assert.Equal(Quaternion.CreateFromYawPitchRoll(0.5f, 0, 0), light.LocalTransform.Orientation);
    }

    [Fact]
    public void Undoing_One_Angle_Puts_Back_A_Rotated_Orientation()
    {
        var light = new LightComponent();
        Quaternion start = Quaternion.CreateFromYawPitchRoll(0.3f, 0.4f, 0.5f);
        light.LocalTransform.Orientation = start;
        InspectorTree tree = Build(light);
        IInspectorProperty<Vector3> rotation = Find<Vector3>(tree, "Transform/Rotation");
        Vector3 read = rotation.GetValue();

        Assert.True(rotation.TrySetValue(new Vector3(1f, read.Y, read.Z)));

        Quaternion expected = Quaternion.CreateFromYawPitchRoll(1f, 0.4f, 0.5f);
        Assert.Equal(1f, MathF.Abs(Quaternion.Dot(expected, light.LocalTransform.Orientation)), 1e-5f);

        Stack.Undo();
        Assert.Equal(start, light.LocalTransform.Orientation);
    }

    [Fact]
    public void An_Unchanged_Transform_Value_Adds_No_Entry_And_A_Play_Session_Refuses_It()
    {
        var light = new LightComponent();
        InspectorTree tree = Build(light);
        IInspectorProperty<Vector3> scale = Find<Vector3>(tree, "Transform/Scale");

        Assert.True(scale.TrySetValue(light.LocalTransform.Scale));
        Assert.False(Stack.CanUndo);

        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(scale.TrySetValue(new Vector3(2)));
        Assert.Equal(Vector3.One, light.LocalTransform.Scale);
    }

    [Fact]
    public void The_Light_Section_Follows_The_Light_Type()
    {
        var light = new LightComponent { Type = LightType.Directional };
        InspectorTree directional = Build(light);
        Find<LightType>(directional, "Light/Type");
        Find<float>(directional, "Light/Intensity");
        Find<Color>(directional, "Light/Advanced/SpecularColor");
        Assert.False(directional.TryFind("Light/Range", out _));
        Assert.False(directional.TryFind("Light/InnerConeAngleDegrees", out _));
        Assert.False(directional.TryFind("Properties", out _));

        light.Type = LightType.Spot;
        InspectorTree spot = Build(light);
        Find<float>(spot, "Light/Range");
        Assert.Equal(89.0, Find<float>(spot, "Light/OuterConeAngleDegrees").Metadata.Maximum);
    }

    [Fact]
    public void Changing_The_Light_Type_Asks_For_A_Rebuild_Also_On_Undo()
    {
        var light = new LightComponent { Type = LightType.Directional };
        int refreshes = 0;
        InspectorTree tree = Build(light, () => refreshes++);

        Assert.True(Find<float>(tree, "Light/Intensity").TrySetValue(3f));
        Assert.Equal(0, refreshes);

        Assert.True(Find<LightType>(tree, "Light/Type").TrySetValue(LightType.Point));
        Assert.Equal(1, refreshes);
        Assert.Equal("Edit Light Type", Stack.UndoDescription);

        Stack.Undo();
        Assert.Equal(LightType.Directional, light.Type);
        Assert.Equal(2, refreshes);
    }

    [Fact]
    public void The_Camera_Section_Keeps_Its_Ranges_And_The_Generic_Section_Does_Not_Repeat_It()
    {
        var camera = new PerspectiveCameraComponent { FarPlane = 1000f };
        InspectorTree tree = Build(camera);

        IInspectorProperty<float> fieldOfView = Find<float>(tree, "Camera/FieldOfView");
        Assert.True(fieldOfView.Metadata.HasRange);
        Assert.Equal(0.001, Find<float>(tree, "Camera/NearPlane").Metadata.Minimum);
        Assert.Equal(0.01, Find<float>(tree, "Camera/FarPlane").Metadata.Minimum);
        Assert.False(tree.TryFind("Properties/FieldOfView", out _));
        Assert.False(tree.TryFind("Properties/NearPlane", out _));
        Assert.False(tree.TryFind("Properties/Position", out _));

        Assert.True(Find<float>(tree, "Camera/NearPlane").TrySetValue(0.5f));
        Assert.Equal(0.5f, camera.NearPlane);
        Assert.Equal("Edit Perspective Camera Near Plane", Stack.UndoDescription);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mesh_Rendering_Rows_Are_Editable_And_Undoable(bool skinned)
    {
        PrimitiveComponent model = skinned ? new SkinnedMeshComponent() : new StaticModelComponent();
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        InspectorTree tree = ComponentEditorRegistry.Create(window, model, historyContext: Context).BuildTree();
        var layer = Find<MeshRenderLayer>(tree, "Properties/Rendering/RenderLayer");
        var priority = Find<int>(tree, "Properties/Rendering/BackgroundPriority");

        Assert.True(layer.TrySetValue(MeshRenderLayer.Background));
        Assert.True(priority.TrySetValue(-4));
        Assert.Equal((MeshRenderLayer.Background, -4), GetSettings());

        Stack.Undo();
        Assert.Equal((MeshRenderLayer.Background, 0), GetSettings());
        Stack.Undo();
        Assert.Equal((MeshRenderLayer.Default, 0), GetSettings());
        Stack.Redo();
        Stack.Redo();
        Assert.Equal((MeshRenderLayer.Background, -4), GetSettings());

        (MeshRenderLayer, int) GetSettings() => model is SkinnedMeshComponent mesh
            ? (mesh.RenderLayer, mesh.BackgroundPriority)
            : (((StaticModelComponent)model).RenderLayer, ((StaticModelComponent)model).BackgroundPriority);
    }

    [Fact]
    public void The_Orientation_Of_An_Animated_Sprite_Is_Editable_And_Undoable()
    {
        var sprite = new AnimatedSpriteComponent();
        var orientation = Find<SpriteOrientationMode>(Build(sprite), "Properties/OrientationMode");

        Assert.True(orientation.TrySetValue(SpriteOrientationMode.FaceCameraUpright));
        Assert.Equal(SpriteOrientationMode.FaceCameraUpright, sprite.OrientationMode);

        Stack.Undo();
        Assert.Equal(SpriteOrientationMode.Planar, sprite.OrientationMode);
        Stack.Redo();
        Assert.Equal(SpriteOrientationMode.FaceCameraUpright, sprite.OrientationMode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Depth_Offset_Of_A_Sprite_Has_A_Minimum_Of_Zero_And_Is_Undoable(bool animated)
    {
        SceneComponent sprite = animated ? new AnimatedSpriteComponent() : new StaticSpriteComponent();
        float Value() => sprite is AnimatedSpriteComponent component ? component.DepthOffset : ((StaticSpriteComponent)sprite).DepthOffset;
        var offset = Find<float>(Build(sprite), "Properties/DepthOffset");

        Assert.Equal(0d, offset.Metadata.Minimum);
        Assert.Equal(0.1d, offset.Metadata.Step);
        Assert.True(offset.TrySetValue(12.5f));
        Assert.Equal(12.5f, Value());

        Stack.Undo();
        Assert.Equal(0f, Value());
        Stack.Redo();
        Assert.Equal(12.5f, Value());
    }

    [Fact]
    public void The_Blending_Of_An_Animated_Sprite_Is_Editable_And_Undoable()
    {
        var sprite = new AnimatedSpriteComponent();
        var document = Build(sprite);

        Assert.True(Find<SpriteBlendMode>(document, "Properties/BlendMode").TrySetValue(SpriteBlendMode.Additive));
        Assert.True(Find<bool>(document, "Properties/Translucent").TrySetValue(true));
        Assert.Equal((SpriteBlendMode.Additive, true), (sprite.BlendMode, sprite.Translucent));

        Stack.Undo();
        Stack.Undo();
        Assert.Equal((SpriteBlendMode.Opaque, false), (sprite.BlendMode, sprite.Translucent));
        Stack.Redo();
        Stack.Redo();
        Assert.Equal((SpriteBlendMode.Additive, true), (sprite.BlendMode, sprite.Translucent));
    }

    [Fact]
    public void The_Orientation_Of_A_Static_Sprite_Does_Not_Offer_Planar_And_Is_Undoable()
    {
        var sprite = new StaticSpriteComponent();
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        var property = Find<SpriteOrientationMode>(Build(sprite), "Properties/OrientationMode");
        var editor = Assert.IsType<StaticSpriteOrientationValueEditor>(
            EditorInspectorOptions.CreateEditorRegistry().Resolve(property)(window));
        editor.Bind(property);
        editor.Refresh(true);

        Assert.DoesNotContain(SpriteOrientationMode.Planar, editor.Combo.ItemsSource);
        Assert.Equal(SpriteOrientationMode.World, editor.Combo.SelectedItem);
        Assert.False(Stack.CanUndo);

        editor.Combo.SelectedItem = SpriteOrientationMode.FaceCamera;
        Assert.Equal(SpriteOrientationMode.FaceCamera, sprite.OrientationMode);

        Stack.Undo();
        Assert.Equal(SpriteOrientationMode.World, sprite.OrientationMode);
        editor.Refresh(true);
        Assert.Equal(SpriteOrientationMode.World, editor.Combo.SelectedItem);
        Assert.False(Stack.CanUndo);
    }
}
