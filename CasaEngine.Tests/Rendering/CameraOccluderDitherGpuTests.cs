using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The dithered fade of a camera occluder (ADR-0394, P11): a mesh whose occlusion is between 0 and 1 keeps the pixels whose
/// 4 x 4 Bayer rank, read at their position in the viewport, is under its visibility; the colour and the scene depth pre-pass
/// reject the same pixels, the shadow stays whole, and a shader without the dither shows the mesh hidden. The meshes cover the
/// whole viewport, so every pixel of the viewport is a sample of the pattern.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CameraOccluderDitherGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    /// <summary>The 4 x 4 Bayer rank of a pixel of the viewport, from 0 to 15 (CameraOcclusionDither.fxh).</summary>
    private static int Rank(int x, int y)
    {
        static int Bayer2(int cellX, int cellY) => (2 * cellX + 3 * cellY) % 4;
        return 4 * Bayer2(x % 2, y % 2) + Bayer2(x / 2 % 2, y / 2 % 2);
    }

    /// <summary>True when a pixel of the viewport is kept at <paramref name="occlusion"/>.</summary>
    private static bool Kept(int x, int y, float occlusion) => (1f - occlusion) - (Rank(x, y) + 0.5f) / 16f >= 0f;

    [Fact]
    public void TheBayerRanks_CoverEachValueOnceInEveryFourByFourBlock()
    {
        var ranks = new List<int>();
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                ranks.Add(Rank(x + 8, y + 12));
            }
        }

        Assert.Equal(Enumerable.Range(0, 16), ranks.OrderBy(rank => rank));
        Assert.Equal(new[] { 0, 8, 2, 10 }, new[] { Rank(0, 0), Rank(1, 0), Rank(2, 0), Rank(3, 0) });
        Assert.Equal(new[] { 12, 4, 14, 6 }, new[] { Rank(0, 1), Rank(1, 1), Rank(2, 1), Rank(3, 1) });
    }

    [GpuTheory]
    [InlineData(MaterialKind.Unlit)]
    [InlineData(MaterialKind.LitDiffuse)]
    [InlineData(MaterialKind.LitPbr)]
    public void AFadingStaticMesh_KeepsTheBayerPixelsOfItsVisibility_InAStablePattern(MaterialKind kind)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(kind);
            RenderFrame frame = scene.LitFrame();

            bool[] whole = scene.RenderStatic(0f, in frame);
            Assert.All(whole, Assert.True);

            foreach (float occlusion in new[] { 0.25f, 0.5f, 0.75f, 15f / 16f })
            {
                bool[] first = scene.RenderStatic(occlusion, in frame);
                bool[] second = scene.RenderStatic(occlusion, in frame);

                AssertPattern(first, occlusion, new Rectangle(0, 0, Size, Size));
                Assert.Equal(first, second);
            }

            // Half of the pixels exactly at a visibility of one half.
            Assert.Equal(Size * Size / 2, scene.RenderStatic(0.5f, in frame).Count(drawn => drawn));

            // The constant goes back to 0 after the fading draw: the next draw of the same effect is whole again.
            Assert.All(scene.RenderStatic(0f, in frame), Assert.True);
        });
    }

    [GpuFact]
    public void AFadingStaticMesh_KeepsItsWholeShadow()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(MaterialKind.Unlit);
            RenderFrame frame = scene.ShadowFrame();

            scene.RenderStatic(0f, in frame, castShadows: true);
            float[] drawnAtlas = scene.ReadAtlas();
            scene.RenderStatic(0.5f, in frame, castShadows: true);
            float[] fadingAtlas = scene.ReadAtlas();

            Assert.Contains(drawnAtlas, depth => depth < 0.99f);
            Assert.Equal(drawnAtlas, fadingAtlas);
        });
    }

    // An opacity below 1 is what FadeEntity sets (ADR-0346): the faded mesh is in the blended layers, and is dithered all the same.
    [GpuTheory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void AFadingSkinnedMesh_KeepsTheBayerPixels_AndItsWholeShadow(float opacity)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(MaterialKind.Unlit);
            scene.LinkSkinnedShadowCasters();
            RenderFrame frame = scene.ShadowFrame();

            bool[] whole = scene.RenderSkinned(0f, in frame, opacity);
            float[] drawnAtlas = scene.ReadAtlas();
            bool[] fading = scene.RenderSkinned(0.5f, in frame, opacity);
            float[] fadingAtlas = scene.ReadAtlas();
            bool[] wholeAgain = scene.RenderSkinned(0f, in frame, opacity);

            Assert.All(whole, Assert.True);
            AssertPattern(fading, 0.5f, new Rectangle(0, 0, Size, Size));
            Assert.All(wholeAgain, Assert.True);
            Assert.Contains(drawnAtlas, depth => depth < 0.99f);
            Assert.Equal(drawnAtlas, fadingAtlas);
        });
    }

    [GpuFact]
    public void TheSceneDepthPrepass_RejectsTheSamePixelsAsTheColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var hdr = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var prepass = new SceneDepthPrepass();
            var pass = new SceneDepthPass
            {
                SceneDepthShader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName)),
            };
            var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
            StaticModelMesh quad = Quad(device, material);
            try
            {
                float[] empty = Run(occlusion: null);
                float[] whole = Run(occlusion: 0f);
                float[] fading = Run(occlusion: 0.5f);
                float[] wholeAgain = Run(occlusion: 0f);

                Assert.All(Written(whole), Assert.True);
                AssertPattern(Written(fading), 0.5f, new Rectangle(0, 0, Size, Size));
                Assert.Equal(whole, wholeAgain);

                bool[] Written(float[] values) => values.Select((value, index) => value != empty[index]).ToArray();
            }
            finally
            {
                prepass.Deactivate();
                device.SetRenderTarget(null);
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }

            float[] Run(float? occlusion)
            {
                prepass.Deactivate();
                device.SetRenderTarget(hdr);
                device.Viewport = new Viewport(0, 0, Size, Size);
                device.DepthStencilState = DepthStencilState.Default;
                device.ScissorRectangle = new Rectangle(0, 0, Size, Size);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Vector4.Zero, 1f, 0);
                Assert.True(prepass.Activate(device, depth));
                var items = new List<RenderItem>();
                if (occlusion is float value)
                {
                    items.Add(new RenderItem
                    {
                        Mesh = quad,
                        Material = material,
                        ComponentCastShadows = true,
                        ComponentReceiveShadows = true,
                        World = Matrix.CreateTranslation(0f, 0f, -6f),
                        WorldInverseTranspose = Matrix.Identity,
                        CameraOcclusion = value,
                    });
                }

                var context = new RenderContext
                {
                    Device = device,
                    Frame = SkinnedGpuScene.Frame(),
                    SceneDepth = prepass,
                    Stats = new RenderStats(),
                };
                pass.Execute(context, items, new RenderStateCache(), new ShaderBindCache(), null!);
                device.SetRenderTarget(null);
                var values = new float[Size * Size];
                depth.GetData(values);
                return values;
            }
        });
    }

    // The pattern is fixed to the pixels of the viewport, whatever the projection draws there: a picture shifted by a fraction
    // of a pixel and scaled (ADR-0169), and the viewport NativeFit gives a world at the presented size (ADR-0300), which is
    // neither square nor at the origin of the target.
    [GpuFact]
    public void ThePattern_FollowsThePixelsOfTheViewport_WithAPictureOffsetAndScale_AndANativeFitViewport()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(MaterialKind.Unlit);
            RenderFrame frame = scene.LitFrame();

            // An off-centre, scaled picture, as PerspectiveCameraComponent builds it from PictureOffset and PictureScale.
            Matrix picture = Matrix.CreateScale(1.2f, 0.85f, 1f) * Matrix.CreateTranslation(2f * 0.37f / Size, -2f * 0.21f / Size, 0f);
            RenderFrame shifted = frame with { Projection = frame.Projection * picture, ViewProjection = frame.View * frame.Projection * picture };
            AssertPattern(scene.RenderStatic(0.5f, in shifted), 0.5f, new Rectangle(0, 0, Size, Size));

            Rectangle presented = VirtualResolutionLayout.ComputePresentation(Size, Size, 30, 21, VirtualResolutionMode.NativeFit);
            Assert.NotEqual(new Rectangle(0, 0, Size, Size), presented);
            bool[] drawn = scene.RenderStatic(0.5f, in frame, viewport: presented);
            AssertPattern(drawn, 0.5f, presented);
        });
    }

    [GpuFact]
    public void AFadingMesh_WhoseShaderHasNoDither_IsShownHidden()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            // A shader the engine did not write, standing for a project effect (ADR-0297): it has no dither constant.
            var shader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName));
            Assert.False(shader.HasParameter(ShaderParameterNames.CameraOcclusionDither));
            var selector = new RenderShaderSelector(shader);
            var material = new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone };
            StaticModelMesh quad = Quad(device, material);
            var marker = new CameraOccluderComponent();
            try
            {
                Assert.True(CameraOcclusionShaderBinder.CanDraw(shader, 0f));
                Assert.False(CameraOcclusionShaderBinder.CanDraw(shader, 0.5f));
                Assert.False(CameraOcclusionShaderBinder.CanDraw(shader, 1f));

                Assert.Equal(1, Run(0f));
                Assert.Equal(0, Run(0.5f));
            }
            finally
            {
                device.SetRenderTarget(null);
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }

            int Run(float occlusion)
            {
                SkinnedGpuScene.Begin(device, target);
                var stats = new RenderStats();
                var items = new List<RenderItem>
                {
                    new()
                    {
                        Mesh = quad,
                        Material = material,
                        ComponentCastShadows = true,
                        ComponentReceiveShadows = true,
                        World = Matrix.CreateTranslation(0f, 0f, -6f),
                        WorldInverseTranspose = Matrix.Identity,
                        CameraOcclusion = occlusion,
                        CameraOccluder = marker,
                    },
                };
                var context = new RenderContext { Device = device, Frame = SkinnedGpuScene.Frame(), Stats = stats };
                new OpaquePass().Execute(context, items, new RenderStateCache(), new ShaderBindCache(), selector);
                device.SetRenderTarget(null);
                return stats.DrawCalls;
            }
        });
    }

    // V3 of the verification: the colour pass shows hidden a fading mesh whose shader has no dither, so the scene depth pre-pass,
    // read by the SSAO, must not keep its (dithered) depth either.
    [GpuFact]
    public void TheSceneDepthOfAFadingMesh_WhoseColourShaderHasNoDither_IsSkipped()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var hdr = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.HalfVector4, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var prepass = new SceneDepthPrepass();
            var pass = new SceneDepthPass
            {
                SceneDepthShader = new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SceneDepthContentName)),
            };
            var withoutDither = new RenderShaderSelector(new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName)));
            var withDither = new RenderShaderSelector(new ShaderWrapper(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.UnlitTextureContentName)));
            var material = new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone };
            StaticModelMesh quad = Quad(device, material);
            try
            {
                float[] empty = Run(null, 0f, withoutDither);

                // Whole, the mesh writes its depth whatever its colour shader.
                Assert.All(Written(Run(quad, 0f, withoutDither)), Assert.True);

                // Fading: nothing without the dither in the colour shader, the Bayer pixels with it.
                Assert.All(Written(Run(quad, 0.5f, withoutDither)), Assert.False);
                AssertPattern(Written(Run(quad, 0.5f, withDither)), 0.5f, new Rectangle(0, 0, Size, Size));

                bool[] Written(float[] values) => values.Select((value, index) => value != empty[index]).ToArray();
            }
            finally
            {
                prepass.Deactivate();
                device.SetRenderTarget(null);
                quad.VertexBuffer.Dispose();
                quad.IndexBuffer.Dispose();
            }

            float[] Run(StaticModelMesh mesh, float occlusion, RenderShaderSelector selector)
            {
                prepass.Deactivate();
                device.SetRenderTarget(hdr);
                device.Viewport = new Viewport(0, 0, Size, Size);
                device.DepthStencilState = DepthStencilState.Default;
                device.ScissorRectangle = new Rectangle(0, 0, Size, Size);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Vector4.Zero, 1f, 0);
                Assert.True(prepass.Activate(device, depth));
                var items = new List<RenderItem>();
                if (mesh is not null)
                {
                    items.Add(new RenderItem
                    {
                        Mesh = mesh,
                        Material = material,
                        ComponentCastShadows = true,
                        ComponentReceiveShadows = true,
                        World = Matrix.CreateTranslation(0f, 0f, -6f),
                        WorldInverseTranspose = Matrix.Identity,
                        CameraOcclusion = occlusion,
                    });
                }

                var context = new RenderContext
                {
                    Device = device,
                    Frame = SkinnedGpuScene.Frame(),
                    SceneDepth = prepass,
                    Stats = new RenderStats(),
                };
                pass.Execute(context, items, new RenderStateCache(), new ShaderBindCache(), selector);
                device.SetRenderTarget(null);
                var values = new float[Size * Size];
                depth.GetData(values);
                return values;
            }
        });
    }

    private static void AssertPattern(bool[] drawn, float occlusion, Rectangle viewport)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool expected = viewport.Contains(x, y) && Kept(x - viewport.X, y - viewport.Y, occlusion);
                Assert.True(expected == drawn[y * Size + x], $"Pixel ({x}, {y}) at occlusion {occlusion}: expected {(expected ? "kept" : "rejected")}.");
            }
        }
    }

    // A square of 40 units at 6 units in front of the camera: it covers the whole viewport.
    private static StaticModelMesh Quad(GraphicsDevice device, MaterialBase material)
    {
        var mesh = new StaticModelMesh { Name = "Quad", Material = material };
        mesh.SetData(
            new VertexPositionNormalTexture[]
            {
                new(new Vector3(-20, -20, 0), Vector3.UnitZ, Vector2.UnitY),
                new(new Vector3(-20, 20, 0), Vector3.UnitZ, Vector2.Zero),
                new(new Vector3(20, 20, 0), Vector3.UnitZ, Vector2.UnitX),
                new(new Vector3(20, -20, 0), Vector3.UnitZ, Vector2.One),
            },
            [0u, 1u, 2u, 0u, 2u, 3u]);
        mesh.Initialize(device);
        return mesh;
    }

    // S4 of the second verification (mutant n6): the skinned meshes write the scene depth in their own renderer, which must skip
    // a fading mesh whose colour shader has no dither as the static pass does.
    [GpuFact]
    public void TheSceneDepthOfAFadingSkinnedMesh_WhoseColourShaderHasNoDither_IsSkipped()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(MaterialKind.Unlit);
            float[] empty = scene.RenderSkinnedSceneDepth(null, colourShaderHasDither: true);

            // Whole, the mesh writes its depth whatever its colour shader.
            Assert.All(Written(scene.RenderSkinnedSceneDepth(0f, colourShaderHasDither: false)), Assert.True);

            // Fading: nothing without the dither in the colour shader, the Bayer pixels with it.
            Assert.All(Written(scene.RenderSkinnedSceneDepth(0.5f, colourShaderHasDither: false)), Assert.False);
            AssertPattern(Written(scene.RenderSkinnedSceneDepth(0.5f, colourShaderHasDither: true)), 0.5f, new Rectangle(0, 0, Size, Size));

            bool[] Written(float[] values) => values.Select((value, index) => value != empty[index]).ToArray();
        });
    }

    public enum MaterialKind
    {
        Unlit,
        LitDiffuse,
        LitPbr,
    }

    private sealed class Scene : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly StaticMeshRendererComponent _staticRenderer;
        private readonly SkinnedMeshRendererComponent _skinnedRenderer;
        private readonly StaticModelMesh _quad;
        private readonly RiggedModel.RiggedModelMesh _skinnedQuad;
        private readonly RiggedModel _rig;
        private readonly RenderTargetSurface _surface;
        private readonly RenderView _view;
        private readonly RenderTargetPool _pool;
        private readonly RenderTargetPool _previousPool;
        private readonly SkinnedGpuScene.Pose _pose = new(6f);

        public Scene(MaterialKind kind)
        {
            _previousPool = RenderTargetPool.Shared;
            _pool = new RenderTargetPool(Device);
            RenderTargetPool.Shared = _pool;
            _staticRenderer = new StaticMeshRendererComponent(_game);
            _skinnedRenderer = new SkinnedMeshRendererComponent(_game);
            _staticRenderer.Initialize();
            _skinnedRenderer.Initialize();
            MaterialBase material = kind switch
            {
                MaterialKind.LitDiffuse => new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone },
                MaterialKind.LitPbr => new LitPbrMaterial { RasterizerState = RasterizerState.CullNone },
                _ => new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone },
            };
            _quad = Quad(Device, material);
            _skinnedQuad = SkinnedGpuScene.Quad(Device, 20f);
            _rig = new RiggedModel { Meshes = [_skinnedQuad] };
            _surface = new RenderTargetSurface(Device, Size, Size, depthFormat: DepthFormat.Depth24Stencil8);
            _view = new RenderView(new World(), null, _surface);
        }

        private GraphicsDevice Device => _game.GraphicsDevice;

        public RenderFrame LitFrame() => SkinnedGpuScene.Frame() with
        {
            Lighting = new LightingContext { AmbientColor = Vector3.One },
        };

        public RenderFrame ShadowFrame()
        {
            RenderFrame frame = SkinnedGpuScene.Frame() with
            {
                Lighting = new LightingContext { AmbientColor = Vector3.One },
                Shadows = new ShadowSettings { Enabled = true, Resolution = 128 },
            };
            frame.Lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(-Vector3.UnitZ, Vector3.One, Vector3.Zero, castShadows: true));
            return frame;
        }

        public void LinkSkinnedShadowCasters()
            => _staticRenderer.RegisterPostShadowCallback(context => _skinnedRenderer.DrawShadowCasters(in context));

        /// <summary>Draws the static quad at <paramref name="occlusion"/> and returns, per pixel of the target, whether it was drawn.</summary>
        public bool[] RenderStatic(float occlusion, in RenderFrame frame, bool castShadows = false, Rectangle? viewport = null)
        {
            Begin(viewport);
            _staticRenderer.AddMesh(_quad, Matrix.CreateTranslation(0f, 0f, -6f), Matrix.Identity,
                null, null, null, castShadows, true, null, MeshRenderLayer.Default, 0, cameraOcclusion: occlusion);
            Flush(in frame);
            return DrawnPixels();
        }

        /// <summary>Draws the skinned quad at <paramref name="occlusion"/>, with a static caster aside for the shadow pass.</summary>
        public bool[] RenderSkinned(float occlusion, in RenderFrame frame, float opacity)
        {
            Begin(null);
            // A static caster too, out of the picture: the skinned casters are drawn after the static shadow pass, into its atlas.
            _staticRenderer.AddMesh(_quad, Matrix.CreateTranslation(100f, 0f, -6f), Matrix.Identity,
                null, null, null, true, true, null, MeshRenderLayer.Default, 0);
            _skinnedRenderer.AddMesh(_rig, Matrix.Identity, _pose,
                SkinningModeSelection.LinearBlend, true, true, null, null, Vector3.One, 0f, null, opacity,
                Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, MeshRenderLayer.Default, 0, SkinnedDissolve.None, occlusion);
            Flush(in frame);
            return DrawnPixels();
        }

        /// <summary>
        /// Writes the scene depth of the skinned quad at <paramref name="occlusion"/> (none when null) through the skinned
        /// renderer's own depth draw, and returns the depth target. Without <paramref name="colourShaderHasDither"/>, the
        /// renderer resolves its colour shaders to one the engine did not write, standing for a project effect (ADR-0297).
        /// </summary>
        public float[] RenderSkinnedSceneDepth(float? occlusion, bool colourShaderHasDither)
        {
            var selectorField = typeof(SkinnedMeshRendererComponent).GetField("_shaderSelector", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var drawSceneDepth = typeof(SkinnedMeshRendererComponent).GetMethod("DrawSceneDepth", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var meshInfos = typeof(SkinnedMeshRendererComponent).GetField("_meshInfos", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(selectorField);
            Assert.NotNull(drawSceneDepth);
            Assert.NotNull(meshInfos);
            object selector = selectorField.GetValue(_skinnedRenderer);
            using var depth = new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var prepass = new SceneDepthPrepass();
            try
            {
                Begin(null);
                Assert.True(prepass.Activate(Device, depth));
                if (occlusion is float value)
                {
                    _skinnedRenderer.AddMesh(_rig, Matrix.Identity, _pose,
                        SkinningModeSelection.LinearBlend, true, true, null, null, Vector3.One, 0f, null, 1f,
                        Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, MeshRenderLayer.Default, 0, SkinnedDissolve.None, value);
                }

                if (!colourShaderHasDither)
                {
                    var shader = new ShaderWrapper(_game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName));
                    Assert.False(shader.HasParameter(ShaderParameterNames.CameraOcclusionDither));
                    selectorField.SetValue(_skinnedRenderer, new RenderShaderSelector(shader));
                }

                var context = new RenderContext { Device = Device, Frame = SkinnedGpuScene.Frame(), SceneDepth = prepass, Stats = new RenderStats() };
                drawSceneDepth.Invoke(_skinnedRenderer, [context]);
                Device.SetRenderTarget(null);
                var values = new float[Size * Size];
                depth.GetData(values);
                return values;
            }
            finally
            {
                selectorField.SetValue(_skinnedRenderer, selector);
                ((System.Collections.IList)meshInfos.GetValue(_skinnedRenderer)).Clear();
                prepass.Deactivate();
                Device.SetRenderTarget(null);
            }
        }

        public float[] ReadAtlas()
        {
            RenderTarget2D atlas = _staticRenderer.ShadowResources.ShadowMapAtlas;
            Assert.NotNull(atlas);
            var data = new float[atlas.Width * atlas.Height];
            atlas.GetData(data);
            return data;
        }

        private void Begin(Rectangle? viewport)
        {
            _view.RenderStats.Reset();
            SkinnedGpuScene.Begin(Device, _surface.RenderTarget);
            if (viewport is Rectangle bounds)
            {
                Device.Viewport = new Viewport(bounds);
            }

            Device.ScissorRectangle = Device.Viewport.Bounds;
        }

        private void Flush(in RenderFrame frame)
            => DefaultViewPipeline.FlushRenderers(Device, _view, in frame, new IViewFlushableRenderer[] { _staticRenderer, _skinnedRenderer },
                skipPostTonemapRenderers: false);

        private bool[] DrawnPixels()
        {
            Device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _surface.RenderTarget.GetData(pixels);
            return pixels.Select(pixel => pixel != SkinnedGpuScene.BackgroundBytes).ToArray();
        }

        public void Dispose()
        {
            Device.SetRenderTarget(null);
            _surface.Dispose();
            _quad.VertexBuffer.Dispose();
            _quad.IndexBuffer.Dispose();
            _skinnedQuad.VertexBuffer.Dispose();
            _skinnedQuad.IndexBuffer.Dispose();
            _game.Components.Remove(_staticRenderer);
            _game.Components.Remove(_skinnedRenderer);
            _staticRenderer.Dispose();
            _skinnedRenderer.Dispose();
            RenderTargetPool.Shared = _previousPool;
            _pool.Dispose();
        }
    }
}
