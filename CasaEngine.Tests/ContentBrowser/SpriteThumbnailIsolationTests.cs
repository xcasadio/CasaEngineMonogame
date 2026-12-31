using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>Rendering a sprite thumbnail leaves the instance the world and the editor tools share as it is.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SpriteThumbnailIsolationTests : IDisposable
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string RelativeFile = "hero.sprite";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-thumbnail-isolation-" + Guid.NewGuid().ToString("N"));
    private readonly SpriteData _shared;
    private readonly Guid _id;

    public SpriteThumbnailIsolationTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        AssetCatalog.ClearInternal();

        _shared = new SpriteData { Name = "hero", FileName = RelativeFile };
        _id = _shared.Id;
        AssetCatalog.AddInternal(new AssetInfo(_id) { Name = "hero", FileName = RelativeFile });
        EditorAssetWriterService.SaveAsset(RelativeFile, _shared, EditorAssetSaveSource.SpriteEditorPanel);
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void AThumbnail_LeavesTheSharedSpriteInPlace_AndASaveStillUpdatesTheWorld()
    {
        var manager = new GameManagerHolder();
        manager.Runtime.AssetContentManager.Replace(_id, _shared);

        RenderThumbnail(manager.Runtime);

        using (var held = manager.Runtime.AssetContentManager.Acquire<SpriteData>(_id))
        {
            Assert.Same(_shared, held.Asset);
        }

        var metrics = manager.Runtime.ReloadSpriteAsset(_id, new SpriteData { Name = "hero", AssetId = _id });
        Assert.Equal(1, metrics.RefreshedStaticSpriteComponentCount);
    }

    // The renderer with everything that needs a graphics device left out: it loads the file of the sprite and hands it to
    // its own preview component, as it does in the editor, then reports that it has nothing to draw on.
    private void RenderThumbnail(HostedEditorGameAdapter runtime)
    {
        var device = (GraphicsDevice)RuntimeHelpers.GetUninitializedObject(typeof(GraphicsDevice));
        GC.SuppressFinalize(device);
        var renderer = new SpriteSceneThumbnailRenderer(device, 64, runtime);
        var driver = typeof(SpriteSceneThumbnailRenderer).GetField("_previewWorldDriver", Members)!.GetValue(renderer)!;
        driver.GetType().GetField("<World>k__BackingField", Members)!.SetValue(driver, new World());
        Set(renderer, "_previewSpriteComponent", new EditorSpritePreviewComponent());
        Set(renderer, "_renderView", RuntimeHelpers.GetUninitializedObject(typeof(RenderView)));

        renderer.Enqueue(Path.Combine(_directory, RelativeFile), 1);
        renderer.Update();

        Assert.True(renderer.TryDequeueCompleted(out var result));
        Assert.False(result.Succeeded);
    }

    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, Members)!.SetValue(target, value);

    // An editor runtime without a device: the content manager and a current world that draws the shared sprite.
    private sealed class GameManagerHolder
    {
        public HostedEditorGameAdapter Runtime { get; } =
            (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));

        public GameManagerHolder()
        {
            GC.SuppressFinalize(Runtime);
            var gameManager = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview).Manager;
            var world = new World();
            var entity = new Entity { Name = "hero" };
            entity.RootComponent = new StaticSpriteComponent();
            world.Entities.Add(entity);
            var component = (StaticSpriteComponent)entity.RootComponent;
            component.ReloadSpriteAsset(Guid.Empty, new SpriteData { Name = "hero" });
            typeof(GameManager).GetField("_currentWorld", Members)!.SetValue(gameManager, world);
            typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", Members)!.SetValue(Runtime, gameManager);
            typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", Members)!.SetValue(Runtime, new AssetContentManager());
        }
    }
}
