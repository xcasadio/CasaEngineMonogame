using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The tint of a render group on static meshes (ADR-0436 D3, D4), through the real flush of the static renderer into a half-float
/// target: the law <c>texel * lerp(m, C, A)</c> in display colours, in both colour pipelines. Skipped where no device can be
/// created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class RenderGroupTintGpuTests
{
    private const int Size = 32;
    private static readonly Color Texel = new(204, 102, 230);
    private static readonly Color Tint = new(128, 230, 51);
    private static readonly RenderGroupTint Black = new(Vector3.Zero, 1f);

    public static IEnumerable<object[]> Tints() =>
    [
        [new Vector3(0f, 0f, 0f), 1f], [new Vector3(0.5f, 0.5f, 0.5f), 1f], [new Vector3(1f, 0f, 0.25f), 0.4f], [new Vector3(1.5f, 0.2f, 1f), 0.75f],
    ];

    [GpuTheory]
    [MemberData(nameof(Tints))]
    public void AnUnlitMesh_GoesTowardsTheTint(Vector3 color, float amount)
    {
        Run(scene =>
        {
            foreach (bool linear in new[] { false, true })
            {
                foreach (bool textured in new[] { false, true })
                {
                    var material = new UnlitTextureMaterial { Tint = Tint, BasColor = textured ? scene.Texture : null, RasterizerState = RasterizerState.CullNone };
                    Vector3 texel = textured ? Texel.ToVector3() : Vector3.One;

                    Vector4 pixel = scene.Draw(material, new RenderGroupTint(color, amount), linear);

                    AssertColor(Decode(texel * Vector3.Lerp(Tint.ToVector3(), color, amount), linear), pixel, $"linear {linear}, textured {textured}");
                    Assert.Equal(1f, pixel.W);
                }
            }
        });
    }

    public static IEnumerable<object[]> LitVariants() =>
        from kind in new[] { "plain", "texture", "normal-map" }
        from reflection in new[] { false, true }
        from vertexColor in new[] { false, true }
        select new object[] { kind, reflection, vertexColor };

    [GpuTheory]
    [MemberData(nameof(LitVariants))]
    public void ALitMesh_GoesTowardsTheTint_AndKeepsItsLightAndItsEmission(string kind, bool reflection, bool vertexColor)
    {
        Run(scene =>
        {
            using var blackCube = BlackCube(scene.Device);
            var emission = new Vector3(0.1f, 0.2f, 0.05f);
            var material = new LitDiffuseMaterial
            {
                BasColor = kind == "plain" ? null : scene.Texture,
                NormalMap = kind == "normal-map" ? scene.FlatNormal : null,
                ReflectionCube = reflection ? blackCube : null,
                AmbientColor = Vector3.One,
                EmissiveColor = emission,
                RasterizerState = RasterizerState.CullNone,
            };
            Vector3 texel = kind == "plain" ? Vector3.One : Texel.ToVector3();
            Color? vertex = vertexColor ? Tint : null;
            // Above 1, a half light keeps the pixel itself from hiding a colour clamped between the vertex and the pixel shader.
            foreach (object[] row in Tints())
            {
                var tint = new RenderGroupTint((Vector3)row[0], (float)row[1]);
                foreach (bool linear in new[] { false, true })
                {
                    var lighting = new LightingContext { AmbientColor = new Vector3(0.5f) };
                    Vector4 pixel = scene.Draw(material, tint, linear, tangents: kind == "normal-map", vertexColor: vertex, lighting: lighting);
                    Vector4 unlit = scene.Draw(material, Black, linear, tangents: kind == "normal-map", vertexColor: vertex, lighting: lighting);
                    Vector4 white = scene.Draw(material, new RenderGroupTint(Vector3.One, 1f), linear, tangents: kind == "normal-map", vertexColor: vertex, lighting: lighting);

                    // Black leaves the emission alone; white gives the light on the texel. Between them, the law of the tint.
                    Vector3 added = Rgb(unlit);
                    Vector3 light = (Rgb(white) - added) / Decode(texel, linear);
                    Vector3 modulation = Vector3.Lerp(vertex?.ToVector3() ?? Vector3.One, tint.Color, tint.Amount);
                    AssertColor(Decode(emission, linear), unlit, $"emission, linear {linear}");
                    Assert.True(light.X > 0.1f, $"the light is measured ({light})");
                    AssertColor(Decode(texel * modulation, linear) * light + added, pixel, $"{tint}, linear {linear}");
                }
            }
        });
    }

    public static IEnumerable<object[]> PbrVariants() =>
        from queue in new[] { RenderQueue.Opaque, RenderQueue.AlphaTest, RenderQueue.Transparent }
        from normalMap in new[] { false, true }
        from textured in new[] { false, true }
        select new object[] { queue, normalMap, textured };

    [GpuTheory]
    [MemberData(nameof(PbrVariants))]
    public void APbrMesh_GoesTowardsTheTint_AndKeepsItsAddedLight(RenderQueue queue, bool normalMap, bool textured)
    {
        Run(scene =>
        {
            // A dielectric under a flat ambient and a lamp: the diffuse light multiplies the base colour, the specular one is added.
            var material = new LitPbrMaterial
            {
                BaseColor = new Color(230, 180, 128), BaseColorTexture = textured ? scene.Texture : null, NormalTexture = normalMap ? scene.FlatNormal : null,
                Metallic = 0f, Roughness = 0.6f, EmissiveColor = new Vector3(0.1f, 0.2f, 0.05f), Queue = queue, RasterizerState = RasterizerState.CullNone,
            };
            if (queue == RenderQueue.Transparent)
            {
                material.BlendState = BlendState.AlphaBlend;
                material.DepthStencilState = DepthStencilState.DepthRead;
            }

            Vector3 texel = textured ? Texel.ToVector3() : Vector3.One;
            foreach (Color? vertex in new Color?[] { null, Tint })
            {
                foreach (object[] row in Tints())
                {
                    var tint = new RenderGroupTint((Vector3)row[0], (float)row[1]);
                    foreach (bool linear in new[] { false, true })
                    {
                        Vector4 Draw(RenderGroupTint drawn)
                        {
                            var lighting = new LightingContext { AmbientColor = new Vector3(0.5f) };
                            lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(-Vector3.UnitZ, new Vector3(0.4f), new Vector3(0.4f), castShadows: false));
                            return scene.Draw(material, drawn, linear, tangents: normalMap, vertexColor: vertex, lighting: lighting);
                        }

                        Vector3 added = Rgb(Draw(Black));
                        Vector3 light = (Rgb(Draw(new RenderGroupTint(Vector3.One, 1f))) - added) / Decode(texel, linear);
                        Vector3 modulation = Vector3.Lerp(material.BaseColor.ToVector3() * (vertex?.ToVector3() ?? Vector3.One), tint.Color, tint.Amount);
                        Assert.True(added.Y > Decode(material.EmissiveColor, linear).Y, $"the emission and the specular light stay ({added})");
                        Assert.True(light.X > 0.1f, $"the light is measured ({light})");
                        AssertColor(Decode(texel * modulation, linear) * light + added, Draw(tint), $"{tint}, linear {linear}, vertex {vertex}");
                    }
                }
            }
        });
    }

    [GpuFact]
    public void ATintOfNoAmount_AndTheDrawAfterATintedOne_AreTheUntintedPicture_BitForBit()
    {
        Run(scene =>
        {
            var material = new UnlitTextureMaterial { Tint = Tint, BasColor = scene.Texture, RasterizerState = RasterizerState.CullNone };
            foreach (bool linear in new[] { false, true })
            {
                Vector4 untinted = scene.Draw(material, default, linear);
                Assert.NotEqual(untinted, scene.Draw(material, Black, linear));
                Assert.Equal(untinted, scene.Draw(material, default, linear));
                Assert.Equal(untinted, scene.Draw(material, new RenderGroupTint(new Vector3(3f), 0f), linear));
            }
        });
    }

    [GpuFact]
    public void ATransparentMesh_KeepsItsCoverage()
    {
        Run(scene =>
        {
            var material = new UnlitTextureMaterial
            {
                Tint = Color.White, Alpha = 0.5f, Queue = RenderQueue.Transparent, BlendState = BlendState.NonPremultiplied,
                DepthStencilState = DepthStencilState.DepthRead, RasterizerState = RasterizerState.CullNone,
            };

            // Over black, half the coverage leaves half the colour.
            AssertColor(new Vector3(0.5f, 0.5f, 0.5f), scene.Draw(material, default), "untinted");
            AssertColor(new Vector3(0.5f, 0.25f, 0f), scene.Draw(material, new RenderGroupTint(new Vector3(1f, 0.5f, 0f), 1f)), "tinted");
        });
    }

    [GpuFact]
    public void AMeshOfTheBackgroundLayer_IsTinted()
    {
        Run(scene =>
        {
            var material = new UnlitTextureMaterial { Tint = Color.White, RasterizerState = RasterizerState.CullNone };

            AssertColor(new Vector3(1f, 0.75f, 0.5f),
                scene.Draw(material, new RenderGroupTint(new Vector3(1f, 0.5f, 0f), 0.5f), layer: MeshRenderLayer.Background), "background");
        });
    }

    [GpuFact]
    public void AModelAnEffectDraws_IsNeverTinted()
    {
        Run(scene =>
        {
            var material = new UnlitTextureMaterial { Tint = Color.White, BasColor = scene.Texture, RasterizerState = RasterizerState.CullNone };
            var effect = new StaticModelEffectDraw();

            Vector4 untinted = scene.Draw(material, default, effectDraw: effect);

            Assert.Equal(untinted, scene.Draw(material, Black, effectDraw: effect));
            AssertColor(Texel.ToVector3(), untinted, "effect draw");

            // The techniques of an effect do not read the tint, so the picture alone does not show one that reached the draw.
            Assert.True(scene.TintGivenToTheDraw(material, Black, effect).IsNone);
            Assert.Equal(Black, scene.TintGivenToTheDraw(material, Black, null));
        });
    }

    [GpuFact]
    public void AMeshWhoseShaderHasNoTint_IsDrawnUntinted_WithOneNoteThatNamesTheMaterial()
    {
        Run(scene =>
        {
            // A shader the engine did not write, standing for a project effect (ADR-0297).
            var shader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName));
            var material = new UnlitTextureMaterial { Name = "Bricks" };
            var logger = new CapturingLogger();
            Logs.AddLogger(logger);
            try
            {
                Assert.False(shader.HasParameter(ShaderParameterNames.GroupTint));
                Assert.False(GroupTintShaderBinder.Begin(shader, default, material));
                Assert.Empty(logger.Infos);
                Assert.False(GroupTintShaderBinder.Begin(shader, Black, material));
                Assert.False(GroupTintShaderBinder.Begin(shader, Black, material));
                Assert.Contains("'Bricks'", Assert.Single(logger.Infos));
            }
            finally
            {
                Logs.Close();
            }
        });
    }

    [GpuFact]
    public void InstancedMeshes_ShareABatchPerTint()
    {
        Run(scene =>
        {
            var material = new UnlitTextureMaterial { Tint = Color.White, RasterizerState = RasterizerState.CullNone };
            scene.CompileInstanced(material);
            var red = new RenderGroupTint(new Vector3(1f, 0f, 0f), 1f);
            // No amount: the same batch as the meshes of no group, whatever the colour.
            var neutral = new RenderGroupTint(new Vector3(0.3f), 0f);

            Assert.Equal((1, Vector3.UnitX), scene.DrawInstances(material, red, red, red, red, red, red, red, red));
            Assert.Equal((2, null), scene.DrawInstances(material, red, red, red, red, Black, Black, Black, Black));
            Assert.Equal((1, Vector3.One), scene.DrawInstances(material, default, neutral, default, neutral));
        });
    }

    [GpuFact]
    public void TheModelsOfAnEntity_TakeTheTintOfItsGroup()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            var renderer = new StaticMeshRendererComponent(GpuDeviceHost.Instance.Game);
            renderer.Initialize();
            harness.Game.Components.Add(renderer);
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            StaticModelMesh quad = Quad(device, new UnlitTextureMaterial { Tint = Color.White, RasterizerState = RasterizerState.CullNone });
            try
            {
                var scene = new Scene(device, target, renderer, null, null);
                var house = new Entity { Name = "House", RootComponent = new TransformComponent() };
                house.AddComponent(new RenderGroupComponent { Group = "scenery" });
                var wall = new Entity { Name = "Wall", RootComponent = new StaticModelSubMeshComponent { ModelMesh = quad } };
                house.AddChild(wall);
                harness.World.AddEntityReferenceImmediate(new EntityReference { Entity = house }, house);
                Vector4 DrawWall() => scene.Submit(() => wall.RootComponent.Draw(0f), false, out _);

                AssertColor(Vector3.One, DrawWall(), "no tint");
                RenderGroupTintHandle handle = harness.World.RuntimeSystems.RenderGroups.AddTint("scenery", new Vector3(1f, 0f, 0f), 0.5f);
                AssertColor(new Vector3(1f, 0.5f, 0.5f), DrawWall(), "tinted");
                harness.World.RuntimeSystems.RenderGroups.RemoveTint(handle);
                AssertColor(Vector3.One, DrawWall(), "tint removed");
            }
            finally
            {
                device.SetRenderTarget(null);
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
                harness.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static Vector3 Rgb(Vector4 value) => new(value.X, value.Y, value.Z);

    private static TextureCube BlackCube(GraphicsDevice device)
    {
        var cube = new TextureCube(device, 1, false, SurfaceFormat.Color);
        foreach (CubeMapFace face in Enum.GetValues<CubeMapFace>())
        {
            cube.SetData(face, new[] { Color.Black });
        }

        return cube;
    }

    private static Vector3 Decode(Vector3 color, bool linear)
        => linear ? new Vector3(MathF.Pow(color.X, 2.2f), MathF.Pow(color.Y, 2.2f), MathF.Pow(color.Z, 2.2f)) : color;

    private static void AssertColor(Vector3 expected, Vector4 actual, string what)
        => Assert.True(Vector3.Distance(expected, new Vector3(actual.X, actual.Y, actual.Z)) < 0.005f, $"{what}: expected {expected}, drawn {actual}");

    // A quad that covers the view of the scene, drawn with an identity world matrix: an instanced batch binds that one.
    private static StaticModelMesh Quad(GraphicsDevice device, MaterialBase material, bool tangents = false, Color? vertexColor = null)
    {
        var mesh = new StaticModelMesh { Name = "Quad", Material = material };
        var positions = new[] { new Vector3(-20, -20, -10), new Vector3(-20, 20, -10), new Vector3(20, 20, -10), new Vector3(20, -20, -10) };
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

        if (vertexColor is { } color)
        {
            mesh.SetColors(Enumerable.Repeat(color, positions.Length).ToArray());
        }

        mesh.Initialize(device);
        return mesh;
    }

    private static void Run(Action<Scene> test)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { Texel });
            using var flatNormal = new Texture2D(device, 1, 1);
            flatNormal.SetData(new[] { new Color(128, 128, 255) });
            var renderer = new StaticMeshRendererComponent(GpuDeviceHost.Instance.Game);
            renderer.Initialize();
            try
            {
                test(new Scene(device, target, renderer, texture, flatNormal));
            }
            finally
            {
                device.SetRenderTarget(null);
                GpuDeviceHost.Instance.Game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private sealed class Scene(GraphicsDevice device, RenderTarget2D target, StaticMeshRendererComponent renderer, Texture2D texture, Texture2D flatNormal)
    {
        public GraphicsDevice Device => device;

        public Texture2D Texture => texture;

        public Texture2D FlatNormal => flatNormal;

        /// <summary>The tint the renderer gives to the draw of one quad, read before the draw.</summary>
        public RenderGroupTint TintGivenToTheDraw(MaterialBase material, RenderGroupTint tint, StaticModelEffectDraw effectDraw)
        {
            RenderGroupTint given = default;
            StaticModelMesh quad = Quad(device, material);
            try
            {
                Submit(() =>
                {
                    Add(quad, tint, MeshRenderLayer.Default, effectDraw);
                    MethodInfo build = typeof(StaticMeshRendererComponent).GetMethod("BuildRenderItems", BindingFlags.Instance | BindingFlags.NonPublic);
                    build.Invoke(renderer, [Field(typeof(StaticMeshRendererComponent), "_meshInfos").GetValue(renderer), SkinnedGpuScene.Frame()]);
                    given = Assert.Single((List<RenderItem>)Field(typeof(StaticMeshRendererComponent), "_renderItems").GetValue(renderer)).GroupTint;
                }, false, out _);
            }
            finally
            {
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }

            return given;
        }

        /// <summary>The centre pixel of one quad that covers the view, over a clear colour of 0.</summary>
        public Vector4 Draw(MaterialBase material, RenderGroupTint tint, bool linear = false, MeshRenderLayer layer = MeshRenderLayer.Default,
            StaticModelEffectDraw effectDraw = null, bool tangents = false, Color? vertexColor = null, LightingContext lighting = null)
        {
            StaticModelMesh quad = Quad(device, material, tangents, vertexColor);
            try
            {
                return Submit(() => Add(quad, tint, layer, effectDraw), linear, out _, lighting);
            }
            finally
            {
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }
        }

        /// <summary>One instance per tint: the draw calls and, with a single batch, its colour.</summary>
        public (int DrawCalls, Vector3? Color) DrawInstances(MaterialBase material, params RenderGroupTint[] tints)
        {
            StaticModelMesh quad = Quad(device, material);
            try
            {
                Vector4 pixel = Submit(() =>
                {
                    foreach (RenderGroupTint tint in tints)
                    {
                        Add(quad, tint, MeshRenderLayer.Default, null);
                    }
                }, false, out int drawCalls);
                return (drawCalls, drawCalls == 1 ? new Vector3(pixel.X, pixel.Y, pixel.Z) : null);
            }
            finally
            {
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }
        }

        /// <summary>Gives <paramref name="material"/> the compiled features of an instanced one: no engine asset asks for it yet.</summary>
        public void CompileInstanced(MaterialBase material)
        {
            var cache = new MaterialCache();
            var compiled = (Dictionary<Guid, CompiledMaterial>)Field(typeof(MaterialCache), "_compiledMaterials").GetValue(cache);
            compiled.Add(material.Id, new CompiledMaterial("unlit", EffectiveShaderResolver.Resolve(material), [],
                rasterizerState: RasterizerState.CullNone, features: ShaderFeature.Instanced));
            Field(typeof(StaticMeshRendererComponent), "_materialCache").SetValue(renderer, cache);
        }

        public Vector4 Submit(Action submit, bool linear, out int drawCalls, LightingContext lighting = null)
        {
            device.SetRenderTarget(target);
            device.Viewport = new Viewport(0, 0, Size, Size);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Vector4.Zero, 1.0f, 0);

            RenderFrame frame = SkinnedGpuScene.Frame() with { Lighting = lighting ?? new LightingContext { AmbientColor = Vector3.One } };
            frame = frame with { Environment = frame.Environment with { LinearColorActive = linear } };
            var stats = new RenderStats();
            submit();
            renderer.Flush(in frame, stats);
            drawCalls = stats.DrawCalls;

            device.SetRenderTarget(null);
            var pixels = new HalfVector4[Size * Size];
            target.GetData(pixels);
            return pixels[Size / 2 * Size + Size / 2].ToVector4();
        }

        private void Add(StaticModelMesh quad, RenderGroupTint tint, MeshRenderLayer layer, StaticModelEffectDraw effectDraw)
            => renderer.AddMesh(quad, Matrix.Identity, Matrix.Identity, null, null, null, true, true, effectDraw, layer, 0, groupTint: tint);

        private static FieldInfo Field(Type type, string name)
            => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(type.Name, name);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Infos { get; } = [];

        public void Close() { }

        public void WriteTrace(string msg) { }

        public void WriteDebug(string msg) { }

        public void WriteInfo(string msg) => Infos.Add(msg);

        public void WriteWarning(string msg) { }

        public void WriteError(string msg) { }
    }
}
