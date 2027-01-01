using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// ADR-0272: a video component hides its own entity when it enters a world (ADR-0130), and the editor gives the flags back
/// after that entry (ADR-0252). A film hidden this way stays hidden through a delete, its undo and a move; a film that was
/// visible comes back visible. Over the real player.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VideoSpriteEditorFlagsGpuTests : IDisposable
{
    private static readonly Guid VideoId = Guid.Parse("d6000000-0000-4000-8000-000000000002");
    private const string VideoName = "editor-flags-film";

    private readonly string _path = WorldVideoTestFiles.Write(5, 10, 1);

    public VideoSpriteEditorFlagsGpuTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(VideoId) { Name = VideoName, FileName = "editor-flags-film.mdecvideo", AssetType = "mdecvideo" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        try
        {
            File.Delete(_path);
        }
        catch (IOException)
        {
            // Left to the system.
        }
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFilm_KeepsItsVisibilityThroughADeleteItsUndoAndAMove(bool madeVisible)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var harness = new WorldVideoHarness(new WorldVideoTestFiles.Loader(_path), GpuDeviceHost.Instance.GraphicsDevice);
            var holder = new Entity { Name = "Holder", RootComponent = new TransformComponent() };
            var film = new Entity { Name = "Film", RootComponent = new VideoSpriteComponent { VideoName = VideoName } };
            EditorWorldEditingService.EnterWorld(harness.World, holder, null);
            var placement = new EntityWorldPlacement(film, null);
            placement.Enter(harness.World);
            Assert.False(film.IsVisible);
            film.IsVisible = madeVisible;

            placement.Leave(harness.World);
            placement.Enter(harness.World);
            Assert.Equal(madeVisible, film.IsVisible);

            var flags = EditorWorldEditingService.LeaveWorld(harness.World, film);
            EditorWorldEditingService.EnterWorld(harness.World, film, holder, flags);
            Assert.Equal(madeVisible, film.IsVisible);
        });
    }
}
