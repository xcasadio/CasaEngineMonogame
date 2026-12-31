#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Under a scaled parent, the eye of the view matrix is not where the camera component is (ADR-0432): the handle is held where
/// that view draws it.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoCameraPositionTests
{
    private const int Width = 800;
    private const int Height = 600;

    private static readonly Vector3 Eye = new(0f, 0f, 20f);

    [GpuFact]
    public void UnderAScaledParent_TheHandleIsHeldWhereTheViewDrawsIt()
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            using var surface = new RenderTargetSurface(host.GraphicsDevice, Width, Height);
            var world = new World { Name = "Level" };
            var target = new Entity { Name = "Target", RootComponent = new TransformComponent() };
            var parent = new TransformComponent { LocalScale = new Vector3(3f) };
            var camera = new PerspectiveCameraComponent
            {
                LocalPosition = Eye, FieldOfView = MathHelper.PiOver4, NearPlane = 0.1f, FarPlane = 1000f,
            };
            var holder = new Entity { Name = "Holder", RootComponent = parent };
            parent.AddChildComponent(camera);
            world.AddEntity(target);
            world.AddEntity(holder);
            world.Update(0f);
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            SetField(game, "_screenSizeWidth", Width);
            SetField(game, "_screenSizeHeight", Height);
            typeof(World).GetField("<Game>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world, game);
            camera.OnScreenResized(Width, Height);
            using var controller = new EditorViewportGizmoController(GizmoParentChildGpuTests.Scene.CreateRuntime(host));
            controller.EnsureInitialized(new RenderView(world, null, null), camera, surface, world);
            controller.SetSelectedTransformable(target.RootComponent, world);

            bool IsHeldAt(Vector3 point)
            {
                var projected = new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, Width, Height)
                    .Project(point, camera.ProjectionMatrix, camera.ViewMatrix, Matrix.Identity);
                var mouse = new MouseState(
                    (int)MathF.Round(projected.X), (int)MathF.Round(projected.Y), 0, ButtonState.Released, ButtonState.Released,
                    ButtonState.Released, ButtonState.Released, ButtonState.Released);
                var input = new ViewInputContext(
                    ViewId.Empty, 0, new KeyboardState(), mouse, new Rectangle(0, 0, Width, Height), mouse.Position, mouse.Position, 0, 0,
                    InputRoutingState.Empty);
                for (var frame = 0; frame < 2; frame++)
                {
                    controller.ReadHover(mouse, receivesInput: true, camera, surface);
                    controller.Update(new GameTime(), input, receivesInput: true, isKeyboardFocused: true, camera, surface, world);
                    controller.Synchronize(camera, surface, world);
                }

                return controller.IsHoveringHandle;
            }

            var view = new GizmoCamera(
                camera.ViewMatrix, camera.ProjectionMatrix, new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, Width, Height));
            var layout = new GizmoLayout();
            controller.Gizmo.Build(layout, in view);
            Assert.True(IsHeldAt(Vector3.UnitX * layout.AxisLength * 0.7f));
            // Where the handle would reach with the eye taken from the place of the component, three times as far.
            Assert.False(IsHeldAt(Vector3.UnitX * layout.AxisLength * 2.1f));
        });

    private static void SetField(CasaEngineGame game, string name, object value)
        => typeof(CasaEngineGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, value);
}
