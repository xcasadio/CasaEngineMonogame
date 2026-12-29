using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering.Captures;

/// <summary>
/// The capture of entities by the camera of a view (ADR-0568): its image is a cut-out of what that view shows, and a panel on its
/// frame shows it at the same place. The captured rectangle is chosen on the pixels of the view, off its centre, so that both
/// pictures have the same pixels. The frames of these tests have no camera component: only what the view is drawn with counts.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class SceneCaptureViewCameraGpuTests
{
    private const int ViewSize = 64;
    private const int Columns = 28;
    private const int Rows = 24;
    private const int CenterX = 5;
    private const int CenterY = -3;
    private const float Depth = 14f;
    private const float WarpStrength = 0.02f;
    private const float WarpPivot = 1f;
    private const float FieldOfView = MathHelper.Pi / 3f;
    private const float OrthographicSize = 20f;

    // A pixel on the edge of a face can go to either side of it.
    private const int EdgePixels = 4;

    [GpuTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void TheImageIsACutOutOfTheView_AndAPanelOnItsFrameGivesItBack(bool perspective, bool fogAndWarp)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig(perspective, fogAndWarp);
            Color[] cutOut = CutOut(rig.DrawView(SurfaceFormat.Color, rig.ReadColors));
            SceneCaptureShot shot = rig.CreateShot();

            using RenderTarget2D image = rig.NewTarget(Columns, Rows, SurfaceFormat.Color);
            Color[] captured = rig.Capture(in shot, image, false, rig.ReadColors);
            Color[] panel = rig.DrawPanel(in shot, image);

            Assert.True(cutOut.Distinct().Count() >= 4, "the rectangle should show several entities and the background");
            AssertSame(cutOut, captured, (a, b) => Close(a.ToVector4(), b.ToVector4(), 2.5f / 255f));
            Assert.Equal(captured, CutOut(panel));
            Assert.Equal(ViewSize * ViewSize - Columns * Rows, panel.Count(pixel => pixel == Color.Magenta));
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void InLinearLight_TheImageIsACutOutOfTheViewToo(bool fogAndWarp)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig(perspective: true, fogAndWarp, linear: true);
            Vector4[] cutOut = CutOut(rig.DrawView(SurfaceFormat.HalfVector4, rig.ReadLinear));
            SceneCaptureShot shot = rig.CreateShot();

            using RenderTarget2D image = rig.NewTarget(Columns, Rows, SurfaceFormat.HalfVector4);
            Vector4[] captured = rig.Capture(in shot, image, true, rig.ReadLinear);

            Assert.True(cutOut.Distinct().Count() >= 4);
            AssertSame(cutOut, captured, (a, b) => Close(a, b, 0.004f));
        });
    }

    [GpuFact]
    public void ACenterOutOfTheDepthsOfTheView_GivesNoShot()
    {
        foreach (bool perspective in new[] { true, false })
        {
            Matrix view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
            var frame = new RenderFrame(view, Projection(perspective), new Vector3(0f, 0f, 10f), new Rectangle(0, 0, ViewSize, ViewSize));

            Assert.True(Create(0f));
            Assert.True(Create(8.9f));
            Assert.False(Create(9.1f));
            Assert.False(Create(10f));
            Assert.False(Create(12f));
            Assert.True(Create(-89f));
            Assert.False(Create(-91f));

            bool Create(float z) => SceneCaptureCamera.OfView(new Vector3(1f, 2f, z), 3f, 3f).TryCreateShot(in frame, out _);
        }
    }

    private static Matrix Projection(bool perspective) => perspective
        ? Matrix.CreatePerspectiveFieldOfView(FieldOfView, 1f, 1f, 100f)
        : Matrix.CreateOrthographic(OrthographicSize, OrthographicSize, 1f, 100f);

    private static T[] CutOut<T>(T[] pixels)
    {
        int left = ViewSize / 2 + CenterX - Columns / 2;
        int top = ViewSize / 2 - CenterY - Rows / 2;
        var result = new T[Columns * Rows];
        for (int row = 0; row < Rows; row++)
        {
            Array.Copy(pixels, (top + row) * ViewSize + left, result, row * Columns, Columns);
        }

        return result;
    }

    private static bool Close(Vector4 a, Vector4 b, float tolerance)
        => MathF.Abs(a.X - b.X) <= tolerance && MathF.Abs(a.Y - b.Y) <= tolerance && MathF.Abs(a.Z - b.Z) <= tolerance;

    private static void AssertSame<T>(T[] expected, T[] actual, Func<T, T, bool> close)
    {
        int different = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            different += close(expected[i], actual[i]) ? 0 : 1;
        }

        Assert.True(different <= EdgePixels, $"{different} pixels of {expected.Length} differ");
    }

    private sealed class Rig : IDisposable
    {
        private readonly CaptureTestScene _scene = new();
        private readonly SpriteBatch _spriteBatch;
        private readonly SceneCapturePass _pass;
        private readonly RenderView _view;
        private readonly List<Entity> _entities = new();
        private readonly ResolvedEnvironmentSettings _environment;
        private readonly RenderFrame _frame;
        private readonly Vector3 _center;
        private readonly float _unitsPerPixel;

        public Rig(bool perspective, bool fogAndWarp, bool linear = false)
        {
            _spriteBatch = new SpriteBatch(_scene.Device);
            _pass = new SceneCapturePass(_scene.Device, [_scene.Static], _spriteBatch, _scene.Texture(Color.White));
            _view = new RenderView(_scene.World, null, null);

            // Five faces far apart in depth: the rectangle only touches one plane of them.
            Add(Color.Lime, new Vector3(1f, 0f, 0f), 5f, 0.3f);
            Add(Color.Red, new Vector3(4f, 2f, 5f), 2f, 0.8f);
            Add(Color.Blue, new Vector3(-1f, 2f, -6f), 7f, -0.4f);
            Add(Color.Yellow, new Vector3(0f, -1f, 4f), 2f, 1.1f);
            Add(Color.White, new Vector3(6f, 3f, -10f), 8f, 0f);

            _environment = EnvironmentResolver.Resolve(_view) with
            {
                LinearColorActive = linear,
                FogMode = fogAndWarp ? FogMode.Linear : FogMode.Off,
                FogColor = new Vector3(0.5f, 0.2f, 0.6f),
                FogStart = 5f,
                FogEnd = 40f,
                FogMaxOpacity = 1f,
                DepthWarpEnabled = fogAndWarp,
                DepthWarpPivotHeight = WarpPivot,
                DepthWarpStrength = WarpStrength,
            };

            // The warp follows the depth: a level camera gives every height of the rectangle the same one.
            var eye = fogAndWarp ? new Vector3(3f, 2f, Depth) : new Vector3(5f, 8f, 11f);
            Matrix view = Matrix.CreateLookAt(eye, fogAndWarp ? eye + Vector3.Forward : new Vector3(1f, 0f, 0f), Vector3.Up);
            _frame = new RenderFrame(view, Projection(perspective), eye, new Rectangle(0, 0, ViewSize, ViewSize), in _environment, new LightingContext());
            _unitsPerPixel = (perspective ? 2f * Depth * MathF.Tan(FieldOfView * 0.5f) : OrthographicSize) / ViewSize;
            _center = Vector3.Transform(new Vector3(CenterX * _unitsPerPixel, CenterY * _unitsPerPixel, -Depth), Matrix.Invert(view));
            if (fogAndWarp)
            {
                _center.Y = WarpPivot + (_center.Y - WarpPivot) / (1f - WarpStrength * Depth);
            }
        }

        public SceneCaptureShot CreateShot()
        {
            Assert.True(Camera.TryCreateShot(in _frame, out SceneCaptureShot shot));
            return shot;
        }

        private SceneCaptureCamera Camera => SceneCaptureCamera.OfView(_center, Columns * _unitsPerPixel, Rows * _unitsPerPixel);

        public RenderTarget2D NewTarget(int width, int height, SurfaceFormat format)
            => new(_scene.Device, width, height, false, format, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);

        /// <summary>What the view shows, on black.</summary>
        public T[] DrawView<T>(SurfaceFormat format, Func<RenderTarget2D, T[]> read)
        {
            using RenderTarget2D target = NewTarget(ViewSize, ViewSize, format);
            Bind(target, Color.Black);
            _scene.World.SetCurrentRenderFrame(_frame);
            foreach (Entity entity in _entities)
            {
                entity.RootComponent.Draw(0f);
            }

            _scene.Static.Flush(in _frame);
            _scene.World.SetCurrentRenderFrame(null);
            return read(target);
        }

        public T[] Capture<T>(in SceneCaptureShot shot, RenderTarget2D target, bool linear, Func<RenderTarget2D, T[]> read)
        {
            SceneCaptureCamera camera = Camera;
            var description = new SceneCaptureDescription("Capture", _scene.World, _entities, in camera, Columns, Rows, Color.Black);
            _pass.Render(description, in shot, _environment, target, linear, null);
            return read(target);
        }

        /// <summary>A panel of the size of the rectangle on its frame, alone in the view, without fog nor warp as an effect draws it.</summary>
        public Color[] DrawPanel(in SceneCaptureShot shot, Texture2D image)
        {
            var material = new UnlitTextureMaterial { BasColor = image, RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointClamp };
            StaticModelMesh quad = _scene.Quad(1f, material);
            RenderFrame frame = _frame with
            {
                Environment = _environment with { FogMode = FogMode.Off, DepthWarpEnabled = false },
            };
            using RenderTarget2D target = NewTarget(ViewSize, ViewSize, SurfaceFormat.Color);
            Bind(target, Color.Magenta);
            _scene.Static.AddMesh(quad, Matrix.CreateScale(Columns * _unitsPerPixel, Rows * _unitsPerPixel, 1f) * shot.Frame, Matrix.Identity);
            _scene.Static.Flush(in frame);
            return ReadColors(target);
        }

        public Color[] ReadColors(RenderTarget2D target) => _scene.Read(target);

        public Vector4[] ReadLinear(RenderTarget2D target)
        {
            _scene.Device.SetRenderTarget(null);
            var pixels = new HalfVector4[target.Width * target.Height];
            target.GetData(pixels);
            return pixels.Select(pixel => pixel.ToVector4()).ToArray();
        }

        public void Dispose()
        {
            _scene.World.SetCurrentRenderFrame(null);
            _spriteBatch.Dispose();
            _scene.Dispose();
        }

        private void Bind(RenderTarget2D target, Color clear)
        {
            GraphicsDevice device = _scene.Device;
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(0, 0, target.Width, target.Height);
            device.ScissorRectangle = device.Viewport.Bounds;
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullCounterClockwise;
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, clear, 1f, 0);
        }

        private void Add(Color color, Vector3 position, float side, float turn)
        {
            var entity = new Entity { Name = color.ToString(), RootComponent = new StaticModelSubMeshComponent { ModelMesh = _scene.Quad(side, color) } };
            entity.RootComponent.LocalPosition = position;
            entity.RootComponent.LocalOrientation = Quaternion.CreateFromYawPitchRoll(turn, turn * 0.5f, 0f);
            _scene.Harness.AddToWorld(entity);
            _entities.Add(entity);
        }
    }
}
