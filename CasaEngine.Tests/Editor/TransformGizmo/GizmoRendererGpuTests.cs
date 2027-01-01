#nullable enable
using System.Linq;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>The handles of the gizmo and the brackets of the selection, on a graphics device.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoRendererGpuTests
{
    private const int Width = 800;
    private const int Height = 600;

    private static readonly Color Background = new(59, 58, 62);
    private static readonly Rectangle Area = new(0, 0, Width, Height);

    private readonly ITestOutputHelper _output;

    public GizmoRendererGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static RenderFrame Frame(Vector3 toEye, bool linear = false)
    {
        Vector3 eye = Vector3.Normalize(toEye) * 10f;
        var frame = new RenderFrame(
            Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, Width / (float)Height, 0.1f, 1000f),
            eye,
            Area);
        return linear ? frame with { Environment = new ResolvedEnvironmentSettings() with { LinearColorActive = true } } : frame;
    }

    private static GizmoLayout Layout(in RenderFrame frame, GizmoMode mode = GizmoMode.Translate)
    {
        var layout = new GizmoLayout();
        layout.Build(new GizmoCamera(frame.View, frame.Projection, new Viewport(Area)), Vector3.Zero, Quaternion.Identity, mode, false);
        return layout;
    }

    private static Vector2 Pixel(in RenderFrame frame, Vector3 world)
    {
        Assert.True(new GizmoCamera(frame.View, frame.Projection, new Viewport(Area)).TryProject(world, out Vector2 pixel));
        return pixel;
    }

    private sealed class Canvas : IDisposable
    {
        private readonly RenderTarget2D _target;

        public Canvas(SurfaceFormat format = SurfaceFormat.Color)
        {
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            _target = new RenderTarget2D(Device, Width, Height, false, format, DepthFormat.Depth24Stencil8);
            Renderer = new GizmoRenderer(GpuDeviceHost.Instance.Game.Content);
            Brackets = new SelectionBracketRenderer(GpuDeviceHost.Instance.Game.Content);
        }

        public GraphicsDevice Device { get; }

        public GizmoRenderer Renderer { get; }

        public SelectionBracketRenderer Brackets { get; }

        public Color[] Draw(
            in RenderFrame frame,
            GizmoLayout layout,
            GizmoHandle hovered = GizmoHandle.None,
            GizmoHandle held = GizmoHandle.None)
        {
            Device.SetRenderTarget(_target);
            Device.Clear(Background);
            Renderer.Draw(Device, in frame, layout, hovered, held);
            Device.SetRenderTarget(null);
            var pixels = new Color[Width * Height];
            _target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            Renderer.Dispose();
            Brackets.Dispose();
            _target.Dispose();
        }
    }

    private static Color At(Color[] pixels, Vector2 pixel) => pixels[(int)pixel.Y * Width + (int)pixel.X];

    private static void AssertColor(Color expected, Color actual, int tolerance = 3)
        => Assert.True(
            Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance && Math.Abs(expected.B - actual.B) <= tolerance,
            $"Expected {expected}, got {actual}.");

    private static Color Over(Color color, float opacity) => Color.Lerp(Background, color, opacity);

    private static void OnTheGpu(Action action) => GpuDeviceHost.Instance.Invoke(action);

    [GpuFact]
    public void AfterTheDraws_TheStatesAreThoseOfBefore() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(new Vector3(3f, 4f, 5f));
        GraphicsDevice device = canvas.Device;
        BlendState blend = device.BlendState;
        DepthStencilState depthStencil = device.DepthStencilState;
        RasterizerState rasterizer = device.RasterizerState;
        try
        {
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;

            canvas.Renderer.Draw(device, in frame, Layout(frame), GizmoHandle.None, GizmoHandle.None);
            canvas.Brackets.Draw(device, in frame, new[] { new BoundingBox(-Vector3.One, Vector3.One) });

            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
        }
        finally
        {
            device.BlendState = blend;
            device.DepthStencilState = depthStencil;
            device.RasterizerState = rasterizer;
        }
    });

    [GpuFact]
    public void AThickLine_HasItsColourInTheMiddleAndASmoothEdge() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(Vector3.UnitZ);
        GizmoLayout layout = Layout(frame);
        Vector2 onX = Pixel(frame, Vector3.UnitX * (layout.AxisLength * 0.5f));

        Color[] pixels = canvas.Draw(frame, layout);

        var across = new List<Color>();
        for (int y = -5; y <= 5; y++)
        {
            across.Add(At(pixels, onX + new Vector2(0f, y)));
        }

        Assert.Contains(across, color => Math.Abs(color.R - GizmoRenderer.XColor.R) <= 3 && Math.Abs(color.G - GizmoRenderer.XColor.G) <= 3);
        Assert.Contains(across, color => color.R > Background.R + 20 && color.R < GizmoRenderer.XColor.R - 20);
        Assert.Equal(Background, across[0]);
    });

    [GpuFact]
    public void TheHoveredHandle_IsMarkedWholeAndNoOther() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(Vector3.UnitZ);
        GizmoLayout layout = Layout(frame);
        float length = layout.AxisLength;

        Color[] pixels = canvas.Draw(frame, layout, hovered: GizmoHandle.X);

        AssertColor(GizmoRenderer.HighlightColor, At(pixels, Pixel(frame, Vector3.UnitX * (length * 0.5f))));
        AssertColor(GizmoRenderer.HighlightColor, At(pixels, Pixel(frame, Vector3.UnitX * (length * 0.86f))));
        AssertColor(GizmoRenderer.YColor, At(pixels, Pixel(frame, Vector3.UnitY * (length * 0.5f))));
        AssertColor(GizmoRenderer.YColor, At(pixels, Pixel(frame, Vector3.UnitY * (length * 0.86f))));
    });

    [GpuFact]
    public void DuringAGesture_TheOtherHandlesAreDimmed() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(Vector3.UnitZ);
        GizmoLayout layout = Layout(frame);
        float half = layout.AxisLength * 0.5f;

        Color[] pixels = canvas.Draw(frame, layout, held: GizmoHandle.X);

        AssertColor(GizmoRenderer.HighlightColor, At(pixels, Pixel(frame, Vector3.UnitX * half)));
        AssertColor(Over(GizmoRenderer.YColor, GizmoRenderer.DimmedOpacity), At(pixels, Pixel(frame, Vector3.UnitY * half)), 4);
    });

    [GpuFact]
    public void AnAxisThatPointsToTheCamera_IsDrawnFaded() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(Vector3.UnitZ);

        canvas.Draw(frame, Layout(frame));

        byte faded = (byte)MathF.Round(255f * 0.35f);
        VertexPositionColor[] vertices = canvas.Renderer.Vertices.ToArray();
        Assert.Contains(vertices, vertex => vertex.Color.B == GizmoRenderer.ZColor.B && vertex.Color.R == GizmoRenderer.ZColor.R && vertex.Color.A == faded);
    });

    [GpuFact]
    public void TheBackOfARing_IsFainterThanItsFront() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(new Vector3(0f, 1f, 1f));
        GizmoLayout layout = Layout(frame, GizmoMode.Rotate);
        // A point of the ring of Y in front and one behind, away from the rings of X and Z.
        float length = layout.AxisLength;
        (float sin, float cos) = MathF.SinCos(MathHelper.PiOver4);
        Vector2 front = Pixel(frame, new Vector3(sin, 0f, cos) * length);
        Vector2 back = Pixel(frame, new Vector3(sin, 0f, -cos) * length);

        Color[] pixels = canvas.Draw(frame, layout);

        AssertColor(GizmoRenderer.YColor, At(pixels, front), 12);
        AssertColor(Over(GizmoRenderer.YColor, 0.3f), At(pixels, back), 16);
    });

    [GpuFact]
    public void TheShapes_AreDrawnFromTheFarthestToTheCentre() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(new Vector3(3f, 4f, 5f));
        GizmoLayout layout = Layout(frame);

        canvas.Draw(frame, layout);

        int[] order = canvas.Renderer.DrawOrder.ToArray();
        Assert.Equal(layout.Shapes.Length, order.Length);
        for (int index = 1; index < order.Length; index++)
        {
            Assert.True(layout.Shapes[order[index - 1]].Depth >= layout.Shapes[order[index]].Depth);
        }

        Assert.Equal(GizmoHandle.Center, layout.Shapes[order[^1]].Handle);
    });

    [GpuFact]
    public void ALargeSelection_IsBracketedWithPlainLines() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(new Vector3(3f, 4f, 5f));
        var boxes = new BoundingBox[1000];
        Array.Fill(boxes, new BoundingBox(-Vector3.One, Vector3.One));

        canvas.Brackets.Draw(canvas.Device, in frame, boxes);

        // Twenty-four segments of two vertices for a box: nothing is projected or widened on the processor.
        Assert.Equal(boxes.Length * 48, canvas.Brackets.Vertices.Length);

        long before = AllocationWindow.Start();
        canvas.Brackets.Draw(canvas.Device, in frame, boxes);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        // The plain lines are on the screen: half way along the bracket that leaves the nearest corner.
        using var target = new RenderTarget2D(canvas.Device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        canvas.Device.SetRenderTarget(target);
        canvas.Device.Clear(Background);
        canvas.Brackets.Draw(canvas.Device, in frame, boxes);
        canvas.Device.SetRenderTarget(null);
        var pixels = new Color[Width * Height];
        target.GetData(pixels);
        Vector2 onBracket = Pixel(in frame, new Vector3(0.8f, 1f, 1f));
        Assert.Contains(
            from x in Enumerable.Range(-1, 3)
            from y in Enumerable.Range(-1, 3)
            select At(pixels, onBracket + new Vector2(x, y)),
            colour => colour == Color.White);

        // A small selection keeps its thick brackets.
        canvas.Brackets.Draw(canvas.Device, in frame, boxes.AsSpan(0, 100).ToArray());
        Assert.Equal(100 * 432, canvas.Brackets.Vertices.Length);
    });

    [GpuFact]
    public void TheHandlesAndTheBrackets_TakeOneDrawEach() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(new Vector3(3f, 4f, 5f));
        GizmoLayout layout = Layout(frame, GizmoMode.NonUniformScale);
        BoundingBox[] boxes = [new(-Vector3.One, Vector3.One), new(Vector3.One, Vector3.One * 2f)];
        long before = canvas.Device.Metrics.DrawCount;

        canvas.Renderer.Draw(canvas.Device, in frame, layout, GizmoHandle.None, GizmoHandle.None);
        canvas.Brackets.Draw(canvas.Device, in frame, boxes);

        Assert.Equal(2, canvas.Device.Metrics.DrawCount - before);
        Assert.Equal(2 * 24 * 18, canvas.Brackets.Vertices.Length);
    });

    [GpuFact]
    public void ABracketWithOneEndBehindTheCamera_IsCutAndDrawn() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(Vector3.UnitZ);
        // A long floor: its four far corners are seen, its four near ones are behind the camera, at Z = 10.
        BoundingBox[] boxes = [new(new Vector3(-3f, -1f, -50f), new Vector3(3f, 1f, 15f))];

        canvas.Brackets.Draw(canvas.Device, in frame, boxes);

        // Three brackets at each far corner, and the one along Z of each near corner, which comes in front of the camera.
        Assert.Equal((4 * 3 + 4) * 18, canvas.Brackets.Vertices.Length);
    });

    [GpuFact]
    public void AFrameOfDrawing_AllocatesNothing() => OnTheGpu(() =>
    {
        using var canvas = new Canvas();
        RenderFrame frame = Frame(new Vector3(3f, 4f, 5f));
        GizmoLayout[] layouts = [Layout(frame), Layout(frame, GizmoMode.Rotate), Layout(frame, GizmoMode.NonUniformScale)];
        BoundingBox[] boxes = [new(-Vector3.One, Vector3.One)];
        void Draw(in RenderFrame view)
        {
            for (int index = 0; index < layouts.Length; index++)
            {
                canvas.Renderer.Draw(canvas.Device, in view, layouts[index], GizmoHandle.X, GizmoHandle.None);
                canvas.Brackets.Draw(canvas.Device, in view, boxes);
            }
        }

        for (int warm = 0; warm < 10; warm++)
        {
            Draw(in frame);
        }

        long before = AllocationWindow.Start();
        for (int round = 0; round < 20; round++)
        {
            Draw(in frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    });

    /// <summary>
    /// The two colour chains of a view (ADR-0106): in the linear one the handles are decoded like every display colour, then go
    /// through the tonemapping of the world with the rest of the picture.
    /// </summary>
    [GpuFact]
    public void InALinearView_TheColoursAreDecodedAndTheTransparencyHolds() => OnTheGpu(() =>
    {
        using var canvas = new Canvas(SurfaceFormat.HalfVector4);
        using var linearTarget = new RenderTarget2D(canvas.Device, Width, Height, false, SurfaceFormat.HalfVector4, DepthFormat.None);
        RenderFrame frame = Frame(Vector3.UnitZ, linear: true);
        GizmoLayout layout = Layout(frame);
        Vector2 onX = Pixel(frame, Vector3.UnitX * (layout.AxisLength * 0.5f));
        Vector2 onPlane = Pixel(frame, new Vector3(1f, 1f, 0f) * (layout.AxisLength * 0.32f));

        var background = new Color(128, 64, 200);
        canvas.Device.SetRenderTarget(linearTarget);
        canvas.Device.Clear(background);
        canvas.Renderer.Draw(canvas.Device, in frame, layout, GizmoHandle.None, GizmoHandle.None);
        canvas.Device.SetRenderTarget(null);
        var pixels = new Microsoft.Xna.Framework.Graphics.PackedVector.HalfVector4[Width * Height];
        linearTarget.GetData(pixels);

        Vector4 axis = pixels[(int)onX.Y * Width + (int)onX.X].ToVector4();
        Vector3 decoded = ColorSpace.Decode(GizmoRenderer.XColor.ToVector3());
        Assert.InRange(axis.X, decoded.X - 0.01f, decoded.X + 0.01f);
        Assert.InRange(axis.Y, decoded.Y - 0.01f, decoded.Y + 0.01f);
        Assert.InRange(axis.Z, decoded.Z - 0.01f, decoded.Z + 0.01f);
        Vector4 plane = pixels[(int)onPlane.Y * Width + (int)onPlane.X].ToVector4();
        // The plane is mixed with what is under it, channel by channel, on a background that is not black.
        Vector3 over = Vector3.Lerp(background.ToVector3(), ColorSpace.Decode(GizmoRenderer.ZColor.ToVector3()), 0.42f);
        Assert.InRange(plane.X, over.X - 0.02f, over.X + 0.02f);
        Assert.InRange(plane.Y, over.Y - 0.02f, over.Y + 0.02f);
        Assert.InRange(plane.Z, over.Z - 0.02f, over.Z + 0.02f);
        _output.WriteLine($"linear axis {axis}, plane {plane}");
    });
}
