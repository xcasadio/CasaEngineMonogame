using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The debug line renderer on a real device: every batch is drawn, with and without depth test.</summary>
[Collection(GpuDeviceCollection.Name)]
public class Line3dRendererGpuTests
{
    private const int Size = 64;

    [GpuFact]
    public void SixThousandLines_AreAllDrawn()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            // Off the target, then one line across its middle: only the second batch holds it.
            for (int index = 0; index < 5999; index++)
            {
                rig.Lines.AddLine(new Vector3(100.0f, 0.0f, -1.0f), new Vector3(120.0f, 0.0f, -1.0f), Color.White);
            }

            rig.Lines.AddLine(new Vector3(-10.0f, 0.5f, -1.0f), new Vector3(10.0f, 0.5f, -1.0f), Color.Red);
            var stats = new RenderStats();

            rig.Flush(wall: false, stats);

            Assert.Equal(6000, stats.LineCount);
            Assert.Equal(2, stats.DrawCalls);
            Assert.Contains(Color.Red, rig.Read());
        });
    }

    [GpuFact]
    public void AnOverlayLine_ShowsThroughAWall_AndAnOrdinaryOneDoesNot()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.Lines.AddLine(new Vector3(-10.0f, 0.5f, -1.0f), new Vector3(10.0f, 0.5f, -1.0f), Color.Red);
            rig.Lines.AddOverlayLine(new Vector3(-10.0f, -8.5f, -1.0f), new Vector3(10.0f, -8.5f, -1.0f), Color.Lime);

            rig.Flush(wall: true, null);
            Color[] pixels = rig.Read();

            Assert.DoesNotContain(Color.Red, pixels);
            Assert.Contains(Color.Lime, pixels);
        });
    }

    [GpuFact]
    public void AFlush_GivesTheDeviceStateBack_AndAllocatesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var stats = new RenderStats();
            rig.AddLines(6000);
            rig.Flush(wall: false, stats);
            rig.AddLines(6000);
            GraphicsDevice device = rig.Device;
            device.SetRenderTarget(rig.Target);
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            RenderFrame frame = Rig.Frame();

            long before = AllocationWindow.Start();
            rig.Lines.Flush(in frame, stats);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0, allocated);
            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            device.SetRenderTarget(null);
        });
    }

    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            Lines = new Line3dRendererComponent(GpuDeviceHost.Instance.Game);
            Lines.Initialize();
            Target = new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
        }

        public GraphicsDevice Device { get; }

        public Line3dRendererComponent Lines { get; }

        public RenderTarget2D Target { get; }

        public static RenderFrame Frame() => new(
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
            Matrix.CreateOrthographic(20.0f, 20.0f, 0.1f, 10.0f),
            Vector3.Zero,
            new Rectangle(0, 0, Size, Size));

        public void AddLines(int count)
        {
            for (int index = 0; index < count; index++)
            {
                Lines.AddLine(new Vector3(-10.0f, 0.5f, -1.0f), new Vector3(10.0f, 0.5f, -1.0f), Color.Red);
            }
        }

        /// <summary>Clears the target, draws a wall in front of the lines when asked to, then flushes.</summary>
        public void Flush(bool wall, RenderStats stats)
        {
            Device.SetRenderTarget(Target);
            Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1.0f, 0);
            RenderFrame frame = Frame();
            if (wall)
            {
                DrawWall(in frame);
            }

            Lines.Flush(in frame, stats);
        }

        // A square over the whole view, between the eye and the lines: it fills the depth buffer.
        private void DrawWall(in RenderFrame frame)
        {
            using var effect = new BasicEffect(Device) { View = frame.View, Projection = frame.Projection, VertexColorEnabled = true };
            VertexPositionColor[] corners =
            {
                new(new Vector3(-10.0f, -10.0f, -0.5f), Color.Blue),
                new(new Vector3(-10.0f, 10.0f, -0.5f), Color.Blue),
                new(new Vector3(10.0f, -10.0f, -0.5f), Color.Blue),
                new(new Vector3(10.0f, 10.0f, -0.5f), Color.Blue),
            };
            Device.BlendState = BlendState.Opaque;
            Device.DepthStencilState = DepthStencilState.Default;
            Device.RasterizerState = RasterizerState.CullNone;
            effect.CurrentTechnique.Passes[0].Apply();
            Device.DrawUserPrimitives(PrimitiveType.TriangleStrip, corners, 0, 2);
        }

        public Color[] Read()
        {
            Device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            Target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            Target.Dispose();
            // Not Lines.Dispose(): it removes the first line renderer of the game, which may not be this one.
            GpuDeviceHost.Instance.Game.Components.Remove(Lines);
        }
    }
}
