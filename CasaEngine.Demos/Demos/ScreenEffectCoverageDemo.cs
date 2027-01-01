using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Measures what the screen effect overlay covers (docs/tasks/screen-effect-belowui-coverage-tasks.md, T0.1): a scene with
/// meshes on both sides of the plane z = 0, one particle, a patch of 3D lines, a landmark queued in <c>Renderer2DComponent</c>,
/// a landmark drawn after the render pipeline (<see cref="PostDraw"/>) and an interface landmark, seen by a camera chosen by
/// <c>CASAENGINE_SCREEN_EFFECT_COVERAGE=&lt;camera&gt;:&lt;effect&gt;</c>, with an overlay posed once and held.
/// </summary>
/// <remarks>
/// The back buffer is read in process (<see cref="GraphicsDevice.GetBackBufferData{T}(T[])"/>, never a capture of the desktop)
/// at draw <see cref="ReadingFrame"/>; then the bytes allocated by the game thread over <see cref="AllocationFrames"/> frames
/// are counted. With <c>CASAENGINE_DEMO_PIXELS_PATH</c> set, the report and a PNG of the back buffer are written there and the
/// demo closes with exit code 0. Nothing reads a key: every state comes from the variable.
/// </remarks>
public sealed class ScreenEffectCoverageDemo : Demo
{
    private const string StateVariable = "CASAENGINE_SCREEN_EFFECT_COVERAGE";
    private const int ReadingFrame = 60;
    private const int AllocationFrames = 120;
    private const int GridColumns = 16;
    private const int GridRows = 12;
    private const int Tolerance = 2;
    private const int VirtualWidth = 640;
    private const int VirtualHeight = 480;

    // Landmarks of the image, in pixels: the Renderer2DComponent queue at the top left of the view, the PostDraw landmark at
    // the top right of the back buffer, the interface window (Content/Screens/screen-effect-coverage-hud.xaml).
    private static readonly Rectangle QueuedLandmark = new(8, 40, 48, 24);
    private static readonly Rectangle InterfaceLandmark = new(8, 400, 48, 24);
    private const int PostDrawLandmarkWidth = 48;
    private const int PostDrawLandmarkHeight = 24;
    private const int PostDrawLandmarkTop = 40;

    private static readonly Color QueuedColor = new(255, 220, 0);
    private static readonly Color PostDrawColor = new(0, 220, 255);
    private static readonly Color InterfaceColor = new(255, 0, 255);
    private static readonly Color ParticleColor = new(0, 255, 0);
    private static readonly Color LineColor = new(255, 0, 0);
    private static readonly Color TintColor = new(128, 64, 192);
    private const int MaskWidth = 64;

    // The orders of the two order states (ADR-0391): the veil above the 2D layer (200), the 2D layer under the veil (100).
    private const int VeilOverScreen2dOrder = 300;
    private const int Screen2dUnderVeilOrder = 50;

    private CasaEngineGame? _game;
    private string _cameraName = "front";
    private string _effectName = "fade";
    private Texture2D? _pixel;
    private Texture2D? _maskTexture;
    private Vector3 _particlePoint;
    private Vector3 _linePoint;
    private float _lineHalfSize;
    private PerspectiveCameraComponent? _secondCamera;
    private RenderView? _secondView;
    private VirtualResolutionSettings? _previousVirtualResolution;
    private bool _virtualResolutionChanged;
    private int _drawFrame;
    private long _allocationStart;
    private string? _reading;
    private bool _reported;

    public override string Title => "Screen effect coverage demo";

