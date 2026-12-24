#nullable enable
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A drag whose pointer goes past the horizon of its plane: the ray hits nothing, and the target stays where it is.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoMissedRayGpuTests
{
    private sealed class Item : ITransformable
    {
        public Vector3 Position { get; set; }

        public Vector3 Scale { get; set; } = Vector3.One;

        public Quaternion Orientation { get; set; } = Quaternion.Identity;

        public Vector3 Forward => Vector3.Forward;

        public Vector3 Up => Vector3.Up;

        public BoundingBox BoundingBox => new(Position - Vector3.One, Position + Vector3.One);
    }

    [GpuTheory]
    [InlineData(GizmoAxis.X)]
    [InlineData(GizmoAxis.Y)]
    [InlineData(GizmoAxis.Z)]
    [InlineData(GizmoAxis.XY)]
    [InlineData(GizmoAxis.YZ)]
    [InlineData(GizmoAxis.ZX)]
    public void ARayThatMissesThePlane_MovesNothing(GizmoAxis axis)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            Effect CloneEffect(string name) => host.Game.Content.Load<Effect>("Shaders\\" + name).Clone();
            using var gizmo = new Gizmo(
                host.GraphicsDevice,
                CloneEffect("DebugPrimitiveColor"),
                CloneEffect("DebugSolidColor"),
                CloneEffect("DebugSolidColor"),
                CloneEffect("DebugPrimitiveColor"))
            {
                ActiveViewport = new Viewport(0, 0, 800, 600),
                ActiveMode = GizmoMode.Translate,
            };
            gizmo.TranslateEvent += (transformable, e) => transformable.Position += (Vector3)e.Value;

            var item = new Item();
            gizmo.AddToSelection(item);
            var eye = new Vector3(5f, 6f, 7f);
            Look(gizmo, eye, Vector3.Zero);
            gizmo.RefreshPresentation();
            Update(gizmo, new Point(400, 300), ButtonState.Released);
            gizmo.ActiveAxis = axis;
            gizmo.StartDrag(new Vector2(400f, 300f));
            Update(gizmo, new Point(400, 300), ButtonState.Pressed);
            Update(gizmo, new Point(440, 270), ButtonState.Pressed);
            Vector3 reached = item.Position;
            Assert.NotEqual(Vector3.Zero, reached);

            // Turned away from the three planes: no ray of the view meets them.
            Look(gizmo, eye, eye * 2f);
            for (int frame = 0; frame < 5; frame++)
            {
                Update(gizmo, new Point(440, 270), ButtonState.Pressed);
            }

            Assert.Equal(reached, item.Position);
        });

    private static void Look(Gizmo gizmo, Vector3 eye, Vector3 target)
        => gizmo.UpdateCameraProperties(
            Matrix.CreateLookAt(eye, target, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4 / 2f, 800f / 600f, 0.1f, 1000f),
            eye);

    private static void Update(Gizmo gizmo, Point pointer, ButtonState left)
        => gizmo.Update(
            new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0)),
            new KeyboardState(),
            new MouseState(pointer.X, pointer.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));
}
