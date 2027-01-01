using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The preview of the selected camera in a corner of the main world viewport (docs/tasks/editor-camera-gizmo-tasks.md,
/// P4): the size, the display rule, the camera it shows, the routing of the pointer and the preference.
/// </summary>
public class EditorCameraPreviewTests
{
    private sealed class TargetSurface : IRenderSurface
    {
        public int RequestedWidth { get; private set; }

        public int RequestedHeight { get; private set; }

        public int RequestCount { get; private set; }

        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, Math.Max(1, RequestedWidth), Math.Max(1, RequestedHeight));

        public RenderTarget2D RenderTarget => null;

        public void Request(int width, int height)
        {
            RequestedWidth = width;
            RequestedHeight = height;
            RequestCount++;
        }

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }

    /// <summary>The host of the main world viewport: it reports where the image is on the screen.</summary>
    private sealed class MainHost : IViewHost, IViewScreenBoundsHost
    {
        public ViewId ViewId { get; set; }

        public int Width => ScreenBounds.Width;

        public int Height => ScreenBounds.Height;

        public bool IsVisible => ScreenBounds.Width > 0 && ScreenBounds.Height > 0;

        public Rectangle ScreenBounds { get; set; }

        public event Action<IViewHost, int, int> Resized
        {
            add { }
            remove { }
        }

        public event Action<IViewHost> Closed
        {
            add { }
            remove { }
        }

        public void NotifyResized(int newWidth, int newHeight)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class Scene
    {
        public ViewManager ViewManager { get; } = new();

        public World World { get; }

        public RenderView MainView { get; }

        public MainHost MainHost { get; } = new() { ScreenBounds = new Rectangle(100, 50, 1000, 600) };

        public PerspectiveCameraComponent Camera { get; }

        public Entity CameraEntity { get; }

        public Scene()
        {
            World = CreateWorld(1280, 720);
            CameraEntity = new Entity { Name = "Gameplay camera", RootComponent = new PerspectiveCameraComponent() };
            Camera = (PerspectiveCameraComponent)CameraEntity.RootComponent;
            ManualEntityEntry.Enter(CameraEntity, World);
            Camera.OnScreenResized(1280, 720);

            var editorCamera = new PerspectiveCameraComponent();
            ViewId id = ViewManager.CreateView(new ViewDefinition
            {
                World = World,
                Camera = editorCamera,
                Surface = new TargetSurface(),
                Name = "World Viewport",
            });
            Assert.True(ViewManager.TryGetView(id, out RenderView mainView));
            MainView = mainView;
            MainHost.ViewId = id;
            MainView.Host = MainHost;
            ViewManager.HookViewHost(MainView);
        }

        public EditorCameraPreviewView CreatePreview(TargetSurface surface = null)
        {
            surface ??= new TargetSurface();
            return new EditorCameraPreviewView(ViewManager, surface, surface.Request, World, Camera, () => MainHost.IsVisible);
        }
    }

    // A world over a game built without its constructor: the screen size comes from two fields, so that a camera can join
    // the world with no graphics device.
    private static World CreateWorld(int width, int height)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, width);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, height);
        var world = new World { Name = "EditorCameraPreviewTests" };
        typeof(World).GetProperty(nameof(World.Game), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(world, game);
        return world;
    }

    // ---- The size ----

    [Theory]
    [InlineData(1280, 4.0f / 3.0f, 320, 240)]
    [InlineData(400, 4.0f / 3.0f, 160, 120)]
    [InlineData(2400, 4.0f / 3.0f, 480, 360)]
    [InlineData(1280, 16.0f / 9.0f, 320, 180)]
    [InlineData(1280, 1.0f, 320, 320)]
    public void TryComputeSize_IsAQuarterOfTheViewBoundedTo160And480_AtTheAspectOfTheCamera(
        int viewWidth, float aspect, int expectedWidth, int expectedHeight)
    {
        Assert.True(EditorCameraPreviewRules.TryComputeSize(viewWidth, aspect, out int width, out int height));

        Assert.Equal(expectedWidth, width);
        Assert.Equal(expectedHeight, height);
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-1.0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void TryComputeSize_HasNoPreview_WhenTheAspectIsNotDefined(float aspect)
    {
        Assert.False(EditorCameraPreviewRules.TryComputeSize(1280, aspect, out int width, out int height));
        Assert.Equal(0, width);
        Assert.Equal(0, height);
    }

    [Fact]
    public void TryGetAspect_IsDefinedOnlyForAViewportWithAWidthAndAHeight()
    {
        Assert.True(EditorCameraPreviewRules.TryGetAspect(new Viewport(0, 0, 1280, 720), out float aspect));
        Assert.Equal(1280.0f / 720.0f, aspect);

        Assert.False(EditorCameraPreviewRules.TryGetAspect(new Viewport(0, 0, 0, 720), out _));
        Assert.False(EditorCameraPreviewRules.TryGetAspect(new Viewport(0, 0, 1280, 0), out _));
        Assert.False(EditorCameraPreviewRules.TryGetAspect(default, out _));
    }

    [Fact]
    public void TheSizeOfACameraWithoutViewport_HasNoPreview()
    {
        var camera = new PerspectiveCameraComponent();

        Assert.False(EditorCameraPreviewRules.TryGetAspect(camera.Viewport, out float aspect));
        Assert.False(EditorCameraPreviewRules.TryComputeSize(1280, aspect, out _, out _));
    }

    // ---- The display rule ----

    [Theory]
    [InlineData(true, false, true, true, true)]
    [InlineData(false, false, true, true, false)]
    [InlineData(true, true, true, true, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(true, false, true, false, false)]
    public void ShouldShowPreview_NeedsTheMainView_TheEditMode_ACamera_AndTheButton(
        bool showGizmoToolbar, bool isPlayModeActive, bool hasCamera, bool buttonActive, bool expected)
    {
        Assert.Equal(expected, EditorCameraPreviewRules.ShouldShowPreview(showGizmoToolbar, isPlayModeActive, hasCamera, buttonActive));
    }

    // ---- The camera it shows ----

    [Fact]
    public void FindSelectedPerspectiveCamera_TakesTheCameraOfTheSelectedEntity_OrTheSelectedCameraComponent()
    {
        var scene = new Scene();

        Assert.Same(scene.Camera, EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, null, scene.World));
        Assert.Same(scene.Camera, EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, scene.Camera, scene.World));
        Assert.Same(scene.Camera, EditorCameraPreviewRules.FindSelectedPerspectiveCamera(null, scene.Camera, scene.World));
    }

    [Fact]
    public void ASelectedPictureFollow_DesignatesTheCameraItShiftsThePictureOf()
    {
        var scene = new Scene();
        var follow = new PictureFollowCameraComponent();
        scene.CameraEntity.AddComponent(follow);

        Assert.Same(scene.Camera, EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, follow, scene.World));
        Assert.True(Assert.Single(new EditorCameraOverlayCollector().CollectFrom(scene.CameraEntity, scene.CameraEntity, follow)).IsSelected);
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(null, new PictureFollowCameraComponent(), scene.World));
    }

    [Fact]
    public void FindSelectedPerspectiveCamera_FindsACameraOnAChildComponentOrAnEntityComponent()
    {
        World world = CreateWorld(800, 600);

        var onChild = new Entity { Name = "child", RootComponent = new PlainSceneComponent() };
        var childCamera = new PerspectiveCameraComponent();
        onChild.RootComponent.AddChildComponent(childCamera);
        ManualEntityEntry.Enter(onChild, world);

        var onEntity = new Entity { Name = "entity", RootComponent = new PlainSceneComponent() };
        var entityCamera = new PerspectiveCameraComponent();
        onEntity.AddComponent(entityCamera);
        ManualEntityEntry.Enter(onEntity, world);

        Assert.Same(childCamera, EditorCameraPreviewRules.FindSelectedPerspectiveCamera(onChild, null, world));
        Assert.Same(entityCamera, EditorCameraPreviewRules.FindSelectedPerspectiveCamera(onEntity, null, world));
    }

    [Fact]
    public void FindSelectedPerspectiveCamera_HasNoCamera_ForAnythingElse()
    {
        var scene = new Scene();
        var plain = new Entity { Name = "plain", RootComponent = new PlainSceneComponent() };
        ManualEntityEntry.Enter(plain, scene.World);
        var camera2d = new Entity { Name = "2d", RootComponent = new Camera2dComponent() };
        ManualEntityEntry.Enter(camera2d, scene.World);

        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(null, null, scene.World));
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(plain, null, scene.World));
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(camera2d, null, scene.World));
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(camera2d, camera2d.RootComponent, scene.World));
        // A selected component that is not a camera selects no camera, even on the entity of one.
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, plain.RootComponent, scene.World));
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, null, null));
    }

    [Fact]
    public void FindSelectedPerspectiveCamera_HasNoCamera_ForAnotherWorld_ARemovedEntity_OrACameraNeverInAWorld()
    {
        var scene = new Scene();
        World other = CreateWorld(1280, 720);

        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, null, other));

        var neverInAWorld = new Entity { Name = "alone", RootComponent = new PerspectiveCameraComponent() };
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(neverInAWorld, null, scene.World));

        scene.CameraEntity.Destroy();
        Assert.Null(EditorCameraPreviewRules.FindSelectedPerspectiveCamera(scene.CameraEntity, null, scene.World));
    }

    // ---- The routing of the pointer ----

    [Fact]
    public void TheMainView_KeepsThePointer_WhateverThePreviewIsDoing()
    {
        var scene = new Scene();
        using EditorCameraPreviewView preview = scene.CreatePreview();
        preview.Show(scene.World, scene.Camera);
        Assert.True(preview.IsActive);

        // (1, 1) is outside every view; a point of the corner of the preview is inside the main view.
        Point corner = new(scene.MainHost.ScreenBounds.Right - 20, scene.MainHost.ScreenBounds.Bottom - 20);
        Point inside = new(scene.MainHost.ScreenBounds.X + 10, scene.MainHost.ScreenBounds.Y + 10);

        (RenderView view, Vector2 local) = scene.ViewManager.ScreenToView(new Point(1, 1));
        Assert.Null(view);
        Assert.Equal(default, local);

        (view, local) = scene.ViewManager.ScreenToView(corner);
        Assert.Same(scene.MainView, view);
        Assert.Equal(new Vector2(corner.X - 100, corner.Y - 50), local);

        (view, _) = scene.ViewManager.ScreenToView(inside);
        Assert.Same(scene.MainView, view);

        preview.Hide();
        (view, _) = scene.ViewManager.ScreenToView(corner);
        Assert.Same(scene.MainView, view);
        Assert.NotSame(preview.View, view);
    }

    [Fact]
    public void ThePreviewHost_IsNeverAPointerTarget()
    {
        var scene = new Scene();
        using EditorCameraPreviewView preview = scene.CreatePreview();

        Assert.Equal(Rectangle.Empty, preview.Host.ScreenBounds);
        Assert.Equal(Rectangle.Empty, ((IViewScreenBoundsHost)preview.View.Host).ScreenBounds);
        Assert.Same(preview.Host, preview.View.Host);
    }

    [Fact]
    public void ThePreviewView_FollowsTheVisibilityOfTheMainView()
    {
        var scene = new Scene();
        using EditorCameraPreviewView preview = scene.CreatePreview();
        preview.Show(scene.World, scene.Camera);

        scene.ViewManager.SynchronizeHostStates();
        Assert.True(preview.View.IsVisible);

        scene.MainHost.ScreenBounds = Rectangle.Empty;
        scene.ViewManager.SynchronizeHostStates();

        Assert.False(preview.View.IsVisible);
        Assert.False(scene.MainView.IsVisible);
        // The preview did not take over the active view of a hidden main view.
        Assert.NotSame(preview.View, scene.ViewManager.ActiveView);
    }

    // ---- The view ----

    [Fact]
    public void ThePreviewView_IsRegisteredOnce_RendersTheWorldWithTheDefaultPipeline_AndStartsDisabled()
    {
        var scene = new Scene();
        using EditorCameraPreviewView preview = scene.CreatePreview();

        Assert.Equal(2, scene.ViewManager.Views.Count);
        Assert.Same(scene.MainView, scene.ViewManager.ActiveView);
        Assert.Same(scene.World, preview.View.World);
        Assert.Same(scene.Camera, preview.View.Camera);
        Assert.Null(preview.View.Pipeline);
        Assert.False(preview.IsActive);
    }

    [Fact]
    public void Show_And_Hide_SwitchTheViewOnAndOff_AndFollowTheCamera()
    {
        var scene = new Scene();
        using EditorCameraPreviewView preview = scene.CreatePreview();
        var other = new PerspectiveCameraComponent();

        preview.Show(scene.World, scene.Camera);
        Assert.True(preview.IsActive);
        Assert.True(preview.View.Enabled);

        preview.Show(scene.World, other);
        Assert.Same(other, preview.View.Camera);

        preview.Hide();
        Assert.False(preview.IsActive);
        Assert.False(preview.View.Enabled);

        preview.Show(scene.World, scene.Camera);
        Assert.True(preview.IsActive);
        Assert.Same(scene.Camera, preview.View.Camera);
    }

    [Fact]
    public void TheCamera_KeepsItsViewport_AfterTheCreationAndTheRemovalOfTheView()
    {
        var scene = new Scene();
        scene.Camera.FieldOfView = 0.9f;
        scene.Camera.LocalPosition = new Vector3(1.0f, 2.0f, 3.0f);
        Viewport viewport = scene.Camera.Viewport;
        Matrix projection = scene.Camera.ProjectionMatrix;
        Matrix view = scene.Camera.ViewMatrix;
        Assert.Equal(1280, viewport.Width);
        Assert.Equal(720, viewport.Height);

        var surface = new TargetSurface();
        EditorCameraPreviewView preview = scene.CreatePreview(surface);
        preview.Show(scene.World, scene.Camera);
        Assert.True(preview.Resize(320, 180));
        Assert.True(preview.Resize(480, 270));
        scene.ViewManager.SynchronizeHostStates();
        preview.Hide();
        preview.Dispose();

        Assert.Equal(viewport.Width, scene.Camera.Viewport.Width);
        Assert.Equal(viewport.Height, scene.Camera.Viewport.Height);
        Assert.Equal(viewport.MinDepth, scene.Camera.Viewport.MinDepth);
        Assert.Equal(viewport.MaxDepth, scene.Camera.Viewport.MaxDepth);
        Assert.Equal(0.9f, scene.Camera.FieldOfView);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), scene.Camera.LocalPosition);
        Assert.Equal(projection, scene.Camera.ProjectionMatrix);
        Assert.Equal(view, scene.Camera.ViewMatrix);
    }

    [Fact]
    public void Resize_AsksTheSurfaceOnlyWhenTheSizeChanges_AndNeverTouchesTheCameraViewport()
    {
        var scene = new Scene();
        var surface = new TargetSurface();
        using EditorCameraPreviewView preview = scene.CreatePreview(surface);

        Assert.True(preview.Resize(320, 180));
        Assert.Equal(1, surface.RequestCount);
        Assert.Equal(320, surface.RequestedWidth);
        Assert.Equal(180, surface.RequestedHeight);
        Assert.Equal(320, preview.Width);
        Assert.Equal(180, preview.Height);

        Assert.False(preview.Resize(320, 180));
        Assert.Equal(1, surface.RequestCount);

        Assert.True(preview.Resize(480, 270));
        Assert.Equal(2, surface.RequestCount);
        Assert.Equal(1280, scene.Camera.Viewport.Width);
        Assert.Equal(720, scene.Camera.Viewport.Height);
    }

    [Fact]
    public void Dispose_RemovesTheView_AndLeavesTheMainViewActive()
    {
        var scene = new Scene();
        EditorCameraPreviewView preview = scene.CreatePreview();
        RenderView previewView = preview.View;
        preview.Show(scene.World, scene.Camera);

        preview.Dispose();
        preview.Dispose();

        Assert.Single(scene.ViewManager.Views);
        Assert.Same(scene.MainView, scene.ViewManager.Views[0]);
        Assert.Same(scene.MainView, scene.ViewManager.ActiveView);
        Assert.False(scene.ViewManager.TryGetView(previewView.Id, out _));
        Assert.Null(preview.View);
        Assert.False(preview.IsActive);
    }

    // ---- The preference ----

    [Fact]
    public void ThePreference_IsOnByDefault()
    {
        Assert.True(EditorPreferences.Default.Viewport.ShowCameraPreview);
        Assert.True(EditorPreferencesSerializer.TryRead(string.Empty, null, out var read));
        Assert.True(read.Viewport.ShowCameraPreview);
    }

    [Fact]
    public void ThePreference_IsWrittenAndRead()
    {
        var off = new EditorPreferences { Viewport = new ViewportPreferences { ShowCameraPreview = false } };

        string json = EditorPreferencesSerializer.Write(off);

        Assert.Contains("\"show_camera_preview\": false", json);
        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.False(read.Viewport.ShowCameraPreview);
        Assert.Equal(off, read);
    }

    [Fact]
    public void ThePreference_KeepsItsDefault_WhenTheKeyIsMissing_AndWarnsWhenItIsMistyped()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_grid\": false } }", warnings.Add, out var missing));
        Assert.True(missing.Viewport.ShowCameraPreview);
        Assert.False(missing.Viewport.ShowGrid);
        Assert.Empty(warnings);

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_camera_preview\": \"no\" } }", warnings.Add, out var mistyped));
        Assert.True(mistyped.Viewport.ShowCameraPreview);
        Assert.Single(warnings);
    }

    [Fact]
    public void ThePreference_SurvivesTheClamp_AndDoesNotTouchTheOtherViewportSettings()
    {
        var off = new EditorPreferences { Viewport = new ViewportPreferences { ShowCameraPreview = false } };

        EditorPreferences clamped = off.Clamp();

        Assert.False(clamped.Viewport.ShowCameraPreview);
        Assert.True(clamped.Viewport.ShowGrid);
        Assert.True(clamped.Viewport.ShowHiddenEntities);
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
