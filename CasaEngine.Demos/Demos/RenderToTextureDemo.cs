using CasaEngine.Engine.Primitives.ThreeD;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Demonstrates rendering a scene into a <see cref="RenderTargetSurface"/>
/// and displaying the resulting texture as an overlay on the main view.
///
/// Layout:
///   - View 1: full-screen BackBuffer (camera 1, front angle)
///   - View 2: 256x256 RenderTargetSurface (camera 2, top-down angle)
///   - PostDraw: RT texture drawn in the bottom-right corner using SpriteBatch
/// </summary>
public class RenderToTextureDemo : Demo
{
    private const int RtSize = 256;

    // Measurement pixels of the SSAO check (plan T3.3, ADR-0116; window coordinates, 1024 x 768, LinearHdr), one per view, in a flat
    // area far from every object: the same with and without CASAENGINE_DEMO_SSAO=1, while the SSAO count of each view
    // (RenderStats.SsaoPasses, written at the capture) proves the composition ran in that view.

    /// <summary>Uniform ground pixel of the main view (view 0): 175, 168, 141 with and without SSAO.</summary>
    public static readonly Point SsaoUniformPixelMainView = new(500, 650);

    /// <summary>Uniform pixel of the render-to-texture view (view 1) as shown in the inset: 192, 187, 170 with and without SSAO.</summary>
    public static readonly Point SsaoUniformPixelTextureView = new(1000, 750);

    private PerspectiveCameraComponent? _camera2;
    private RenderTargetSurface? _rtSurface;
    private CasaEngineGame? _game;

    public override string Title => "Render-to-texture demo";
    public override string Description =>
        "A second camera renders the scene into a texture, and that texture is shown as a thumbnail in the " +
        "bottom-right corner.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The thumbnail shows the scene from another point of view, live.",
    };

    public override string DocumentationPath => "docs/engine/rendering-2d-3d-spaces.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        var world = game.GameManager.CurrentWorld;

        // Ground
        var groundEntity = new Entity { Name = "Ground" };
        var groundMesh = new StaticModelComponent();
        groundEntity.RootComponent = groundMesh;
        groundMesh.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(20, 1, 20));
        groundMesh.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        groundMesh.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(190, 180, 150) };
        groundMesh.LocalPosition = new Vector3(0, -0.5f, 0);
        world.AddEntity(groundEntity);

        // A few boxes
        for (int i = 0; i < 3; i++)
        {
            var boxEntity = new Entity { Name = $"Box {i}" };
            var boxMesh = new StaticModelComponent();
            boxEntity.RootComponent = boxMesh;
            boxMesh.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(2, 2, 2));
            boxMesh.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
            boxMesh.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(100, 130, 200) };
            boxMesh.LocalPosition = new Vector3((i - 1) * 4, 1, 0);
            world.AddEntity(boxEntity);
        }
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        // Camera 1: main view (inherited from Demo base)
        var camera1 = (PerspectiveCameraComponent)base.CreateCamera(game);

        // Camera 2: top-down view used for render-to-texture
        var entity2 = new Entity { Name = "Camera 2 (top)" };
        _camera2 = new PerspectiveCameraComponent();
        entity2.RootComponent = _camera2;
        entity2.AddComponent(new OrbitCameraComponent());
        entity2.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity2);

        return camera1;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        var game = _game!;
        var pp = game.GraphicsDevice.PresentationParameters;
        var sceneArea = game.GameManager.ViewManager.GetLayoutArea(pp.BackBufferWidth, pp.BackBufferHeight);

        // ---- Camera 1: front view (the scene area of the backbuffer, ADR-0070) ----
        var cam1 = (PerspectiveCameraComponent)camera;
        DemoCameraFraming.Frame(cam1, Vector3.Backward * 18 + Vector3.Up * 10, Vector3.Zero);
        cam1.OnScreenResized(sceneArea.Width, sceneArea.Height);

        // ---- Camera 2: top-down view (render-to-texture) ----
        DemoCameraFraming.Frame(_camera2!, Vector3.Up * 25, Vector3.Zero);
        _camera2.OnScreenResized(RtSize, RtSize);

        // ---- Create / (re)create render target ----
        _rtSurface?.Dispose();
        _rtSurface = new RenderTargetSurface(game.GraphicsDevice, RtSize, RtSize);

        // ---- Register views ----
        var world = game.GameManager.CurrentWorld;
        var viewManager = game.GameManager.ViewManager;

        viewManager.Clear();

        // View 1: main backbuffer
        viewManager.Add(new RenderView(world, cam1, new BackBufferSurface(sceneArea))
        {
            Name = "Main view",
            ClearColor = Color.CornflowerBlue,
        });

        // View 2: render-to-texture (top-down)
        viewManager.Add(new RenderView(world, _camera2, _rtSurface)
        {
            Name = "Top-down RT",
            ClearColor = new Color(0.05f, 0.05f, 0.15f),
        });
    }

    /// <summary>
    /// Draws the render-target texture as a thumbnail in the bottom-right corner of the scene area (the viewport
    /// <see cref="Demo.PostDraw"/> runs in).
    /// Called after the pipeline has flushed all views.
    /// </summary>
    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        if (_rtSurface?.Texture == null)
        {
            return;
        }

        var viewport = game.GraphicsDevice.Viewport;
        const int padding = 8;
        const int thumbSize = RtSize / 2; // 128x128

        var dest = new Rectangle(
            viewport.Width  - thumbSize - padding,
            viewport.Height - thumbSize - padding,
            thumbSize,
            thumbSize);

        // Draw a dark border
        var border = new Rectangle(dest.X - 2, dest.Y - 2, dest.Width + 4, dest.Height + 4);

        var sb = game.SpriteBatch!;
        // Use BlendState.Opaque so the thumbnail is always fully opaque regardless of
        // the alpha channel content of the RT (3D effects may write alpha != 1).
        sb.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        sb.Draw(_rtSurface.Texture, dest, Color.White);
        sb.End();
    }

    /// <summary>
    /// A resize sizes every camera of the world to the window: the render-target camera gets its target size back.
    /// </summary>
    public override void OnScreenResized(CasaEngineGame game, int width, int height)
    {
        _camera2?.OnScreenResized(RtSize, RtSize);
    }

    public override void Update(GameTime gameTime)
    {
    }

    public override void Clean()
    {
        if (_game != null)
        {
            _game.GameManager.ViewManager.Clear();
        }

        _rtSurface?.Dispose();
        _rtSurface = null;
        _camera2 = null;
        _game = null;
    }
}
