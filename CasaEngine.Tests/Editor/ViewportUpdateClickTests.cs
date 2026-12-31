#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.ViewportHandles;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0592: the clicks and Escape through <c>EditorViewportGizmoController.Update</c>, as the view calls it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportUpdateClickTests : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;
    private readonly CameraComponent _camera = new FixedCamera();
    private readonly RenderTargetSurface _surface = Surface(800, 600);

    public ViewportUpdateClickTests() => _rig = new ViewportSelectionRig(_world);

    public void Dispose() => _rig.Dispose();

    // The camera of the rig: at z = 50, looking down -Z.
    private sealed class FixedCamera : CameraComponent
    {
        public FixedCamera() => LocalPosition = new Vector3(0, 0, 50);

        public override EntityComponent Clone() => throw new NotSupportedException();

        public override void SetPositionAndTarget(Vector3 position, Vector3 target) => throw new NotSupportedException();

        protected override void ComputeViewMatrix()
            => _viewMatrix = Matrix.CreateLookAt(new Vector3(0, 0, 50), Vector3.Zero, Vector3.Up);

        protected override void ComputeProjectionMatrix()
            => _projectionMatrix = Matrix.CreatePerspectiveFieldOfView(1f, 800f / 600f, 0.1f, 10000f);
    }

    // A surface of that size without its render target on a device.
    private static RenderTargetSurface Surface(int width, int height)
    {
        var target = (RenderTarget2D)RuntimeHelpers.GetUninitializedObject(typeof(RenderTarget2D));
        GC.SuppressFinalize(target);
        SetInherited(target, "width", width);
        SetInherited(target, "height", height);
        var surface = (RenderTargetSurface)RuntimeHelpers.GetUninitializedObject(typeof(RenderTargetSurface));
        GC.SuppressFinalize(surface);
        ViewportSelectionRig.Set(surface, "_renderTarget", target);
        return surface;
    }

    private static void SetInherited(object target, string name, object value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            if (type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) is { } field)
            {
                field.SetValue(target, value);
                return;
            }
        }

        throw new MissingFieldException(name);
    }

    private Entity Add(string name, float z)
    {
        var entity = ViewportSelectionRig.NewEntity(name, new Vector3(0, 0, z));
        _rig.Add(entity);
        return entity;
    }

    private void Frame(Vector2 pointer, ButtonState left, ViewportNavigationResult? navigation, params Keys[] keys)
        => _rig.Controller.Update(
            new GameTime(),
            default(ViewInputContext) with
            {
                KeyboardState = new KeyboardState(keys),
                MouseState = new MouseState(
                    (int)pointer.X, (int)pointer.Y, 0, left,
                    ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
            },
            receivesInput: true,
            isKeyboardFocused: true,
            _camera,
            _surface,
            _world,
            navigation);

    // In 3D the camera controller says the release was a click.
    private void ClickIn3d(Vector2 pointer)
    {
        Frame(pointer, ButtonState.Pressed, new ViewportNavigationResult());
        Frame(pointer, ButtonState.Released, new ViewportNavigationResult { LeftClickReleased = true });
    }

    [Fact]
    public void In3d_TheReleaseOfAClickSelects_AndThePressDoesNot()
    {
        var near = Add("Near", 10);

        Frame(ViewportSelectionRig.Middle, ButtonState.Pressed, new ViewportNavigationResult());
        Assert.Empty(_rig.Selection);
        Frame(ViewportSelectionRig.Middle, ButtonState.Released, new ViewportNavigationResult { LeftClickReleased = true });

        _rig.AssertSelection(near);
    }

    [Fact]
    public void In2d_ThePressSelects()
    {
        var near = Add("Near", 10);

        Frame(ViewportSelectionRig.Middle, ButtonState.Pressed, null);

        _rig.AssertSelection(near);
    }

    // With a single object left selected by Escape, only the reset of the series keeps the next click from going behind.
    [Fact]
    public void Escape_DropsTheHandle_KeepsTheObject_AndTheNextClickTakesTheNearest()
    {
        var component = new FakeHandleComponent { Asset = new FakeHandleAsset() };
        component.Asset.Points.AddRange([new Vector3(-2, 0, 0)]);
        var curve = new Entity { Name = "Curve", RootComponent = component };
        curve.RootComponent.LocalPosition = new Vector3(0, 0, 10);
        curve.RootComponent.LocalScale = new Vector3(10);
        _rig.Add(curve);
        Add("Behind", 0).RootComponent!.LocalScale = new Vector3(10);
        // On both boxes, away from the gizmo of the selected one.
        var beside = ViewportSelectionRig.Middle + new Vector2(-40, 40);

        var registry = new ViewportHandleProviderRegistry();
        using var registration = registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        var selection = new ViewportHandleSelection(
            () => (Entity?)ViewportSelectionRig.Get(_rig.Panel, "_selectedEntity"),
            _rig.Panel.SetSelectedComponent);
        using var handles = new ViewportHandleController(
            registry,
            new EditorHistoryService(),
            new EditorHistoryContext(EditorHistoryContextKind.World, "escape-handle-test"),
            new PendingSharedAssetEdits(),
            selection,
            (Vector3 point, out Vector2 screen) => { screen = new Vector2(point.X, point.Y); return true; },
            TimeProvider.System);
        ViewportSelectionRig.Set(_rig.Panel, "_handles", handles);
        _rig.Controller.Handles = handles;

        ClickIn3d(beside);
        _rig.AssertSelection(curve);
        handles.Refresh(isAvailable: true);
        var point = new Viewport(0, 0, 800, 600).Project(
            handles.Items[0].Handle.WorldPosition, _camera.ProjectionMatrix, _camera.ViewMatrix, Matrix.Identity);
        ClickIn3d(new Vector2(point.X, point.Y));
        Assert.True(selection.HasHandle);

        Frame(beside, ButtonState.Released, new ViewportNavigationResult(), Keys.Escape);
        Assert.False(selection.HasHandle);
        _rig.AssertSelection(curve);
        Frame(beside, ButtonState.Released, new ViewportNavigationResult());
        Assert.Equal(GizmoAxis.None, _rig.Gizmo.ActiveAxis);
        ClickIn3d(beside);

        _rig.AssertSelection(curve);
        _rig.Controller.Handles = null;
    }
}