    public override string Description =>
        "Measures the part of the view a screen effect overlay covers, below or above the interface, under a perspective camera " +
        "at several poses and under a 2D camera, and what is drawn over it. Every state comes from a harness variable.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "CASAENGINE_SCREEN_EFFECT_COVERAGE=<camera>:<effect> chooses the state; CASAENGINE_DEMO_PIXELS_PATH writes the report.",
        "Cameras: front, turned, behind, far, ortho2d, split, buffered. Effects: none, fade, flash, wipe, mask, tint, tintabove, tintover2d, tint2dbelow.",
        "Landmarks: a particle, 3D lines, a Renderer2DComponent sprite, a sprite drawn after the pipeline and an interface window.",
    };

    public override string DocumentationPath => "docs/engine/screen-effects.md";

    public override bool ReadsItsOwnImage => true;

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        ReadState();

        if (_cameraName == "buffered")
        {
            // The demos have no virtual resolution; this state plays in a buffered one, put back in Clean.
            _previousVirtualResolution = game.RuntimeContext.ProjectSettings.VirtualResolution;
            game.RuntimeContext.ProjectSettings.VirtualResolution = new VirtualResolutionSettings
            {
                Width = VirtualWidth,
                Height = VirtualHeight,
                Mode = VirtualResolutionMode.BufferedFit,
            };
            _virtualResolutionChanged = true;
        }

        _pixel = new Texture2D(game.GraphicsDevice, 1, 1, false, SurfaceFormat.Color);
        _pixel.SetData(new[] { Color.White });

        // A horizontal grey ramp, dark on the left: a transition mask at half advance covers the left half of the view.
        var ramp = new Color[MaskWidth];
        for (int x = 0; x < MaskWidth; x++)
        {
            byte grey = (byte)(x * 255 / (MaskWidth - 1));
            ramp[x] = new Color(grey, grey, grey, (byte)255);
        }

        _maskTexture = new Texture2D(game.GraphicsDevice, MaskWidth, 1, false, SurfaceFormat.Color);
        _maskTexture.SetData(ramp);

        var world = game.GameManager.CurrentWorld;
        if (_cameraName == "ortho2d")
        {
            // A 2D camera sees one world unit as one pixel.
            AddBox(world, game.GraphicsDevice, "Coverage backdrop", new BoxPrimitive(600f, 400f, 1f), new Vector3(0f, 0f, -20f), new Color(70, 90, 120));
            _particlePoint = new Vector3(200f, 100f, 0f);
            _linePoint = new Vector3(-200f, 100f, 0f);
            _lineHalfSize = 20f;
            AddParticle(world, _particlePoint, 60f);
        }
        else
        {
            AddBox(world, game.GraphicsDevice, "Coverage ground", new BoxPrimitive(10f, 0.08f, 6f), new Vector3(0f, -0.04f, 0f), new Color(86, 96, 118));
            AddBox(world, game.GraphicsDevice, "Coverage front box", new BoxPrimitive(1f, 1f, 1f), new Vector3(0f, 0.5f, 1.5f), new Color(200, 120, 60));
            AddBox(world, game.GraphicsDevice, "Coverage back box", new BoxPrimitive(1f, 2f, 1f), new Vector3(0f, 1f, -2f), new Color(90, 160, 90));
            _particlePoint = new Vector3(1.4f, 1.3f, 0.5f);
            _linePoint = new Vector3(-1.4f, 1.3f, 0.5f);
            _lineHalfSize = 0.2f;
            AddParticle(world, _particlePoint, 0.5f);
        }

        PoseEffect(game.ScreenEffectComponent.Service);
        if (game.Renderer2DComponent != null)
        {
            game.Renderer2DComponent.ScreenLayerOrder = _effectName == "tint2dbelow" ? Screen2dUnderVeilOrder : ScreenLayerOrder.Screen2D;
        }
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        ReadState();
        var entity = new Entity { Name = "ScreenEffectCoverageCamera" };
        CameraComponent camera;
        if (_cameraName == "ortho2d")
        {
            var camera2d = new Camera2dComponent();
            camera2d.CentreOn(Vector3.Zero);
            entity.AddComponent(camera2d);
            camera = camera2d;
        }
        else
        {
            var perspective = new PerspectiveCameraComponent();
            entity.RootComponent = perspective;
            camera = perspective;
        }

        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);

        if (_cameraName == "split")
        {
            var second = new Entity { Name = "ScreenEffectCoverageSecondCamera" };
            _secondCamera = new PerspectiveCameraComponent();
            second.RootComponent = _secondCamera;
            second.Initialize();
            game.GameManager.CurrentWorld.AddEntity(second);
        }

        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        var game = _game!;
        switch (_cameraName)
        {
            case "ortho2d":
                break;
            case "turned":
                camera.SetPositionAndTarget(new Vector3(0f, 2.6f, 7f), new Vector3(10f, 2.6f, 7f));
                break;
            case "behind":
                camera.SetPositionAndTarget(new Vector3(0f, 1f, -5f), new Vector3(0f, 1f, -10f));
                break;
            case "far":
                // Far enough for the plane z = 0 rectangle of today's overlay to stop filling the view.
                camera.FarPlane = 10000f;
                camera.SetPositionAndTarget(new Vector3(0f, 0f, 2500f), Vector3.Zero);
                break;
            default:
                camera.SetPositionAndTarget(new Vector3(0f, 2.6f, 7f), new Vector3(0f, 0.9f, 0f));
                break;
        }

        var viewManager = game.GameManager.ViewManager;
        if (_cameraName == "split" && _secondCamera != null)
        {
            var pp = game.GraphicsDevice.PresentationParameters;
            var sceneArea = viewManager.GetLayoutArea(pp.BackBufferWidth, pp.BackBufferHeight);
            var rects = SplitScreenLayout.Compute(sceneArea, 2, SplitMode.Vertical);
            camera.OnScreenResized(rects[0].Width, rects[0].Height);
            _secondCamera.SetPositionAndTarget(new Vector3(6f, 3f, 6f), new Vector3(0f, 0.9f, 0f));
            _secondCamera.OnScreenResized(rects[1].Width, rects[1].Height);

            var world = game.GameManager.CurrentWorld;
            viewManager.Clear();
            viewManager.AutoLayoutMode = SplitMode.Vertical;
            viewManager.Add(new RenderView(world, camera, new BackBufferSurface(rects[0])) { Name = "Coverage active view" });
            _secondView = new RenderView(world, _secondCamera, new BackBufferSurface(rects[1])) { Name = "Coverage second view" };
            viewManager.Add(_secondView);
        }

        // The interface runtime of the view exists at this point of the lifecycle (as in TileMapDemo).
        viewManager.GetActiveUIView()?.PushScreen(new ScreenEffectCoverageHudScreen());
    }

    public override void Update(GameTime gameTime)
    {
        var game = _game;
        if (game == null || _pixel == null)
        {
            return;
        }

        // Queued every frame: the Renderer2DComponent queue and the line queue are emptied by the flush of a view.
        game.Renderer2DComponent?.DrawSprite(_pixel, new Vector2(QueuedLandmark.X, QueuedLandmark.Y), 0f,
            new Vector2(QueuedLandmark.Width, QueuedLandmark.Height), QueuedColor, 0f, SpriteEffects.None);

        var lines = game.Line3dRendererComponent;
        if (lines != null)
        {
            const int count = 41;
            for (int i = 0; i < count; i++)
            {
                float y = _linePoint.Y - _lineHalfSize + (2f * _lineHalfSize * i / (count - 1));
                lines.AddLine(new Vector3(_linePoint.X - _lineHalfSize, y, _linePoint.Z), new Vector3(_linePoint.X + _lineHalfSize, y, _linePoint.Z), LineColor);
            }
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        if (_pixel == null || _reported)
        {
            return;
        }

        var device = game.GraphicsDevice;
        int width = device.PresentationParameters.BackBufferWidth;
        int height = device.PresentationParameters.BackBufferHeight;
        var postDraw = new Rectangle(width - PostDrawLandmarkWidth - 8, PostDrawLandmarkTop, PostDrawLandmarkWidth, PostDrawLandmarkHeight);
        var previousViewport = device.Viewport;
        device.Viewport = new Viewport(0, 0, width, height);
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch != null)
        {
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
            spriteBatch.Draw(_pixel, postDraw, PostDrawColor);
            spriteBatch.End();
        }

        device.Viewport = previousViewport;

        _drawFrame++;
        if (_drawFrame == ReadingFrame)
        {
            var data = new byte[width * height * 4];
            device.GetBackBufferData(data);
            _reading = BuildReading(game, data, width, height, postDraw);
            var path = Environment.GetEnvironmentVariable("CASAENGINE_DEMO_PIXELS_PATH");
            if (!string.IsNullOrWhiteSpace(path))
            {
                SavePng(game, data, width, height, Path.ChangeExtension(Path.GetFullPath(path), ".png"));
            }

            _allocationStart = GC.GetAllocatedBytesForCurrentThread();
            return;
        }

        if (_drawFrame == ReadingFrame + AllocationFrames)
        {
            long allocated = GC.GetAllocatedBytesForCurrentThread() - _allocationStart;
            _reported = true;
            var report = new StringBuilder(_reading);
            report.Append(string.Create(CultureInfo.InvariantCulture,
                $"allocated_bytes_game_thread frames={AllocationFrames} total={allocated} per_frame={allocated / (double)AllocationFrames:0.0}\n"));
            Logs.WriteInfo($"[{Title}] report\n{report}");
            var path = Environment.GetEnvironmentVariable("CASAENGINE_DEMO_PIXELS_PATH");
            if (!string.IsNullOrWhiteSpace(path))
            {
                File.WriteAllText(Path.GetFullPath(path), report.ToString());
                Environment.ExitCode = 0;
                game.Exit();
            }
        }
    }

    public override void Clean()
    {
        var game = _game;
        if (game != null)
        {
            var service = game.ScreenEffectComponent.Service;
            service.Clear();
            service.Layer = ScreenEffectLayer.BelowUI;
            service.SortOrder = null;
            if (game.Renderer2DComponent != null)
            {
                game.Renderer2DComponent.ScreenLayerOrder = ScreenLayerOrder.Screen2D;
            }

            if (_virtualResolutionChanged)
            {
                game.RuntimeContext.ProjectSettings.VirtualResolution = _previousVirtualResolution;
            }
        }

        _pixel?.Dispose();
        _pixel = null;
        _maskTexture?.Dispose();
        _maskTexture = null;
        _secondCamera = null;
        _secondView = null;
        _previousVirtualResolution = null;
        _virtualResolutionChanged = false;
        _drawFrame = 0;
        _reading = null;
        _reported = false;
        _game = null;
    }

    private void ReadState()
    {
        var text = Environment.GetEnvironmentVariable(StateVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var parts = text.Split(':');
        _cameraName = parts[0].Trim().ToLowerInvariant();
        if (parts.Length > 1)
        {
            _effectName = parts[1].Trim().ToLowerInvariant();
        }
    }

    private void PoseEffect(ScreenEffectService service)
    {
        service.Layer = _effectName == "tintabove" ? ScreenEffectLayer.AboveUI : ScreenEffectLayer.BelowUI;
        service.SortOrder = _effectName == "tintover2d" ? VeilOverScreen2dOrder : null;
        switch (_effectName)
        {
            case "none":
                service.Clear();
                break;
            case "flash":
                service.SetOverlay(255, 255, 255, SpriteBlendMode.Additive);
                break;
            case "wipe":
                service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.Opaque, ScreenWipeEdge.Left, 0.5f, 0.5f);
                break;
            case "mask":
                service.StartFade(TintColor.R, TintColor.G, TintColor.B, 255, TintColor.R, TintColor.G, TintColor.B, 255, 0f,
                    SpriteBlendMode.AlphaBlend, new ScreenTransitionMask(_maskTexture!), 0.5f, 0.5f, 0f, false);
                break;
            case "tint":
            case "tintabove":
            case "tintover2d":
            case "tint2dbelow":
                service.SetOverlay(TintColor.R, TintColor.G, TintColor.B, 255, SpriteBlendMode.AlphaBlend);
                break;
            default:
                service.SetOverlay(0, 0, 0, 128, SpriteBlendMode.AlphaBlend);
                break;
        }
    }

    private string BuildReading(CasaEngineGame game, byte[] data, int width, int height, Rectangle postDraw)
    {
        var report = new StringBuilder();
        var viewManager = game.GameManager.ViewManager;
        var view = viewManager.ActiveView;
        var settings = game.GameManager.CurrentWorld.EnvironmentSettings.ColorPipeline;
        report.Append(string.Create(CultureInfo.InvariantCulture,
            $"state camera={_cameraName} effect={_effectName} pipeline={settings.Mode} bloom={settings.BloomEnabled} backbuffer={width}x{height}\n"));
        for (int i = 0; i < viewManager.Views.Count; i++)
        {
            var each = viewManager.Views[i];
            report.Append(string.Create(CultureInfo.InvariantCulture,
                $"view name=\"{each.Name}\" active={ReferenceEquals(each, view)} rect={Format(each.Surface.ViewportRect)} backbuffer_surface={each.Surface.IsBackBuffer} camera={each.Camera?.GetType().Name}\n"));
        }

        if (view == null)
        {
            report.Append("no active view\n");
            return report.ToString();
        }

        // Where the active view lands in the back buffer, and its scale (a buffered view is drawn at the virtual size).
        var viewRect = view.Surface.ViewportRect;
        var presented = view.Surface.IsBackBuffer ? viewRect : viewRect;
        float scale = 1f;
        if (view.Presenter is VirtualResolutionPresenter presenter && !view.Surface.IsBackBuffer)
        {
            presented = presenter.PresentedRect;
            scale = viewRect.Width > 0 ? presented.Width / (float)viewRect.Width : 1f;
        }

        report.Append(string.Create(CultureInfo.InvariantCulture, $"active_view presented={Format(presented)} scale={scale:0.###}\n"));

        // Grid coverage: the share of cell centres of the active view that carry the colour of an opaque overlay.
        bool hasExpected = TryGetOpaqueOverlayColour(out var expected);
        int matching = 0;
        int leftBlack = 0;
        int rightBlack = 0;
        var grid = new StringBuilder();
        for (int row = 0; row < GridRows; row++)
        {
            for (int column = 0; column < GridColumns; column++)
            {
                int x = presented.X + (int)((column + 0.5f) * presented.Width / GridColumns);
                int y = presented.Y + (int)((row + 0.5f) * presented.Height / GridRows);
                var read = Read(data, width, height, x, y);
                bool match = hasExpected && Near(read, expected);
                matching += match ? 1 : 0;
                bool black = Near(read, Color.Black);
                if (column < GridColumns / 2)
                {
                    leftBlack += black ? 1 : 0;
                }
                else
                {
                    rightBlack += black ? 1 : 0;
                }

                grid.Append(match ? '#' : black ? 'k' : '.');
            }

            grid.Append('\n');
        }

        int cells = GridColumns * GridRows;
        report.Append(string.Create(CultureInfo.InvariantCulture,
            $"grid {GridColumns}x{GridRows} expected={(hasExpected ? Format(expected) : "none")} matching={matching}/{cells} ({100.0 * matching / cells:0.0}%) left_black={leftBlack}/{cells / 2} right_black={rightBlack}/{cells / 2}\n"));
        report.Append(grid);

        // Landmarks.
        Landmark(report, data, width, height, "queued_renderer2d", Centre(presented, QueuedLandmark, scale), QueuedColor, expected, hasExpected);
        Landmark(report, data, width, height, "postdraw", new Point(postDraw.Center.X, postDraw.Center.Y), PostDrawColor, expected, hasExpected);
        Landmark(report, data, width, height, "interface", Centre(presented, InterfaceLandmark, scale), InterfaceColor, expected, hasExpected);
        ProjectedLandmark(report, data, width, height, view, presented, scale, "particle", _particlePoint, ParticleColor, expected, hasExpected);
        ProjectedLandmark(report, data, width, height, view, presented, scale, "lines", _linePoint, LineColor, expected, hasExpected);
        Landmark(report, data, width, height, "centre", new Point(presented.Center.X, presented.Center.Y), null, expected, hasExpected);
        if (_secondView != null)
        {
            var second = _secondView.Surface.ViewportRect;
            Landmark(report, data, width, height, "second_view_centre", new Point(second.Center.X, second.Center.Y), null, expected, hasExpected);
            Landmark(report, data, width, height, "second_view_left_edge", new Point(second.X + 2, second.Center.Y), null, expected, hasExpected);
        }

        report.Append("active_view_sha256 ").Append(HashRect(data, width, height, presented)).Append('\n');
        report.Append("backbuffer_sha256 ").Append(HashRect(data, width, height, new Rectangle(0, 0, width, height))).Append('\n');
        return report.ToString();
    }

    private bool TryGetOpaqueOverlayColour(out Color colour)
    {
        switch (_effectName)
        {
            case "tint":
            case "tintabove":
            case "tintover2d":
            case "tint2dbelow":
            case "mask":
                colour = TintColor;
                return true;
            case "wipe":
                colour = Color.Black;
                return true;
            default:
                colour = default;
                return false;
        }
    }

    private static Point Centre(Rectangle presented, Rectangle inView, float scale)
        => new(presented.X + (int)(inView.Center.X * scale), presented.Y + (int)(inView.Center.Y * scale));

    private static void ProjectedLandmark(StringBuilder report, byte[] data, int width, int height, RenderView view, Rectangle presented,
        float scale, string name, Vector3 point, Color own, Color expected, bool hasExpected)
    {
        var camera = view.Camera;
        var rect = view.Surface.ViewportRect;
        var viewport = new Viewport(0, 0, rect.Width, rect.Height);
        var projected = viewport.Project(point, camera.ProjectionMatrix, camera.ViewMatrix, Matrix.Identity);
        if (projected.Z < 0f || projected.Z > 1f || projected.X < 0f || projected.Y < 0f || projected.X >= rect.Width || projected.Y >= rect.Height)
        {
            report.Append(string.Create(CultureInfo.InvariantCulture, $"landmark {name} off_screen projected=({projected.X:0.0},{projected.Y:0.0},{projected.Z:0.000})\n"));
            return;
        }

        Landmark(report, data, width, height, name,
            new Point(presented.X + (int)(projected.X * scale), presented.Y + (int)(projected.Y * scale)), own, expected, hasExpected);
    }

    private static void Landmark(StringBuilder report, byte[] data, int width, int height, string name, Point at, Color? own, Color expected, bool hasExpected)
    {
        var read = Read(data, width, height, at.X, at.Y);
        report.Append(string.Create(CultureInfo.InvariantCulture,
            $"landmark {name} at=({at.X},{at.Y}) read={Format(read)}"));
        if (own.HasValue)
        {
            report.Append(" own=").Append(Format(own.Value)).Append(" is_own=").Append(Near(read, own.Value) ? "yes" : "no");
        }

        if (hasExpected)
        {
            report.Append(" is_overlay=").Append(Near(read, expected) ? "yes" : "no");
        }

        report.Append('\n');
    }

    private static Color Read(byte[] data, int width, int height, int x, int y)
    {
        x = Math.Clamp(x, 0, width - 1);
        y = Math.Clamp(y, 0, height - 1);
        int index = ((y * width) + x) * 4;
        return new Color(data[index], data[index + 1], data[index + 2], data[index + 3]);
    }

    private static bool Near(Color a, Color b)
        => Math.Abs(a.R - b.R) <= Tolerance && Math.Abs(a.G - b.G) <= Tolerance && Math.Abs(a.B - b.B) <= Tolerance;

    private static string Format(Color c) => string.Create(CultureInfo.InvariantCulture, $"({c.R},{c.G},{c.B})");

    private static string Format(Rectangle r) => string.Create(CultureInfo.InvariantCulture, $"({r.X},{r.Y},{r.Width},{r.Height})");

    private static string HashRect(byte[] data, int width, int height, Rectangle rect)
    {
        var clipped = Rectangle.Intersect(rect, new Rectangle(0, 0, width, height));
        var bytes = new byte[Math.Max(0, clipped.Width * clipped.Height * 4)];
        for (int row = 0; row < clipped.Height; row++)
        {
            Buffer.BlockCopy(data, (((clipped.Y + row) * width) + clipped.X) * 4, bytes, row * clipped.Width * 4, clipped.Width * 4);
        }

        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static void SavePng(CasaEngineGame game, byte[] data, int width, int height, string path)
    {
        using var texture = new Texture2D(game.GraphicsDevice, width, height, false, SurfaceFormat.Color);
        texture.SetData(data);
        using var stream = File.Create(path);
        texture.SaveAsPng(stream, width, height);
    }

    private static void AddBox(CasaEngine.Framework.Scene.World.World world, GraphicsDevice device, string name, BoxPrimitive box, Vector3 position, Color colour)
    {
        var entity = new Entity { Name = name };
        var model = new StaticModelComponent();
        model.StaticModel = StaticModel.CreateFromPrimitive(box);
        model.StaticModel.Meshes[0].Initialize(device);
        model.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = colour };
        model.Position = position;
        entity.RootComponent = model;
        world.AddEntity(entity);
    }

    private static void AddParticle(CasaEngine.Framework.Scene.World.World world, Vector3 position, float size)
    {
        // One particle that never moves nor dies: a still landmark, the same on every image.
        var asset = new ParticleEffectAsset { Name = "CoverageParticle" };
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Coverage particle",
            Duration = 100000f,
            Looping = false,
            MaxParticles = 1,
        };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(100000f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(size, size));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(ParticleColor);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Alpha;
        asset.Emitters.Add(emitter);

        var entity = new Entity { Name = "Coverage particle" };
        var component = new ParticleSystemComponent
        {
            PlayOnStart = true,
            SimulateInEditor = true,
        };
        entity.RootComponent = component;
        component.LocalPosition = position;
        component.SetParticleEffectAsset(asset);
        world.AddEntity(entity);
    }
}
