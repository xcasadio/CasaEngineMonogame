using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// A view of <see cref="VirtualResolutionMode.LayeredIntegerFit"/> on a real device (ADR-0333), with exact predictions read
/// back from the pixels: a virtual size of <see cref="VirtualWidth"/> x <see cref="VirtualHeight"/> at the factor
/// <see cref="Factor"/>, a perspective camera at the origin looking down -z whose virtual pixel <c>(px, py)</c> sees the point
/// <c>((px - 16) * d / D, (12 - py) * d / D, -d)</c> (<c>D</c> = <see cref="ProjectionDistance"/>), sprites of the
/// <see cref="SpriteRendererComponent"/> as the 2D layers, and a test renderer that draws coloured triangles at native size as
/// the 3D pass (any renderer that is not a 2D renderer is drawn there, D7). Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class PerLayerResolutionGpuTests
{
    private const int VirtualWidth = 32;
    private const int VirtualHeight = 24;
    private const int Factor = 3;
    private const int NativeWidth = VirtualWidth * Factor;
    private const int NativeHeight = VirtualHeight * Factor;
    private const float ProjectionDistance = 30f;

    private static readonly Color ClearColor = new(10, 10, 10);
    private static readonly Color LayerColorA = new(200, 40, 40);
    private static readonly Color LayerColorB = new(40, 40, 200);
    private static readonly Color MeshColor = new(40, 220, 40);

    private readonly ITestOutputHelper _output;

    public PerLayerResolutionGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void AViewWhoseWorldDrawFails_LeavesNoMeshInTheQueues()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using var native = new RenderTargetSurface(device, NativeWidth, NativeHeight);
            using var presenter = new VirtualResolutionPresenter(
                native, VirtualResolutionMode.LayeredIntegerFit, VirtualWidth, VirtualHeight, NativeWidth, NativeHeight,
                new LayeredViewTargets(device, VirtualWidth, VirtualHeight));
            var pipeline = new LayeredViewPipeline
            {
                CompositeEffect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(LayeredViewPipeline.CompositeContentName),
            };
            RenderTargetBinding[] previousTargets = device.GetRenderTargets();
            try
            {
                ShadowCasterSubmissionTests.AssertAFailedViewLeavesNoMesh((view, frame, renderers) =>
                {
                    view.Presenter = presenter;
                    pipeline.RenderView(device, view, in frame, renderers);
                });
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
            }
        });
    }

    // (a) A layer placed a fraction of a virtual pixel off the grid, at 1.3 virtual pixels per texel, still gives uniform blocks
    // of k x k native pixels aligned on the presented rectangle: it is rasterized at the virtual size.
    [GpuFact]
    public void A2DLayer_GivesUniformBlocksOfKByKNativePixels()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Color[] pixels = Render(scene =>
            {
                scene.Layer(Checker(8, LayerColorA, LayerColorB), new Vector3(0.74f, 0f, -60f), 2.6f, false);
            }, null);

            int mixed = CountMixedBlocks(pixels, out int distinct);
            _output.WriteLine($"Layer only: {mixed} mixed blocks, {distinct} distinct colours.");
            Assert.True(distinct >= 3, "The layer is not visible: the test sees nothing.");
            Assert.Equal(0, mixed);
        });
    }

    // (b) The edge of an inclined triangle changes inside a k x k block: the 3D pass is drawn at native size.
    [GpuFact]
    public void TheEdgeOfAnInclinedMesh_ChangesInsideABlock()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var mesh = new TestMeshRenderer();
            mesh.Triangle(new Vector3(-20f, -15f, -40f), new Vector3(17f, -12f, -40f), new Vector3(-3f, 18f, -40f), MeshColor);

            Color[] pixels = Render(null, mesh);

            int mixed = CountMixedBlocks(pixels, out int distinct);
            _output.WriteLine($"Mesh only: {mixed} mixed blocks, {distinct} distinct colours.");
            Assert.Equal(2, distinct);
            Assert.True(mixed > 0, "Every block is uniform: the mesh is not drawn at native size.");
        });
    }

    // (c) A mesh behind an opaque front layer is hidden by its opaque texels and seen through its transparent ones, cut on the
    // edges of its virtual pixels (variant A2: the depth edges are the colour edges).
    [GpuFact]
    public void AMeshBehindAnOpaqueFrontLayer_IsHiddenByIt_CutOnItsVirtualPixels()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // 8 x 8 texels at depth 20, 2.3 virtual pixels per texel (1.5 virtual pixels per world unit), opaque on every other texel.
            Action<Scene> front = scene => scene.Layer(Checker(8, LayerColorA, Color.Transparent), new Vector3(0.3f, -0.2f, -20f), 2.3f / 1.5f, false);
            Func<TestMeshRenderer> mesh = () => InclinedTriangle(-40f);

            Color[] layer = Render(front, null);
            Color[] meshAlone = Render(null, mesh());
            Color[] both = Render(front, mesh());

            int hiddenByLayer = 0;
            int layerOverMesh = 0;
            int meshThroughHoles = 0;
            int wrongMesh = 0;
            for (int i = 0; i < both.Length; i++)
            {
                if (layer[i] == LayerColorA)
                {
                    layerOverMesh += both[i] == LayerColorA ? 0 : 1;
                    hiddenByLayer += meshAlone[i] == MeshColor ? 1 : 0;
                }
                else if (meshAlone[i] == MeshColor)
                {
                    meshThroughHoles += both[i] == MeshColor ? 1 : 0;
                    wrongMesh += both[i] == MeshColor ? 0 : 1;
                }
            }

            int mixed = CountBlocksMixing(both, LayerColorA, MeshColor);
            _output.WriteLine($"Front layer: {hiddenByLayer} mesh pixels hidden by the layer, {layerOverMesh} layer pixels lost, "
                + $"{meshThroughHoles} mesh pixels through the holes, {wrongMesh} lost; {mixed} blocks mixing layer and mesh.");
            Assert.True(hiddenByLayer > 0, "The layer and the mesh do not overlap: the test sees nothing.");
            Assert.True(meshThroughHoles > 0, "No mesh pixel through the transparent texels.");
            Assert.Equal(0, layerOverMesh);
            Assert.Equal(0, wrongMesh);
            Assert.Equal(0, mixed);
        });
    }

    // ADR-0452: an opaque layer turned edge-on but drawn facing the camera hides the mesh behind it in the depth draw of the
    // view, as it does in its colour draw: the depth path poses the matrix that faces the camera.
    [GpuFact]
    public void AFacingLayerTurnedEdgeOn_HidesTheMeshBehindIt_InTheDepthDraw()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Action<Scene> facing = scene => scene.LayerFacingCamera(Solid(8, LayerColorA), new Vector3(0.3f, -0.2f, -20f), 1.2f, faceCamera: true);
            Action<Scene> edgeOn = scene => scene.LayerFacingCamera(Solid(8, LayerColorA), new Vector3(0.3f, -0.2f, -20f), 1.2f, faceCamera: false);
            Func<TestMeshRenderer> mesh = () => InclinedTriangle(-40f);

            Color[] layer = Render(facing, null);
            Color[] meshAlone = Render(null, mesh());
            Color[] both = Render(facing, mesh());
            Color[] edgeOnLayer = Render(edgeOn, null);

            int hiddenByLayer = 0;
            int layerLost = 0;
            for (int i = 0; i < both.Length; i++)
            {
                if (layer[i] == LayerColorA)
                {
                    layerLost += both[i] == LayerColorA ? 0 : 1;
                    hiddenByLayer += meshAlone[i] == MeshColor ? 1 : 0;
                }
            }

            Centroid(edgeOnLayer, LayerColorA, out int edgeOnPixels);
            _output.WriteLine($"Facing layer: {hiddenByLayer} mesh pixels hidden, {layerLost} layer pixels lost; edge-on: {edgeOnPixels} pixels.");
            Assert.True(hiddenByLayer > 0, "The facing layer and the mesh do not overlap: the test sees nothing.");
            Assert.Equal(0, layerLost);
            Assert.True(edgeOnPixels < 10, $"The edge-on layer covers {edgeOnPixels} pixels: the test does not turn it.");
        });
    }

    // (d) A mesh in front of a back layer covers it, with its own native edges.
    [GpuFact]
    public void AMeshInFrontOfABackLayer_CoversIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // 8 x 8 texels at depth 80, 2.3 virtual pixels per texel (0.375 virtual pixels per world unit).
            Action<Scene> back = scene => scene.Layer(Checker(8, LayerColorA, LayerColorB), new Vector3(0.3f, -0.2f, -80f), 2.3f / 0.375f, false);
            Func<TestMeshRenderer> mesh = () => InclinedTriangle(-40f);

            Color[] layer = Render(back, null);
            Color[] meshAlone = Render(null, mesh());
            Color[] both = Render(back, mesh());

            int covered = 0;
            int meshLost = 0;
            int layerLost = 0;
            for (int i = 0; i < both.Length; i++)
            {
                if (meshAlone[i] == MeshColor)
                {
                    meshLost += both[i] == MeshColor ? 0 : 1;
                    covered += layer[i] == LayerColorA || layer[i] == LayerColorB ? 1 : 0;
                }
                else if (layer[i] == LayerColorA || layer[i] == LayerColorB)
                {
                    layerLost += both[i] == layer[i] ? 0 : 1;
                }
            }

            int mixed = CountBlocksMixing(both, LayerColorA, MeshColor) + CountBlocksMixing(both, LayerColorB, MeshColor);
            _output.WriteLine($"Back layer: {covered} layer pixels covered by the mesh, {meshLost} mesh pixels lost, {layerLost} layer pixels "
                + $"lost; {mixed} blocks mixing layer and mesh (the native edges of the mesh).");
            Assert.True(covered > 0, "The layer and the mesh do not overlap: the test sees nothing.");
            Assert.Equal(0, meshLost);
            Assert.Equal(0, layerLost);
            Assert.True(mixed > 0, "The edge of the mesh over the layer is not at native resolution.");
        });
    }

    // (e) A mesh vertex and a sprite marker at the same point of the world fall on the same native pixel, within half a pixel:
    // the two passes share one projection. The point is the centre of a virtual pixel, where the virtual grid allows it.
    [GpuFact]
    public void AMeshAndASpriteAtTheSamePointOfTheWorld_FallOnTheSameNativePixel()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // The centre of the virtual pixel (20, 8) at depth 60: x = (20.5 - 16) * 2, y = (12 - 8.5) * 2.
            var point = new Vector3(9f, 7f, -60f);
            Vector2 expected = new((20 + 0.5f) * Factor, (8 + 0.5f) * Factor);

            Color[] spritePixels = Render(scene => scene.Layer(Solid(1, LayerColorA), point, 2f, false), null);
            Vector2 sprite = Centroid(spritePixels, LayerColorA, out int spriteCount);

            var mesh = new TestMeshRenderer();
            mesh.Square(point, 0.9f, MeshColor);
            Color[] meshPixels = Render(null, mesh);
            Vector2 meshCentre = Centroid(meshPixels, MeshColor, out int meshCount);

            _output.WriteLine($"Expected {expected}; sprite {sprite} over {spriteCount} pixels; mesh {meshCentre} over {meshCount} pixels.");
            Assert.Equal(Factor * Factor, spriteCount);
            Assert.True(meshCount > 0);
            Assert.True(Vector2.Distance(sprite, expected) <= 0.5f, $"Sprite at {sprite}, expected {expected}.");
            Assert.True(Vector2.Distance(meshCentre, expected) <= 0.5f, $"Mesh at {meshCentre}, expected {expected}.");
            Assert.True(Vector2.Distance(sprite, meshCentre) <= 0.5f, $"Sprite at {sprite}, mesh at {meshCentre}.");
        });
    }

    // (f) A translucent front layer (ADR-0170) is drawn after the 3D, at native size (D4): it blends over the mesh behind it.
    [GpuFact]
    public void ATranslucentFrontLayer_BlendsOverTheMeshBehindIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var translucent = new Color(200, 40, 40, 128);
            Action<Scene> front = scene => scene.Layer(Solid(8, translucent), new Vector3(0.3f, -0.2f, -20f), 2.3f / 1.5f, true);
            Func<TestMeshRenderer> mesh = () => InclinedTriangle(-40f);

            Color[] meshAlone = Render(null, mesh());
            Color[] both = Render(front, mesh());
            Color overMesh = Blend(translucent, MeshColor);
            Color overClear = Blend(translucent, ClearColor);

            int overMeshCount = 0;
            int overClearCount = 0;
            int other = 0;
            for (int i = 0; i < both.Length; i++)
            {
                if (both[i] == meshAlone[i])
                {
                    continue;
                }

                if (Near(both[i], overMesh) && meshAlone[i] == MeshColor)
                {
                    overMeshCount++;
                }
                else if (Near(both[i], overClear) && meshAlone[i] == ClearColor)
                {
                    overClearCount++;
                }
                else
                {
                    other++;
                }
            }

            _output.WriteLine($"Translucent layer: {overMeshCount} pixels blended over the mesh ({overMesh}), {overClearCount} over the clear "
                + $"colour ({overClear}), {other} other changed pixels.");
            Assert.True(overMeshCount > 0, "The translucent layer is not blended over the mesh: it is under the 3D.");
            Assert.True(overClearCount > 0);
            Assert.Equal(0, other);
        });
    }

    // (g) Every state the view changes is put back, and the native target is bound when it ends.
    [GpuFact]
    public void TheView_PutsTheStatesBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Render(scene => scene.Layer(Checker(8, LayerColorA, LayerColorB), new Vector3(0.3f, -0.2f, -80f), 6f, false), InclinedTriangle(-40f));

            _output.WriteLine($"States after the view: {LastStateReport}");
            Assert.Equal(string.Empty, LastStateReport);
        });
    }

    private static Color Blend(Color source, Color destination)
    {
        float a = source.A / 255f;
        return new Color(
            (int)MathF.Round(source.R * a + destination.R * (1f - a)),
            (int)MathF.Round(source.G * a + destination.G * (1f - a)),
            (int)MathF.Round(source.B * a + destination.B * (1f - a)));
    }

    private static bool Near(Color a, Color b)
        => Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;

    // ---- Scene -----------------------------------------------------------------------------------------------------------

    private sealed class Scene
    {
        private readonly SpriteRendererComponent _renderer;
        private readonly GraphicsDevice _device;
        private readonly List<Texture2D> _textures;

        public Scene(SpriteRendererComponent renderer, GraphicsDevice device, List<Texture2D> textures)
        {
            _renderer = renderer;
            _device = device;
            _textures = textures;
        }

        // A sprite centred on `centre`, scaled by `scale` world units per texel, facing the camera.
        public void Layer(Func<GraphicsDevice, Texture2D> texture, Vector3 centre, float scale, bool translucent)
        {
            Texture2D created = texture(_device);
            _textures.Add(created);
            var sprite = CreateSprite(created);
            var world = Matrix.CreateScale(scale, scale, 1f) * Matrix.CreateTranslation(centre);
            _renderer.DrawSprite(sprite, in world, Color.White,
                translucent ? SpriteBlendMode.AlphaBlend : SpriteBlendMode.Opaque, 0, translucent,
                new Rectangle(0, 0, NativeWidth, NativeHeight), false);
        }

        // An opaque sprite centred on `centre`, turned a quarter turn about y (edge-on to the camera), drawn facing the camera
        // when `faceCamera` (ADR-0452).
        public void LayerFacingCamera(Func<GraphicsDevice, Texture2D> texture, Vector3 centre, float scale, bool faceCamera)
        {
            Texture2D created = texture(_device);
            _textures.Add(created);
            var sprite = CreateSprite(created);
            var world = Matrix.CreateScale(scale, scale, 1f) * Matrix.CreateRotationY(MathHelper.PiOver2) * Matrix.CreateTranslation(centre);
            _renderer.DrawSprite(sprite, in world, Color.White, 1f, SpriteBlendMode.Opaque, 0, false,
                new Rectangle(0, 0, NativeWidth, NativeHeight), false, screenTexelOwner: null, faceCamera);
        }
    }

    private static Func<GraphicsDevice, Texture2D> Checker(int size, Color a, Color b)
        => device => CreateTexture(device, size, (x, y) => (x + y) % 2 == 0 ? a : b);

    private static Func<GraphicsDevice, Texture2D> Solid(int size, Color color)
        => device => CreateTexture(device, size, (_, _) => color);

    // What the last Render found changed after the view: empty when every state was put back.
    private string LastStateReport { get; set; } = string.Empty;

    private Color[] Render(Action<Scene> submitSprites, TestMeshRenderer mesh)
    {
        GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
        var harness = new WorldVideoHarness(null, device);
        harness.PrepareRendering(GpuDeviceHost.Instance.Game);

        var camera = new PerspectiveCameraComponent();
        _ = new Entity { Name = "camera", RootComponent = camera };
        camera.NearPlane = 1f;
        camera.FarPlane = 1000f;
        camera.FieldOfView = 2f * MathF.Atan(VirtualHeight / 2f / ProjectionDistance);

        var textures = new List<Texture2D>();
        using var native = new RenderTargetSurface(device, NativeWidth, NativeHeight);
        using var presenter = new VirtualResolutionPresenter(
            native, VirtualResolutionMode.LayeredIntegerFit, VirtualWidth, VirtualHeight, NativeWidth, NativeHeight,
            new LayeredViewTargets(device, VirtualWidth, VirtualHeight));
        camera.OnScreenResized(presenter.TargetWidth, presenter.TargetHeight);

        var pipeline = new LayeredViewPipeline
        {
            CompositeEffect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(LayeredViewPipeline.CompositeContentName),
        };
        var view = new RenderView(harness.World, camera, native)
        {
            Presenter = presenter,
            Pipeline = pipeline,
            ClearColor = ClearColor,
        };

        submitSprites?.Invoke(new Scene(harness.Renderer, device, textures));

        // The order of the engine (CasaEngineGame): the meshes, then the sprites.
        var renderers = new List<IViewFlushableRenderer>();
        if (mesh != null)
        {
            renderers.Add(mesh);
        }

        renderers.Add(harness.Renderer);

        RenderTargetBinding[] previousTargets = device.GetRenderTargets();
        try
        {
            native.Apply(device);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, ClearColor, 1f, 0);

            // States the view does not use, so a state it leaves changed is seen.
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            device.SamplerStates[1] = SamplerState.AnisotropicClamp;
            var viewport = device.Viewport;

            var frame = RenderFrameFactory.From(camera, native.ViewportRect);
            pipeline.RenderView(device, view, in frame, renderers);

            var report = new System.Text.StringBuilder();
            if (device.BlendState != BlendState.Additive) report.Append("blend; ");
            if (device.DepthStencilState != DepthStencilState.DepthRead) report.Append("depth-stencil; ");
            if (device.RasterizerState != RasterizerState.CullClockwise) report.Append("rasterizer; ");
            if (device.SamplerStates[0] != SamplerState.LinearWrap) report.Append("sampler 0; ");
            if (device.SamplerStates[1] != SamplerState.AnisotropicClamp) report.Append("sampler 1; ");
            if (device.Viewport.Bounds != viewport.Bounds) report.Append("viewport; ");
            RenderTargetBinding[] bound = device.GetRenderTargets();
            if (bound.Length != 1 || bound[0].RenderTarget != native.RenderTarget) report.Append("render target; ");
            LastStateReport = report.ToString();
        }
        finally
        {
            device.SetRenderTargets(previousTargets);
        }

        var pixels = new Color[NativeWidth * NativeHeight];
        native.RenderTarget.GetData(pixels);
        foreach (var texture in textures)
        {
            texture.Dispose();
        }

        mesh?.Dispose();
        return pixels;
    }

    // ---- Readings --------------------------------------------------------------------------------------------------------

    private static int CountMixedBlocks(Color[] pixels, out int distinctColours)
    {
        var colours = new HashSet<Color>();
        int mixed = 0;
        for (int by = 0; by < VirtualHeight; by++)
        {
            for (int bx = 0; bx < VirtualWidth; bx++)
            {
                Color first = pixels[by * Factor * NativeWidth + bx * Factor];
                bool uniform = true;
                for (int y = 0; y < Factor; y++)
                {
                    for (int x = 0; x < Factor; x++)
                    {
                        Color pixel = pixels[(by * Factor + y) * NativeWidth + bx * Factor + x];
                        colours.Add(pixel);
                        uniform &= pixel == first;
                    }
                }

                if (!uniform)
                {
                    mixed++;
                }
            }
        }

        distinctColours = colours.Count;
        return mixed;
    }

    // Blocks of k x k native pixels holding both colours.
    private static int CountBlocksMixing(Color[] pixels, Color first, Color second)
    {
        int mixed = 0;
        for (int by = 0; by < VirtualHeight; by++)
        {
            for (int bx = 0; bx < VirtualWidth; bx++)
            {
                bool hasFirst = false;
                bool hasSecond = false;
                for (int y = 0; y < Factor; y++)
                {
                    for (int x = 0; x < Factor; x++)
                    {
                        Color pixel = pixels[(by * Factor + y) * NativeWidth + bx * Factor + x];
                        hasFirst |= pixel == first;
                        hasSecond |= pixel == second;
                    }
                }

                mixed += hasFirst && hasSecond ? 1 : 0;
            }
        }

        return mixed;
    }

    private static TestMeshRenderer InclinedTriangle(float z)
    {
        var mesh = new TestMeshRenderer();
        float d = -z / 40f;
        mesh.Triangle(new Vector3(-20f * d, -15f * d, z), new Vector3(17f * d, -12f * d, z), new Vector3(-3f * d, 18f * d, z), MeshColor);
        return mesh;
    }

    // Mean of the centres of the pixels of `colour`, in native pixels from the top-left corner of the target.
    private static Vector2 Centroid(Color[] pixels, Color colour, out int count)
    {
        var sum = Vector2.Zero;
        count = 0;
        for (int y = 0; y < NativeHeight; y++)
        {
            for (int x = 0; x < NativeWidth; x++)
            {
                if (pixels[y * NativeWidth + x] == colour)
                {
                    sum += new Vector2(x + 0.5f, y + 0.5f);
                    count++;
                }
            }
        }

        return count == 0 ? new Vector2(float.NaN) : sum / count;
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------------------

    private static Sprite CreateSprite(Texture2D texture)
    {
        var spriteData = new SpriteData
        {
            PositionInTexture = new Rectangle(0, 0, texture.Width, texture.Height),
            Origin = new Point(texture.Width / 2, texture.Height / 2),
        };
        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetBackingField(sprite, nameof(Sprite.Texture), new CasaEngine.Framework.Assets.Textures.Texture { Resource = texture });
        SetBackingField(sprite, nameof(Sprite.SpriteData), spriteData);
        return sprite;
    }

    private static Texture2D CreateTexture(GraphicsDevice device, int size, Func<int, int, Color> texel)
    {
        var texture = new Texture2D(device, size, size, false, SurfaceFormat.Color);
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                data[y * size + x] = texel(x, y);
            }
        }

        texture.SetData(data);
        return texture;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    /// <summary>
    /// The 3D pass of these tests: coloured triangles drawn with the frame's view and projection, depth tested and written
    /// (less-or-equal), the states put back.
    /// </summary>
    private sealed class TestMeshRenderer : IViewFlushableRenderer, IDisposable
    {
        private readonly List<VertexPositionColor> _vertices = new();
        private BasicEffect _effect;

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour)
        {
            _vertices.Add(new VertexPositionColor(a, colour));
            _vertices.Add(new VertexPositionColor(b, colour));
            _vertices.Add(new VertexPositionColor(c, colour));
        }

        // A square facing the camera, of half-size `half`, centred on `centre`.
        public void Square(Vector3 centre, float half, Color colour)
        {
            var topLeft = centre + new Vector3(-half, half, 0f);
            var topRight = centre + new Vector3(half, half, 0f);
            var bottomLeft = centre + new Vector3(-half, -half, 0f);
            var bottomRight = centre + new Vector3(half, -half, 0f);
            Triangle(topLeft, topRight, bottomLeft, colour);
            Triangle(bottomLeft, topRight, bottomRight, colour);
        }

        public void Flush(in RenderFrame frame, RenderStats stats = null)
        {
            if (_vertices.Count == 0)
            {
                return;
            }

            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            _effect ??= new BasicEffect(device) { VertexColorEnabled = true };
            _effect.World = Matrix.Identity;
            _effect.View = frame.View;
            _effect.Projection = frame.Projection;

            var previousBlend = device.BlendState;
            var previousDepth = device.DepthStencilState;
            var previousRasterizer = device.RasterizerState;
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullNone;

            VertexPositionColor[] vertices = _vertices.ToArray();
            _effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, vertices.Length / 3);

            device.BlendState = previousBlend;
            device.DepthStencilState = previousDepth;
            device.RasterizerState = previousRasterizer;
        }

        public void Dispose() => _effect?.Dispose();
    }
}
