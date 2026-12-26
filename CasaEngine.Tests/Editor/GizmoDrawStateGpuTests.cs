#nullable enable
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The gizmo gives back the graphics states it changes to draw.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoDrawStateGpuTests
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
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.UniformScale)]
    public void AfterDraw_TheThreeStatesAreThoseOfBefore(GizmoMode mode)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            GraphicsDevice device = host.GraphicsDevice;
            Effect CloneEffect(string name) => host.Game.Content.Load<Effect>("Shaders\\" + name).Clone();
            using var target = new RenderTarget2D(device, 800, 600, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            using var gizmo = new Gizmo(
                device,
                CloneEffect("DebugPrimitiveColor"),
                CloneEffect("DebugSolidColor"),
                CloneEffect("DebugSolidColor"),
                CloneEffect("DebugPrimitiveColor"))
            {
                ActiveViewport = new Viewport(0, 0, 800, 600),
                ActiveMode = mode,
                ActiveAxis = GizmoAxis.X,
            };
            gizmo.AddToSelection(new Item());
            var eye = new Vector3(5f, 6f, 7f);
            gizmo.UpdateCameraProperties(
                Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 800f / 600f, 0.1f, 1000f),
                eye);
            gizmo.RefreshPresentation();

            BlendState blend = device.BlendState;
            DepthStencilState depthStencil = device.DepthStencilState;
            RasterizerState rasterizer = device.RasterizerState;
            try
            {
                device.SetRenderTarget(target);
                device.BlendState = BlendState.Additive;
                device.DepthStencilState = DepthStencilState.DepthRead;
                device.RasterizerState = RasterizerState.CullNone;

                gizmo.Draw();

                Assert.Same(BlendState.Additive, device.BlendState);
                Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
                Assert.Same(RasterizerState.CullNone, device.RasterizerState);
            }
            finally
            {
                device.SetRenderTarget(null);
                device.BlendState = blend;
                device.DepthStencilState = depthStencil;
                device.RasterizerState = rasterizer;
            }
        });
}
