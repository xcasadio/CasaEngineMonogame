using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Tests.Rendering;

/// <summary>Draws one material on a quad that fills the view, and reads the pixel at the centre.</summary>
internal sealed class ProjectMaterialDrawHarness : IDisposable
{
    private const int Extent = 32;
    private readonly Effect _effect;
    private readonly RenderTarget2D _target;
    private readonly StaticModelMesh _quad;

    public ProjectMaterialDrawHarness(byte[] code)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        _effect = new Effect(device, code);
        Shader = new ShaderWrapper(_effect);
        _target = new RenderTarget2D(device, Extent, Extent, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        _quad = new StaticModelMesh { Name = "Quad" };
        _quad.SetData(
            new VertexPositionNormalTexture[]
            {
                new(new Vector3(-9, -9, 0), Vector3.UnitZ, Vector2.UnitY),
                new(new Vector3(-9, 9, 0), Vector3.UnitZ, Vector2.Zero),
                new(new Vector3(9, 9, 0), Vector3.UnitZ, Vector2.UnitX),
                new(new Vector3(9, -9, 0), Vector3.UnitZ, Vector2.One),
            },
            [0u, 1u, 2u, 0u, 2u, 3u]);
        _quad.Initialize(device);
    }

    public ShaderWrapper Shader { get; }

    public Color Draw(MaterialBase material, MaterialPropertyBlock overrides = null, float time = 0f, SamplerState sampler = null)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        if (sampler != null)
        {
            material.SamplerState = sampler;
        }

        device.SetRenderTarget(_target);
        device.Viewport = new Viewport(0, 0, Extent, Extent);
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);
        var frame = new RenderFrame(
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3f, 1f, 0.5f, 100f),
            Vector3.Zero,
            new Rectangle(0, 0, Extent, Extent));
        var context = new RenderContext
        {
            Device = device,
            Frame = frame,
            Environment = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.Zero),
            Stats = new RenderStats(),
        };
        Matrix world = Matrix.CreateTranslation(0f, 0f, -6f);
        var item = new RenderItem
        {
            Mesh = _quad,
            Material = material,
            World = world,
            WorldInverseTranspose = Matrix.Identity,
            PropertyOverrides = overrides,
            MaterialTime = time,
        };
        TransparentPass.DrawTransparentItem(in item, in context, new RenderStateCache(), new ShaderBindCache(), new RenderShaderSelector(Shader));
        device.SetRenderTarget(null);

        var pixels = new Color[Extent * Extent];
        _target.GetData(pixels);
        return pixels[(Extent / 2 * Extent) + (Extent / 2)];
    }

    public void Dispose()
    {
        GpuDeviceHost.Instance.GraphicsDevice.SetRenderTarget(null);
        _quad.VertexBuffer?.Dispose();
        _quad.IndexBuffer?.Dispose();
        _target.Dispose();
        _effect.Dispose();
    }
}
