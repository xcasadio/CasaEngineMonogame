using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering.Captures;

/// <summary>
/// A world over a game that owns the four renderers a capture draws with and the one of the debug lines (ADR-0413), on the real device. The frame looks down -Z from
/// z = 10 with an orthographic projection of <see cref="Size"/> units for as many pixels: x goes right, y goes up, (0, 0) is the centre.
/// </summary>
internal sealed class CaptureTestScene : IDisposable
{
    public const int Size = 32;

    private readonly RenderTarget2D _target;
    private readonly List<IDisposable> _owned = new();
    private readonly WorldVideoHarness _harness;

    public CaptureTestScene()
    {
        Game host = GpuDeviceHost.Instance.Game;
        Device = host.GraphicsDevice;
        _harness = new WorldVideoHarness(null, Device);
        _harness.PrepareRendering(host);
        Sprites = _harness.Renderer;

        // The renderers load their content from the game of the device, and the components of the world find them in its own game.
        Static = new StaticMeshRendererComponent(host);
        Skinned = new SkinnedMeshRendererComponent(host);
        Particles = new ParticleRendererComponent(host);
        Lines = new Line3dRendererComponent(host);
        foreach (DrawableGameComponent renderer in new DrawableGameComponent[] { Static, Skinned, Particles, Lines })
        {
            renderer.Initialize();
            _harness.Game.Components.Add(renderer);
        }

        _target = Own(new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents));
    }

    public GraphicsDevice Device { get; }

    public CasaEngineGame Game => _harness.Game;

    public World World => _harness.World;

    public WorldVideoHarness Harness => _harness;

    public StaticMeshRendererComponent Static { get; }

    public SkinnedMeshRendererComponent Skinned { get; }

    public SpriteRendererComponent Sprites { get; }

    public ParticleRendererComponent Particles { get; }

    public Line3dRendererComponent Lines { get; }

    public static RenderFrame Frame()
    {
        var eye = new Vector3(0f, 0f, 10f);
        var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up), Matrix.CreateOrthographic(Size, Size, 0.1f, 100f),
            eye, new Rectangle(0, 0, Size, Size));
        return frame with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
    }

    public T Own<T>(T resource) where T : IDisposable
    {
        _owned.Add(resource);
        return resource;
    }

    /// <summary>A flat texture of one colour.</summary>
    public Texture2D Texture(Color color, int size = 1)
    {
        var texture = Own(new Texture2D(Device, size, size));
        texture.SetData(Enumerable.Repeat(color, size * size).ToArray());
        return texture;
    }

    /// <summary>A double-sided square of <paramref name="side"/> units centred on the origin of the XY plane, facing +Z.</summary>
    public StaticModelMesh Quad(float side, MaterialBase material)
    {
        float half = side * 0.5f;
        var mesh = new StaticModelMesh { Name = "Quad", Material = material };
        mesh.SetData(
        [
            new VertexPositionNormalTexture(new Vector3(-half, -half, 0f), Vector3.UnitZ, Vector2.UnitY),
            new VertexPositionNormalTexture(new Vector3(-half, half, 0f), Vector3.UnitZ, Vector2.Zero),
            new VertexPositionNormalTexture(new Vector3(half, half, 0f), Vector3.UnitZ, Vector2.UnitX),
            new VertexPositionNormalTexture(new Vector3(half, -half, 0f), Vector3.UnitZ, Vector2.One),
        ], [0u, 1u, 2u, 0u, 2u, 3u]);
        mesh.Initialize(Device);
        Own(mesh.VertexBuffer);
        Own(mesh.IndexBuffer);
        return mesh;
    }

    public StaticModelMesh Quad(float side, Color color)
        => Quad(side, new UnlitTextureMaterial { Tint = color, RasterizerState = RasterizerState.CullNone });

    public void BindTarget(Color clear)
    {
        Device.SetRenderTarget(_target);
        Device.Viewport = new Viewport(0, 0, Size, Size);
        Device.ScissorRectangle = Device.Viewport.Bounds;
        Device.BlendState = BlendState.Opaque;
        Device.DepthStencilState = DepthStencilState.Default;
        Device.RasterizerState = RasterizerState.CullCounterClockwise;
        Device.SamplerStates[0] = SamplerState.PointClamp;
        Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, clear, 1f, 0);
    }

    public Color[] ReadTarget() => Read(_target);

    public Color[] Read(RenderTarget2D target)
    {
        Device.SetRenderTarget(null);
        var pixels = new Color[target.Width * target.Height];
        target.GetData(pixels);
        return pixels;
    }

    /// <summary>The pixel at the point (<paramref name="x"/>, <paramref name="y"/>) of the frame, in units from its centre.</summary>
    public static Color At(Color[] pixels, float x, float y)
        => pixels[(Size / 2 - 1 - (int)MathF.Floor(y)) * Size + Size / 2 + (int)MathF.Floor(x)];

    public void Dispose()
    {
        Device.SetRenderTarget(null);
        foreach (DrawableGameComponent renderer in new DrawableGameComponent[] { Static, Skinned, Particles, Lines })
        {
            _harness.Game.Components.Remove(renderer);
            GpuDeviceHost.Instance.Game.Components.Remove(renderer);
            renderer.Dispose();
        }

        for (int index = _owned.Count - 1; index >= 0; index--)
        {
            _owned[index].Dispose();
        }
    }
}
