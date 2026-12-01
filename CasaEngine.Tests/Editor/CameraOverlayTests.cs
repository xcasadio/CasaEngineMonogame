using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The icon of the cameras of the world in the editor viewport (ai-agent/tasks/editor-camera-gizmo-tasks.md, P1).</summary>
public class CameraOverlayTests
{
    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

    [Fact]
    public void CameraOverlayCollector_KeepsThePerspectiveAndThe2dCameras()
    {
        var world = new World();
        var perspective = new PerspectiveCameraComponent();
        var camera2d = new Camera2dComponent();
        world.Entities.Add(CreateCameraEntity("perspective", perspective));
        world.Entities.Add(CreateCameraEntity("2d", camera2d));
        world.Entities.Add(new Entity { Name = "plain", RootComponent = new PlainSceneComponent() });

        var items = new EditorCameraOverlayCollector().Collect(world, null, null);

        Assert.Equal(2, items.Count);
        Assert.Contains(items, item => ReferenceEquals(item.Camera, perspective));
        Assert.Contains(items, item => ReferenceEquals(item.Camera, camera2d));
    }

    [Fact]
    public void CameraOverlayCollector_ReportsTheWorldPositionOfTheCamera()
    {
        var world = new World();
        var camera = new PerspectiveCameraComponent();
        camera.LocalPosition = new Vector3(1.0f, 2.0f, 3.0f);
        world.Entities.Add(CreateCameraEntity("camera", camera));

        var items = new EditorCameraOverlayCollector().Collect(world, null, null);

        Assert.Single(items);
        Assert.Equal(camera.WorldMatrixNoScale.Translation, items[0].Position);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), items[0].Position);
    }

    [Fact]
    public void CameraOverlayCollector_SkipsAnEntityToBeRemovedDisabledOrHidden()
    {
        var world = new World();
        var removed = new PerspectiveCameraComponent();
        var disabled = new PerspectiveCameraComponent();
        var hidden = new PerspectiveCameraComponent();
        var kept = new PerspectiveCameraComponent();

        Entity removedEntity = CreateCameraEntity("removed", removed);
        removedEntity.Destroy();
        Entity disabledEntity = CreateCameraEntity("disabled", disabled);
        disabledEntity.IsEnabled = false;
        Entity hiddenEntity = CreateCameraEntity("hidden", hidden);
        hiddenEntity.IsVisible = false;

        world.Entities.Add(removedEntity);
        world.Entities.Add(disabledEntity);
        world.Entities.Add(hiddenEntity);
        world.Entities.Add(CreateCameraEntity("kept", kept));

        var items = new EditorCameraOverlayCollector().Collect(world, null, null);

        Assert.Single(items);
        Assert.Same(kept, items[0].Camera);
    }

    [Fact]
    public void CameraOverlayCollector_FindsCamerasInChildEntitiesChildComponentsAndEntityComponents()
    {
        var world = new World();
        var root = new Entity { Name = "root", RootComponent = new PlainSceneComponent() };

        var onChildComponent = new PerspectiveCameraComponent();
        root.RootComponent.AddChildComponent(onChildComponent);

        var onEntityComponents = new PerspectiveCameraComponent();
        root.AddComponent(onEntityComponents);

        var onChildEntity = new Camera2dComponent();
        root.AddChild(CreateCameraEntity("child", onChildEntity));

        var onHiddenChildEntity = new PerspectiveCameraComponent();
        Entity hiddenChild = CreateCameraEntity("hidden child", onHiddenChildEntity);
        hiddenChild.IsVisible = false;
        root.AddChild(hiddenChild);

        world.Entities.Add(root);

        var items = new EditorCameraOverlayCollector().Collect(world, null, null);

        Assert.Equal(3, items.Count);
        Assert.Contains(items, item => ReferenceEquals(item.Camera, onChildComponent));
        Assert.Contains(items, item => ReferenceEquals(item.Camera, onEntityComponents));
        Assert.Contains(items, item => ReferenceEquals(item.Camera, onChildEntity));
        Assert.DoesNotContain(items, item => ReferenceEquals(item.Camera, onHiddenChildEntity));
    }

    [Fact]
    public void CameraOverlayCollector_ReusesItsListAndEmptiesItForAnotherWorld()
    {
        var world = new World();
        world.Entities.Add(CreateCameraEntity("a", new PerspectiveCameraComponent()));
        world.Entities.Add(CreateCameraEntity("b", new PerspectiveCameraComponent()));

        var collector = new EditorCameraOverlayCollector();
        var first = collector.Collect(world, null, null);
        var second = collector.Collect(world, null, null);

        Assert.Same(first, second);
        Assert.Equal(2, second.Count);

        var empty = collector.Collect(new World(), null, null);
        Assert.Same(first, empty);
        Assert.Empty(empty);

        Assert.Empty(collector.Collect(null, null, null));
    }

    [Fact]
    public void CameraOverlayCollector_MarksTheSelectedEntityOrTheSelectedCameraComponent()
    {
        var world = new World();
        var first = new PerspectiveCameraComponent();
        var second = new PerspectiveCameraComponent();
        Entity firstEntity = CreateCameraEntity("first", first);
        Entity secondEntity = CreateCameraEntity("second", second);
        world.Entities.Add(firstEntity);
        world.Entities.Add(secondEntity);

        var collector = new EditorCameraOverlayCollector();

        var entitySelection = collector.Collect(world, firstEntity, null);
        Assert.True(GetItem(entitySelection, first).IsSelected);
        Assert.False(GetItem(entitySelection, second).IsSelected);

        var componentSelection = collector.Collect(world, firstEntity, second);
        Assert.False(GetItem(componentSelection, first).IsSelected);
        Assert.True(GetItem(componentSelection, second).IsSelected);

        var noSelection = collector.Collect(world, null, null);
        Assert.All(noSelection, item => Assert.False(item.IsSelected));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void TheCameraIcons_AreDrawnOnlyInAViewWithOverlaysOutsidePlay(bool showEditorOverlays, bool isPlayModeActive, bool expected)
    {
        Assert.Equal(expected, EditorCameraOverlayRules.ShouldDrawCameraIcons(showEditorOverlays, isPlayModeActive));
    }

    [Fact]
    public void CameraIcon_IsLoadedByEditorIconsAndReferencedByTheContentPipeline()
    {
        string editorIcons = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine.Editor", "EditorIcons.cs"));
        string content = File.ReadAllText(Path.Combine(RepoRoot, "CasaEngine.Editor", "Content", "Content.mgcb"));

        Assert.Contains("Texture2D Camera", editorIcons, StringComparison.Ordinal);
        Assert.Contains("Try(content, Prefix + \"camera\")", editorIcons, StringComparison.Ordinal);
        Assert.Equal("icons/png-white/camera", EditorCameraBillboardOverlayRenderer.IconName);
        Assert.Contains("/build:" + EditorCameraBillboardOverlayRenderer.IconName + ".png", content, StringComparison.Ordinal);
        Assert.Equal(EditorLightBillboardOverlayRenderer.IconSizePixels, EditorCameraBillboardOverlayRenderer.IconSizePixels);
    }

    private static Entity CreateCameraEntity(string name, CameraComponent camera)
    {
        return new Entity { Name = name, RootComponent = camera };
    }

    private static EditorCameraOverlayItem GetItem(IReadOnlyList<EditorCameraOverlayItem> items, CameraComponent camera)
    {
        for (int index = 0; index < items.Count; index++)
        {
            if (ReferenceEquals(items[index].Camera, camera))
            {
                return items[index];
            }
        }

        throw new InvalidOperationException("The expected camera overlay item was not collected.");
    }

    private sealed class PlainSceneComponent : SceneComponent
    {
        public PlainSceneComponent()
        {
        }

        private PlainSceneComponent(PlainSceneComponent other) : base(other)
        {
        }

        public override PlainSceneComponent Clone() => new(this);
    }
}
