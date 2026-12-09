using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// A static mesh with vertex colours (ADR-0299) drawn through the real flush of the static renderer, in each lit forward technique a
/// static mesh can take: plain, textured, normal map, reflection, textured reflection, normal map with reflection. White vertex
/// colours give the pixels of the mesh without colours, in lit forward and in lit PBR; red ones keep the red and remove the green and blue. A technique without
/// the vertex colour would draw the red mesh like the white one. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class StaticMeshVertexColorGpuTests
{
    private const int Size = 32;

    public static IEnumerable<object[]> Variants() =>
    [
        ["plain"], ["texture"], ["normal-map"], ["reflection"], ["texture-reflection"], ["normal-map-reflection"],
    ];

    [GpuTheory]
    [MemberData(nameof(Variants))]
    public void VertexColours_MultiplyTheDiffuseColour(string variant)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var white = new Texture2D(device, 1, 1);
            white.SetData(new[] { Color.White });
            using var flatNormal = new Texture2D(device, 1, 1);
            flatNormal.SetData(new[] { new Color(128, 128, 255) });
            using var blackCube = new TextureCube(device, 1, false, SurfaceFormat.Color);
            foreach (CubeMapFace face in Enum.GetValues<CubeMapFace>())
            {
                blackCube.SetData(face, new[] { Color.Black });
            }

            bool normalMap = variant.StartsWith("normal-map", StringComparison.Ordinal);
            var material = new LitDiffuseMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                BasColor = variant is "plain" or "reflection" ? null : white,
                NormalMap = normalMap ? flatNormal : null,
                ReflectionCube = variant.EndsWith("reflection", StringComparison.Ordinal) ? blackCube : null,
                DiffuseColor = new Color(200, 200, 200),
                AmbientColor = Vector3.One,
            };

            var renderer = new StaticMeshRendererComponent(GpuDeviceHost.Instance.Game);
            renderer.Initialize();
            try
            {
                Vector4 none = Draw(device, renderer, target, material, normalMap, colors: null);
                Vector4 whiteColours = Draw(device, renderer, target, material, normalMap, Color.White);
                Vector4 redColours = Draw(device, renderer, target, material, normalMap, Color.Red);

                Assert.True(none.X > 0.05f, $"{variant}: the mesh is drawn ({none})");
                Assert.True(Vector3.Distance(Rgb(none), Rgb(whiteColours)) < 0.01f, $"{variant}: white {whiteColours} vs none {none}");
                Assert.True(MathF.Abs(redColours.X - none.X) < 0.01f, $"{variant}: red keeps the red ({redColours} vs {none})");
                Assert.True(redColours.Y < 0.01f && redColours.Z < 0.01f, $"{variant}: red removes the green and blue ({redColours})");
            }
            finally
            {
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    public static IEnumerable<object[]> PbrVariants() =>
    [
        ["opaque"], ["alpha-test"], ["transparent"], ["normal-map"], ["normal-map-alpha-test"], ["normal-map-transparent"],
    ];

    /// <summary>
    /// The same in each lit PBR technique (opaque, alpha test, transparent, with and without a normal map), through the real
    /// technique selection: an opaque or alpha test draw without a normal map takes its technique from the alias table only.
    /// The vertex alpha multiplies the base alpha: it blends a transparent draw and cuts out an alpha test draw.
    /// </summary>
    [GpuTheory]
    [MemberData(nameof(PbrVariants))]
    public void VertexColours_MultiplyTheBaseColour_InLitPbr(string variant)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var flatNormal = new Texture2D(device, 1, 1);
            flatNormal.SetData(new[] { new Color(128, 128, 255) });

            bool normalMap = variant.StartsWith("normal-map", StringComparison.Ordinal);
            bool alphaTest = variant.EndsWith("alpha-test", StringComparison.Ordinal);
            bool transparent = variant.EndsWith("transparent", StringComparison.Ordinal);
            var material = new LitPbrMaterial
            {
                RasterizerState = RasterizerState.CullNone,
                BaseColor = new Color(200, 200, 200),
                Metallic = 0.0f,
                Roughness = 1.0f,
                AmbientColor = Vector3.One,
                NormalTexture = normalMap ? flatNormal : null,
            };
            if (alphaTest)
            {
                material.Queue = RenderQueue.AlphaTest;
                material.AlphaCutoff = 0.5f;
            }
            else if (transparent)
            {
                material.Queue = RenderQueue.Transparent;
                material.BlendState = BlendState.AlphaBlend;
                material.DepthStencilState = DepthStencilState.DepthRead;
            }

            var renderer = new StaticMeshRendererComponent(GpuDeviceHost.Instance.Game);
            renderer.Initialize();
            try
            {
                Vector4 none = Draw(device, renderer, target, material, normalMap, colors: null);
                Vector4 whiteColours = Draw(device, renderer, target, material, normalMap, Color.White);
                Vector4 redColours = Draw(device, renderer, target, material, normalMap, Color.Red);

                Assert.True(none.X > 0.05f, $"{variant}: the mesh is drawn ({none})");
                Assert.True(Vector3.Distance(Rgb(none), Rgb(whiteColours)) < 0.01f, $"{variant}: white {whiteColours} vs none {none}");
                Assert.True(MathF.Abs(redColours.X - none.X) < 0.01f, $"{variant}: red keeps the red ({redColours} vs {none})");
                Assert.True(redColours.Y < 0.01f && redColours.Z < 0.01f, $"{variant}: red removes the green and blue ({redColours})");

                if (transparent)
                {
                    // Over the black clear colour, a vertex alpha of one half leaves half the colour.
                    Vector4 half = Draw(device, renderer, target, material, normalMap, new Color(255, 255, 255, 128));
                    Assert.True(MathF.Abs(half.X - none.X * 128.0f / 255.0f) < 0.02f, $"{variant}: half alpha {half} vs {none}");
                }

                if (alphaTest)
                {
                    // A vertex alpha under the cutoff cuts the pixel out: the clear colour stays.
                    Vector4 cut = Draw(device, renderer, target, material, normalMap, new Color(255, 255, 255, 64));
                    Assert.True(Rgb(cut).Length() < 0.001f, $"{variant}: cut out {cut}");
                }
            }
            finally
            {
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static Vector3 Rgb(Vector4 value) => new(value.X, value.Y, value.Z);

    private static Vector4 Draw(GraphicsDevice device, StaticMeshRendererComponent renderer, RenderTarget2D target, MaterialBase material, bool tangents, Color? colors)
    {
        var mesh = new StaticModelMesh { Name = "Quad", Material = material };
        var positions = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
        var uvs = new[] { new Vector2(0, 1), Vector2.Zero, new Vector2(1, 0), Vector2.One };
        var indices = new uint[] { 0, 1, 2, 0, 2, 3 };
        if (tangents)
        {
            mesh.SetData(positions.Select((p, i) => new VertexPositionNormalTextureTangent(p, Vector3.UnitZ, uvs[i], new Vector4(1, 0, 0, 1))).ToArray(), indices);
        }
        else
        {
            mesh.SetData(positions.Select((p, i) => new VertexPositionNormalTexture(p, Vector3.UnitZ, uvs[i])).ToArray(), indices);
        }

        if (colors is { } color)
        {
            mesh.SetColors(Enumerable.Repeat(color, positions.Length).ToArray());
        }

        mesh.Initialize(device);
        try
        {
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(0, 0, Size, Size);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Vector4.Zero, 1.0f, 0);

            var view = Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up);
            var projection = Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f);
            var frame = new RenderFrame(view, projection, Vector3.Zero, new Rectangle(0, 0, Size, Size))
            {
                Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) },
            };
            renderer.AddMesh(mesh, Matrix.CreateScale(20.0f) * Matrix.CreateTranslation(0, 0, -10.0f), Matrix.Identity);
            renderer.Flush(in frame, new RenderStats());

            device.SetRenderTarget(null);
            var pixels = new HalfVector4[Size * Size];
            target.GetData(pixels);
            return pixels[(Size / 2) * Size + Size / 2].ToVector4();
        }
        finally
        {
            mesh.VertexBuffer?.Dispose();
            mesh.IndexBuffer?.Dispose();
        }
    }
}
