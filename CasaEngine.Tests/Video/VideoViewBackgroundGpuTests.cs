using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Video;

/// <summary>
/// A world video placed as the background of the view (<c>placement</c> <c>view_background</c>) with the real player, the
/// real view background renderer and the real device: it is drawn behind the meshes, fitted to the viewport with black bars,
/// wherever the camera looks, in the linear colour pipeline like the sprite film, once per view of its own world, while the
/// entity is visible and attached, even when the updates are of a zero time; it takes the place of the sky of the
/// environment; its frame notice; and the absence of allocation of its submission and of its flush. The asset catalogue is
/// global state: these tests share the single-threaded GPU collection.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VideoViewBackgroundGpuTests : IDisposable
{
    private static readonly Guid VideoId = Guid.Parse("d5000000-0000-4000-8000-000000000001");
    private const string VideoName = "background-film";

    private static readonly Color ClearColor = new(255, 0, 255, 255);
    private static readonly Color MeshColor = new(200, 60, 20, 255);

    private readonly List<string> _files = new();

    public VideoViewBackgroundGpuTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(VideoId) { Name = VideoName, FileName = "background-film.mdecvideo", AssetType = "mdecvideo" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        foreach (var file in _files)
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // A test that keeps its player open leaves the temporary file to the system.
            }
        }
    }

    private string NewVideo(int frameCount = 3, uint rate = 10)
    {
        var path = WorldVideoTestFiles.Write(frameCount, rate, 1);
        _files.Add(path);
        return path;
    }

    private sealed class Rig
    {
        public Rig(string path)
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            Harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(path), device);
            Background = Harness.UseViewBackground(GpuDeviceHost.Instance.Game);
        }

        public WorldVideoHarness Harness { get; }

        public ViewBackgroundRendererComponent Background { get; }

        public World World => Harness.World;

        /// <summary>A visible background film entity, added to the world and its spatial index as the editor adds one.</summary>
        public Entity AddBackground(VideoPlacement placement = VideoPlacement.ViewBackground, Vector3? position = null)
        {
            var component = new VideoSpriteComponent { VideoName = VideoName, Placement = placement, LocalPosition = position ?? Vector3.Zero };
            var entity = new Entity { Name = "Film", RootComponent = component };
            World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            entity.IsVisible = true;
            return entity;
        }

        /// <summary>The colour of the first picture of the film, as it is stored in its texture.</summary>
        public Color FirstPicture(Entity entity)
        {
            var texture = Video(entity).Texture!;
            var pixels = new byte[texture.Width * texture.Height * 4];
            texture.GetData(pixels);
            return new Color(pixels[0], pixels[1], pixels[2], (byte)255);
        }
    }

    private static VideoSpriteComponent Video(Entity entity) => (VideoSpriteComponent)entity.RootComponent!;

    /// <summary>Draws a quad of <see cref="MeshColor"/> at the centre of the view, depth tested, as a mesh renderer would.</summary>
    private sealed class QuadRenderer : IViewFlushableRenderer
    {
        private readonly BasicEffect _effect;
        private readonly VertexPositionColor[] _vertices;

        public QuadRenderer(GraphicsDevice device)
        {
            _effect = new BasicEffect(device)
            {
                World = Matrix.Identity,
                View = Matrix.Identity,
                Projection = Matrix.Identity,
                VertexColorEnabled = true,
                LightingEnabled = false,
                TextureEnabled = false,
            };
            _vertices = new[]
            {
                new VertexPositionColor(new Vector3(-0.25f, 0.25f, 0.5f), MeshColor),
                new VertexPositionColor(new Vector3(0.25f, 0.25f, 0.5f), MeshColor),
                new VertexPositionColor(new Vector3(0.25f, -0.25f, 0.5f), MeshColor),
                new VertexPositionColor(new Vector3(-0.25f, -0.25f, 0.5f), MeshColor),
            };
        }

        public void Flush(in RenderFrame frame, RenderStats stats = null)
        {
            var device = _effect.GraphicsDevice;
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullNone;
            _effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _vertices, 0, 4, new short[] { 0, 1, 2, 0, 2, 3 }, 0, 2);
        }
    }

    /// <summary>
    /// Draws one view of <paramref name="world"/> into a target the way <see cref="DefaultViewPipeline"/> does: the world draw,
    /// then each renderer flushed in order. Returns the pixels of the target, cleared to <see cref="ClearColor"/>.
    /// </summary>
    private static byte[] RenderView(World world, IReadOnlyList<IViewFlushableRenderer> renderers, int width, int height,
        Matrix? view = null, ResolvedEnvironmentSettings environment = default)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        using var target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        var previousTargets = device.GetRenderTargets();
        device.SetRenderTarget(target);
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, ClearColor, 1f, 0);

        var cameraPosition = new Vector3(0f, 0f, 10f);
        var viewMatrix = view ?? Matrix.CreateLookAt(cameraPosition, Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, width / (float)height, 0.1f, 100f);
        var frame = new RenderFrame(viewMatrix, projection, cameraPosition, new Rectangle(0, 0, width, height), in environment, null);

        DefaultViewPipeline.Instance.RenderScene(device, new RenderView(world, null, null), in frame, renderers);

        device.SetRenderTargets(previousTargets);
        var pixels = new byte[width * height * 4];
        target.GetData(pixels);
        return pixels;
    }

    private static Color PixelAt(byte[] pixels, int width, int x, int y)
    {
        var index = (y * width + x) * 4;
        return new Color(pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]);
    }

    private static void AssertClose(Color expected, Color actual, string what, int tolerance = 2)
    {
        Assert.True(
            Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance && Math.Abs(expected.B - actual.B) <= tolerance,
            $"{what}: expected {expected}, got {actual}");
    }

    private static void AssertFar(Color other, Color actual, string what)
    {
        Assert.True(
            Math.Abs(other.R - actual.R) > 8 || Math.Abs(other.G - actual.G) > 8 || Math.Abs(other.B - actual.B) > 8,
            $"{what}: {actual} should differ from {other}");
    }

    // ---- Order and fit ----

    [GpuFact]
    public void TheBackground_IsDrawnBehindAMesh_FittedToTheViewport_WithBlackBars()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var film = rig.FirstPicture(entity);
            var renderers = new IViewFlushableRenderer[] { rig.Background, new QuadRenderer(device) };

            // 64 x 32 for a square film: the picture is 32 x 32, centred, with a 16 pixel black bar on each side.
            const int width = 64;
            const int height = 32;
            var pixels = RenderView(rig.World, renderers, width, height);

            AssertClose(MeshColor, PixelAt(pixels, width, 32, 16), "the mesh is drawn over the background", 1);
            AssertClose(film, PixelAt(pixels, width, 24, 4), "the background behind");
            AssertClose(film, PixelAt(pixels, width, 40, 28), "the background behind, lower right");
            AssertClose(Color.Black, PixelAt(pixels, width, 4, 16), "the left bar");
            AssertClose(Color.Black, PixelAt(pixels, width, 60, 16), "the right bar");
            AssertFar(ClearColor, PixelAt(pixels, width, 4, 16), "the bar is not the clear colour");

            // A tall viewport: the bars are above and below.
            var tall = RenderView(rig.World, renderers, 32, 64);
            AssertClose(film, PixelAt(tall, 32, 4, 20), "the picture of a tall viewport");
            AssertClose(Color.Black, PixelAt(tall, 32, 16, 4), "the top bar");
            AssertClose(Color.Black, PixelAt(tall, 32, 16, 60), "the bottom bar");

            // The same proportions: no bar, the picture covers the viewport.
            var square = RenderView(rig.World, renderers, 32, 32);
            AssertClose(film, PixelAt(square, 32, 1, 1), "the corner of a viewport of the film's proportions");
            AssertClose(film, PixelAt(square, 32, 30, 30), "the opposite corner");
        });
    }

    [GpuFact]
    public void TheBackground_StaysVisible_WhenTheCameraLooksAwayFromTheEntity()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var entity = rig.AddBackground(position: new Vector3(0f, 0f, 1f));
            var film = rig.FirstPicture(entity);
            var renderers = new IViewFlushableRenderer[] { rig.Background };

            // The camera at z = 10 looks towards +z: the box of the entity, at z = 1, is behind it and out of the frustum.
            var away = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, 20f), Vector3.Up);
            var frustum = new BoundingFrustum(away * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 1f, 0.1f, 100f));
            Assert.False(frustum.Intersects(entity.GetBoundingBox()));

            var pixels = RenderView(rig.World, renderers, 32, 32, away);

            AssertClose(film, PixelAt(pixels, 32, 16, 16), "the background with the camera looking away");
        });
    }

    // ---- Linear colour pipeline ----

    [GpuFact]
    public void InTheLinearPipeline_ABackgroundPixel_IsTheOneOfTheSpriteFilm_WithinTwoLevels()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var linear = new ResolvedEnvironmentSettings { LinearColorActive = true };
            var legacy = new ResolvedEnvironmentSettings();

            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var film = rig.FirstPicture(entity);
            var background = new IViewFlushableRenderer[] { rig.Background };
            var backgroundPixels = RenderView(rig.World, background, 16, 16, environment: linear);
            var legacyPixels = RenderView(rig.World, background, 16, 16, environment: legacy);

            // The same film as a sprite, drawn by the sprite renderer in the same linear frame, 1:1 on a 16 x 16 target.
            rig.Harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            using var target = new RenderTarget2D(device, 16, 16, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, ClearColor, 1f, 0);
            var texture = Video(entity).Texture!;
            rig.Harness.Renderer.DrawSprite(texture, texture.Bounds, new Point(8, 8), Vector2.Zero, 0f, Vector2.One, Color.White, 0f,
                SpriteEffects.None, ignoresDepth: true);
            var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
            var projection = Matrix.CreateOrthographic(16, 16, 0.1f, 100f);
            var spriteFrame = new RenderFrame(view, projection, new Vector3(0f, 0f, 10f), new Rectangle(0, 0, 16, 16), in linear, null);
            rig.Harness.Renderer.Flush(in spriteFrame);
            device.SetRenderTargets(previousTargets);
            var spritePixels = new byte[16 * 16 * 4];
            target.GetData(spritePixels);

            var expected = PixelAt(spritePixels, 16, 8, 8);
            AssertClose(expected, PixelAt(backgroundPixels, 16, 8, 8), "background against sprite, centre");
            AssertClose(expected, PixelAt(backgroundPixels, 16, 1, 14), "background against sprite, corner");
            // The decoding really happened: the same picture without the linear colour pipeline is another colour.
            AssertClose(film, PixelAt(legacyPixels, 16, 8, 8), "legacy pipeline keeps the stored colour");
            AssertFar(film, expected, "the linear pipeline decodes the colour");
        });
    }

    [Fact]
    public void TheBackgroundRenderer_IsFlushedInTheScenePhase_OfTheLinearPipeline()
    {
        // DefaultViewPipeline.RenderScene skips only the post-tonemap renderers; the background is drawn in the HDR scene target.
        Assert.False(typeof(IPostTonemapRenderer).IsAssignableFrom(typeof(ViewBackgroundRendererComponent)));
    }

    // ---- Views ----

    [GpuFact]
    public void AViewOfAnotherWorld_HasNoBackground_AndTwoViewsOfTheSameWorldHaveIt()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var film = rig.FirstPicture(entity);
            var otherWorld = rig.Harness.NewWorld("OtherWorld");
            var renderers = new IViewFlushableRenderer[] { rig.Background };

            var first = RenderView(rig.World, renderers, 32, 32);
            var other = RenderView(otherWorld, renderers, 32, 32);
            var second = RenderView(rig.World, renderers, 32, 32);

            AssertClose(film, PixelAt(first, 32, 16, 16), "first view of the world");
            AssertClose(ClearColor, PixelAt(other, 32, 16, 16), "a view of another world shows no background", 0);
            AssertClose(film, PixelAt(second, 32, 16, 16), "second view of the world");
        });
    }

    [GpuFact]
    public void AHiddenRenderGroup_DrawsNoBackground_UntilItIsShown()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var renderers = new IViewFlushableRenderer[] { rig.Background };
            Entity entity = rig.AddBackground();
            entity.AddComponent(new RenderGroupComponent { Group = "sky" });
            Color film = rig.FirstPicture(entity);

            RenderGroupHideHandle hide = rig.World.RuntimeSystems.RenderGroups.Hide("sky");
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "hidden", 0);

            rig.World.RuntimeSystems.RenderGroups.Show(hide);
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "shown");
        });
    }

    [GpuFact]
    public void AHiddenEntity_ADetachedFilm_AndAClearedWorld_DrawNoBackgroundFromTheNextImage()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var renderers = new IViewFlushableRenderer[] { rig.Background };

            var hidden = rig.AddBackground();
            var film = rig.FirstPicture(hidden);
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "visible");
            hidden.IsVisible = false;
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "hidden", 0);
            hidden.IsVisible = true;
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "visible again");

            Video(hidden).Detach();
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "detached", 0);

            var cleared = rig.AddBackground();
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "a new film");
            rig.World.ClearEntities(true);
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "world cleared", 0);
            Assert.NotNull(cleared);
        });
    }

    [GpuFact]
    public void ADisabledEntity_ASleepingWorld_AndAHiddenParent_DrawNoBackground_AndTheBackgroundComesBackWithTheActivity()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var renderers = new IViewFlushableRenderer[] { rig.Background };

            var entity = rig.AddBackground();
            var film = rig.FirstPicture(entity);
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "active");

            entity.IsEnabled = false;
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "disabled", 0);
            entity.IsEnabled = true;
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "enabled again");

            EditorWorldSleepService.Sleep(rig.World);
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "world asleep", 0);
            EditorWorldSleepService.Wake(rig.World);
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "world awake");

            // Visibility is the one the entity inherits (ADR-0256): a hidden parent hides the background of its child.
            var parent = new Entity { Name = "Parent", RootComponent = new TransformComponent() };
            rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = parent }, parent);
            var child = new Entity { Name = "ChildFilm", RootComponent = new VideoSpriteComponent { VideoName = VideoName, Placement = VideoPlacement.ViewBackground } };
            parent.AddChild(child);
            child.IsVisible = true;
            entity.IsEnabled = false;
            AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "child of a visible parent");
            parent.IsVisible = false;
            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "child of a hidden parent", 0);
        });
    }

    [GpuFact]
    public void ASpriteFilm_DrawsNoBackground()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            rig.AddBackground(VideoPlacement.Sprite);
            var renderers = new IViewFlushableRenderer[] { rig.Background };

            AssertClose(ClearColor, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), "a film placed as a sprite", 0);
        });
    }

    [GpuFact]
    public void WithUpdatesOfAZeroTime_TheBackgroundStaysDrawn_WithTheSamePicture_OverSeveralFlushes()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var film = rig.FirstPicture(entity);
            var renderers = new IViewFlushableRenderer[] { rig.Background };
            Video(entity).Play();

            for (var i = 0; i < 3; i++)
            {
                entity.Update(0f);
                Assert.Equal(0, Video(entity).CurrentFrameIndex);
                AssertClose(film, PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16), $"flush {i}");
            }
        });
    }

    [GpuFact]
    public void ThePictureFollowsTheFilm()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var renderers = new IViewFlushableRenderer[] { rig.Background };
            var film = Video(entity);
            film.Play();
            var before = PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16);

            entity.Update(0.1f);
            Assert.Equal(1, film.CurrentFrameIndex);
            var after = PixelAt(RenderView(rig.World, renderers, 32, 32), 32, 16, 16);

            Assert.NotEqual(before, after);
        });
    }

    // ---- Sky of the environment ----

    [GpuFact]
    public void ASkyOfTheEnvironment_IsNotDrawnOverTheBackground_AndIsDrawnWithoutOne()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var rig = new Rig(path);
            var meshRenderer = new StaticMeshRendererComponent(game) { ViewBackgroundRenderer = rig.Background };
            using var cube = new TextureCube(device, 4, false, SurfaceFormat.Color);
            var skyColor = new Color(30, 170, 60, 255);
            var face = new Color[16];
            Array.Fill(face, skyColor);
            foreach (var cubeFace in Enum.GetValues<CubeMapFace>())
            {
                cube.SetData(cubeFace, face);
            }

            var environment = new ResolvedEnvironmentSettings
            {
                BackgroundMode = EnvironmentBackgroundMode.Environment,
                BackgroundCubemap = cube,
            };
            var renderers = new IViewFlushableRenderer[] { rig.Background, meshRenderer };

            try
            {
                // Without a video background the sky is drawn, as before.
                var withoutVideo = PixelAt(RenderView(rig.World, renderers, 32, 32, environment: environment), 32, 16, 16);
                AssertFar(ClearColor, withoutVideo, "the sky covers the clear colour");

                var entity = rig.AddBackground();
                var film = rig.FirstPicture(entity);
                AssertFar(film, withoutVideo, "the sky is not the colour of the film");

                var withVideo = RenderView(rig.World, renderers, 32, 32, environment: environment);
                AssertClose(film, PixelAt(withVideo, 32, 16, 16), "the film is visible, not the sky");
                AssertClose(film, PixelAt(withVideo, 32, 2, 29), "the film is visible, not the sky, at a corner");

                // The background gone, the sky is back.
                Video(entity).Detach();
                var again = PixelAt(RenderView(rig.World, renderers, 32, 32, environment: environment), 32, 16, 16);
                AssertClose(withoutVideo, again, "the sky is drawn again", 0);
            }
            finally
            {
                game.Components.Remove(meshRenderer);
                meshRenderer.Dispose();
            }
        });
    }

    // ---- Frame notice ----

    [GpuFact]
    public void FrameChanged_IsRaisedByPlayAndByTheUpdatesThatChangeThePicture_AndNotByTheOthers()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var film = Video(entity);
            var frames = new List<int>();
            void OnFrameChanged(int frame) => frames.Add(frame);
            film.FrameChanged += OnFrameChanged;

            film.Play();
            Assert.Equal(new[] { 0 }, frames);

            entity.Update(0.1f);
            Assert.Equal(new[] { 0, 1 }, frames);

            entity.Update(0.01f);
            Assert.Equal(new[] { 0, 1 }, frames);

            entity.Update(0f);
            Assert.Equal(new[] { 0, 1 }, frames);

            entity.Update(0.1f);
            Assert.Equal(new[] { 0, 1, 2 }, frames);

            // The film ends on the picture it already shows: no change, but it ended.
            entity.Update(0.2f);
            Assert.True(film.IsEnded);
            Assert.Equal(new[] { 0, 1, 2 }, frames);

            // Playing a finished film again puts the first picture back in the same call.
            film.Play();
            Assert.Equal(new[] { 0, 1, 2, 0 }, frames);

            // Playing it again while it shows the first picture still raises the notice.
            film.Play();
            Assert.Equal(new[] { 0, 1, 2, 0, 0 }, frames);

            film.FrameChanged -= OnFrameChanged;
            entity.Update(0.1f);
            Assert.Equal(5, frames.Count);
        });
    }

    [GpuFact]
    public void FrameChanged_WhenTheFilmEndsOnALateJump_ReportsTheLastPicture()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            var film = Video(entity);
            film.Play();
            var frames = new List<int>();
            film.FrameChanged += frames.Add;

            entity.Update(5f);

            Assert.True(film.IsEnded);
            Assert.Equal(new[] { 2 }, frames);
            Assert.Equal(2, film.CurrentFrameIndex);
        });
    }

    // ---- Allocation ----

    [GpuFact]
    public void TheSubmissionAndTheFlush_DoNotAllocate()
    {
        var path = NewVideo();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var rig = new Rig(path);
            var entity = rig.AddBackground();
            using var target = new RenderTarget2D(device, 64, 32, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            var frame = new RenderFrame(Matrix.Identity, Matrix.Identity, Vector3.Zero, new Rectangle(0, 0, 64, 32));
            var film = Video(entity);

            // Warm up: the effect's first apply and the first draw build what they keep.
            for (var i = 0; i < 3; i++)
            {
                Assert.True(film.TrySubmitBackground(rig.Background));
                rig.Background.Flush(in frame);
            }

            var before = AllocationWindow.Start();
            for (var i = 0; i < 20; i++)
            {
                film.TrySubmitBackground(rig.Background);
                rig.Background.Flush(in frame);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            device.SetRenderTargets(previousTargets);

            Assert.True(rig.Background.DrewBackground);
            Assert.Equal(0, allocated);
        });
    }
}
