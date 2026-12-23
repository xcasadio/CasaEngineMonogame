using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The colour intensity of the fog and the materials without fog, on the pixels drawn by the real static and skinned renderers, in
/// display colours and in linear light. The target holds half floats, so a colour above 1 is read as it leaves the shader. Skipped
/// where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class FogMaterialGpuTests
{
    private const int Size = 32;
    private const float Distance = 50.0f;
    private const float FogEnd = 100.0f;

    private static readonly Vector3 FogColor = new(0.4f, 0.5f, 0.3f);

    public static IEnumerable<object[]> StaticCases() =>
        from material in new[] { "lit-diffuse", "lit-pbr", "unlit-texture" }
        from linear in new[] { false, true }
        select new object[] { material, linear };

    public static IEnumerable<object[]> SkinnedCases() =>
        from pbr in new[] { false, true }
        from dualQuaternion in new[] { false, true }
        from linear in new[] { false, true }
        select new object[] { pbr, dualQuaternion, linear };

    [GpuTheory]
    [MemberData(nameof(StaticCases))]
    public void TheIntensity_MultipliesTheFogColour_AboveOneToo(string kind, bool linear)
    {
        WithStatic((device, renderer, target) =>
        {
            Vector3 bare = DrawStatic(device, renderer, target, Fog(FogMode.Off, linear), (Material(kind), 0.0f)).Center;
            Vector3 fogColor = linear ? ColorSpace.Decode(FogColor) : FogColor;

            // 1 is the image of the fog without an intensity: the blend of ADR-0321.
            foreach (float intensity in new[] { 1.0f, 0.0f, 2.0f, 8.0f })
            {
                Vector3 fogged = DrawStatic(device, renderer, target, Fog(FogMode.Linear, linear, intensity), (Material(kind), 0.0f)).Center;
                AssertNear(Vector3.Lerp(bare, fogColor * intensity, Distance / FogEnd), fogged, $"{kind}, linear={linear}, intensity={intensity}");
            }
        });
    }

    [GpuFact]
    public void AnIntensityOfTwo_BrightensASurfaceOfTheColourOfTheFog()
    {
        WithStatic((device, renderer, target) =>
        {
            var material = new UnlitTextureMaterial { Tint = new Color(102, 102, 102), RasterizerState = RasterizerState.CullNone };
            ResolvedEnvironmentSettings fog = Fog(FogMode.Linear, linear: false, intensity: 2.0f) with { FogColor = new Vector3(0.4f) };

            AssertNear(new Vector3(0.6f), DrawStatic(device, renderer, target, fog, (material, 0.0f)).Center, "0.4 at half the fog of 0.4 x 2");
        });
    }

    [GpuTheory]
    [MemberData(nameof(StaticCases))]
    public void AMaterialWithoutFog_GivesThePixelsOfAViewWithoutFog(string kind, bool linear)
    {
        WithStatic((device, renderer, target) =>
        {
            Vector4[] bare = DrawStatic(device, renderer, target, Fog(FogMode.Off, linear), (Material(kind), 0.0f)).Pixels;

            foreach (FogMode mode in new[] { FogMode.Linear, FogMode.Exponential, FogMode.ExponentialSquared })
            {
                ResolvedEnvironmentSettings fog = Fog(mode, linear, intensity: 2.0f);
                Assert.Equal(bare, DrawStatic(device, renderer, target, fog, (Material(kind, disableFog: true), 0.0f)).Pixels);
                Assert.NotEqual(bare, DrawStatic(device, renderer, target, fog, (Material(kind), 0.0f)).Pixels);
            }
        });
    }

    [GpuTheory]
    [MemberData(nameof(StaticCases))]
    public void AMaterialWithoutFog_DoesNotChangeTheOtherObjectOfTheSameShader_WhateverTheOrder(string kind, bool linear)
    {
        WithStatic((device, renderer, target) =>
        {
            ResolvedEnvironmentSettings none = Fog(FogMode.Off, linear), fog = Fog(FogMode.Linear, linear, intensity: 2.0f);
            const float Side = 15.0f;
            var bare = DrawStatic(device, renderer, target, none, (Material(kind), -Side), (Material(kind), Side));
            var fogged = DrawStatic(device, renderer, target, fog, (Material(kind), -Side), (Material(kind), Side));
            var leftOff = DrawStatic(device, renderer, target, fog, (Material(kind, disableFog: true), -Side), (Material(kind), Side));
            var rightOff = DrawStatic(device, renderer, target, fog, (Material(kind), -Side), (Material(kind, disableFog: true), Side));

            AssertNear(bare.Left, leftOff.Left, "left without fog");
            AssertNear(fogged.Right, leftOff.Right, "right keeps the fog");
            AssertNear(fogged.Left, rightOff.Left, "left keeps the fog");
            AssertNear(bare.Right, rightOff.Right, "right without fog");
            Assert.True(Vector3.Distance(bare.Right, fogged.Right) > 0.05f, $"the fog is visible ({bare.Right}, {fogged.Right})");
        });
    }

    [GpuTheory]
    [MemberData(nameof(SkinnedCases))]
    public void ASkinnedMesh_FollowsTheIntensityAndTheSwitch_AndTheNextOneKeepsItsFog(bool pbr, bool dualQuaternion, bool linear)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = NewTarget(device);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mode = dualQuaternion ? SkinningModeSelection.DualQuaternion : SkinningModeSelection.LinearBlend;
                RiggedModel Model() => new() { Meshes = new[] { SkinnedGpuScene.Quad(device, 10.0f) } };
                RiggedModel left = Model(), right = Model();

                Image Draw(ResolvedEnvironmentSettings environment, bool leftOff, bool rightOff)
                {
                    SkinnedGpuScene.Begin(device, target);
                    foreach (var (model, x, off) in new[] { (left, -15.0f, leftOff), (right, 15.0f, rightOff) })
                    {
                        renderer.AddMesh(model, Matrix.CreateTranslation(x, 0.0f, 0.0f), new SkinnedGpuScene.Pose(Distance), mode, false, false,
                            pbr ? null : new LitDiffuseMaterial { DisableFog = off }, pbr ? new LitPbrMaterial { DisableFog = off } : null);
                    }

                    var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) }, Environment = environment };
                    renderer.Flush(in frame, new RenderStats());
                    return Read(device, target);
                }

                ResolvedEnvironmentSettings none = Fog(FogMode.Off, linear), fog = Fog(FogMode.Linear, linear, intensity: 2.0f);
                Image bare = Draw(none, false, false), fogged = Draw(fog, false, false), leftWithout = Draw(fog, true, false), rightWithout = Draw(fog, false, true);

                // The sides are farther from the eye than the centre.
                float amount = MathF.Sqrt(Distance * Distance + SidePosition * SidePosition) / FogEnd;
                Vector3 fogColor = (linear ? ColorSpace.Decode(FogColor) : FogColor) * 2.0f;
                AssertNear(Vector3.Lerp(bare.Left, fogColor, amount), fogged.Left, "intensity 2");
                AssertNear(bare.Left, leftWithout.Left, "left without fog");
                AssertNear(fogged.Right, leftWithout.Right, "right keeps the fog");
                AssertNear(fogged.Left, rightWithout.Left, "left keeps the fog");
                AssertNear(bare.Right, rightWithout.Right, "right without fog");
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    // The world position seen by the pixel read on each side: a quarter and three quarters of the picture, 60 degrees wide.
    private static readonly float SidePosition = Distance * MathF.Tan(MathF.PI / 6.0f) * 0.5f;

    private readonly record struct Image(Vector4[] Pixels)
    {
        public Vector3 Left => At(Size / 4);

        public Vector3 Center => At(Size / 2);

        public Vector3 Right => At(Size * 3 / 4);

        private Vector3 At(int x)
        {
            Vector4 pixel = Pixels[Size / 2 * Size + x];
            return new Vector3(pixel.X, pixel.Y, pixel.Z);
        }
    }

    private static ResolvedEnvironmentSettings Fog(FogMode mode, bool linear, float intensity = 1.0f) => new()
    {
        FogMode = mode,
        FogColor = FogColor,
        FogColorIntensity = intensity,
        FogStart = 0.0f,
        FogEnd = FogEnd,
        FogDensity = 0.02f,
        FogMaxOpacity = 1.0f,
        LinearColorActive = linear,
    };

    private static MaterialBase Material(string kind, bool disableFog = false)
    {
        MaterialBase material = kind switch
        {
            "lit-diffuse" => new LitDiffuseMaterial { DiffuseColor = new Color(200, 100, 50), AmbientColor = Vector3.One },
            "lit-pbr" => new LitPbrMaterial { BaseColor = new Color(200, 100, 50), Metallic = 0.0f, Roughness = 1.0f, AmbientColor = new Vector3(0.1f) },
            _ => new UnlitTextureMaterial { Tint = new Color(200, 100, 50) },
        };
        material.RasterizerState = RasterizerState.CullNone;
        material.DisableFog = disableFog;
        return material;
    }

    private static void WithStatic(Action<GraphicsDevice, StaticMeshRendererComponent, RenderTarget2D> test)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            using var target = NewTarget(GpuDeviceHost.Instance.GraphicsDevice);
            var renderer = new StaticMeshRendererComponent(game);
            renderer.Initialize();
            try
            {
                test(GpuDeviceHost.Instance.GraphicsDevice, renderer, target);
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static Image DrawStatic(GraphicsDevice device, StaticMeshRendererComponent renderer, RenderTarget2D target,
        ResolvedEnvironmentSettings environment, params (MaterialBase Material, float X)[] objects)
    {
        var meshes = new List<StaticModelMesh>();
        try
        {
            SkinnedGpuScene.Begin(device, target);
            foreach (var (material, x) in objects)
            {
                var mesh = new StaticModelMesh { Name = "Quad", Material = material };
                var corners = new[] { new Vector3(-10, -10, 0), new Vector3(-10, 10, 0), new Vector3(10, 10, 0), new Vector3(10, -10, 0) };
                mesh.SetData(corners.Select(corner => new VertexPositionNormalTexture(corner, Vector3.UnitZ, Vector2.Zero)).ToArray(), new uint[] { 0, 1, 2, 0, 2, 3 });
                mesh.Initialize(device);
                meshes.Add(mesh);
                renderer.AddMesh(mesh, Matrix.CreateTranslation(x, 0.0f, -Distance), Matrix.Identity);
            }

            var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = new Vector3(0.5f) }, Environment = environment };
            renderer.Flush(in frame, new RenderStats());
            return Read(device, target);
        }
        finally
        {
            foreach (var mesh in meshes)
            {
                mesh.VertexBuffer?.Dispose();
                mesh.IndexBuffer?.Dispose();
            }
        }
    }

    private static RenderTarget2D NewTarget(GraphicsDevice device)
        => new(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);

    private static Image Read(GraphicsDevice device, RenderTarget2D target)
    {
        device.SetRenderTarget(null);
        var pixels = new HalfVector4[Size * Size];
        target.GetData(pixels);
        return new Image(Array.ConvertAll(pixels, static pixel => pixel.ToVector4()));
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, string label)
        => Assert.True(Vector3.Distance(expected, actual) < 0.01f * MathF.Max(1.0f, expected.Length()), $"{label}: expected {expected}, got {actual}");
}
