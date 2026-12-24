using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// What the world video component queues for its draw order (ADR-0131): the entry carries the order, and an order of 0
/// leaves the entry as before. The asset catalogue is global state: these tests share the single-threaded GPU collection.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VideoSpriteComponentDrawOrderGpuTests : IDisposable
{
    private static readonly Guid VideoId = Guid.Parse("d3000000-0000-4000-8000-000000000001");
    private const string VideoName = "order-film";

    private readonly List<string> _files = new();

    public VideoSpriteComponentDrawOrderGpuTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(VideoId) { Name = VideoName, FileName = "order-film.mdecvideo", AssetType = "mdecvideo" });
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

    private static Entity VideoEntity(int drawOrder, float z)
    {
        var component = new VideoSpriteComponent { VideoName = VideoName, LocalPosition = new Vector3(0f, 0f, z), DrawOrder = drawOrder };
        return new Entity { Name = "Film", RootComponent = component };
    }

    // The frames are flat colours: a mirrored video covers the pixels of the ordinary one.
    [GpuTheory]
    [InlineData(0)]
    [InlineData(5)]
    public void Draw_UnderAMirror_ShowsThePictureAsWithout(int drawOrder)
    {
        var path = WorldVideoTestFiles.Write(3, 10, 1);
        _files.Add(path);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var reference = Render(path, drawOrder, new Vector3(1f, 1f, 1f));
            Assert.Equal(WorldVideoTestFiles.Size * WorldVideoTestFiles.Size, reference.Count(pixel => pixel != Color.Magenta));

            foreach (var (x, y) in new[] { (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                Assert.Equal(reference, Render(path, drawOrder, new Vector3(x, y, 1f)));
            }
        });
    }

    // One world unit per pixel, the world origin in the middle of the target, cleared in magenta.
    private static Color[] Render(string path, int drawOrder, Vector3 scale)
    {
        const int targetSize = 64;
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        var harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(path), device);
        harness.PrepareRendering(GpuDeviceHost.Instance.Game);
        var entity = VideoEntity(drawOrder, 0f);
        entity.RootComponent.LocalScale = scale;
        harness.AddToWorld(entity);
        entity.IsVisible = true;

        var camera = new Camera2dComponent();
        camera.CentreOn(Vector3.Zero);
        _ = new Entity { RootComponent = camera };
        camera.FarPlane = 1000f;
        camera.NearPlane = 1f;
        camera.OnScreenResized(targetSize, targetSize);
        var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, targetSize, targetSize));

        using var target = new RenderTarget2D(device, targetSize, targetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        device.SetRenderTarget(target);
        device.Clear(Color.Magenta);
        harness.World.SetCurrentRenderFrame(frame);
        entity.Draw(0f);
        Assert.False(harness.Renderer.SubmissionTwoSided);
        harness.Renderer.Flush(frame);
        device.SetRenderTarget(null);

        var pixels = new Color[targetSize * targetSize];
        target.GetData(pixels);
        return pixels;
    }

    [GpuTheory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-8)]
    public void Draw_QueuesAnEntryThatCarriesTheDrawOrder_WithoutKeyAndIgnoringDepth(int drawOrder)
    {
        var path = WorldVideoTestFiles.Write(3, 10, 1);
        _files.Add(path);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(path), GpuDeviceHost.Instance.GraphicsDevice);
            var entity = VideoEntity(drawOrder, 3f);
            harness.AddToWorld(entity);
            entity.IsVisible = true;

            entity.Draw(0f);

            var entry = Assert.Single(harness.Queue)!;
            Assert.Equal(drawOrder, (int)WorldVideoHarness.Field(entry, "DrawOrder"));
            Assert.False((bool)WorldVideoHarness.Field(entry, "HasSortKey"));
            Assert.True((bool)WorldVideoHarness.Field(entry, "IgnoresDepth"));
        });
    }
}
