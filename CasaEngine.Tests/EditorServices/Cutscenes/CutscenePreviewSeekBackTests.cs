using System.Reflection;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

#nullable enable

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>What an action changed is as the world asset says when the playhead of the preview goes back before that action.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutscenePreviewSeekBackTests
{
    private const float ActionSeconds = 0.5f;

    /// <summary>The image held on a texture flipbook (ADR-0648).</summary>
    [Fact]
    public void AHeldImage_IsReleased_ThenHeldAgainWhenThePlayheadComesBack()
    {
        using CutscenePreviewSession session = Open(CreateActor);
        CutsceneAsset asset = CutsceneWith(new SetTextureFlipbookCutsceneActionData { EntityName = "Actor", Texture = "Eyes", Image = "closed" });

        Assert.Equal("closed", ImageAt(0.8));
        Assert.Null(ImageAt(0.2));
        Assert.Equal("closed", ImageAt(0.8));

        string? ImageAt(double seconds) => ((SkinnedMeshComponent)EntityAt(session, asset, seconds).RootComponent!).GetTextureFlipbookImage(0);
    }

    /// <summary>The speed of a parallax layer and how far it has scrolled (ADR-0612).</summary>
    [Fact]
    public void AScrolledLayer_HasTheSpeedOfItsFile_AndThePlaceOfThatTime()
    {
        using CutscenePreviewSession session = Open(CreateLayer);
        CutsceneAsset asset = CutsceneWith(new ScrollLayerCutsceneActionData { EntityName = "Sky", Speed = new Vector2(10f, 0f) });

        AssertLayerAt(0.8, 10f, 0.5f + 0.3f * 10f);
        AssertLayerAt(0.2, 1f, 0.2f);
        AssertLayerAt(0.8, 10f, 0.5f + 0.3f * 10f);

        void AssertLayerAt(double seconds, float speed, float scroll)
        {
            var layer = EntityAt(session, asset, seconds).GetComponent<ParallaxLayerComponent>()!;
            Assert.Equal(new Vector2(speed, 0f), layer.ScrollSpeed);

            // Within two steps of the preview.
            Assert.Equal(scroll, layer.Scroll.X, 2f * speed * (float)CutscenePreviewTransport.StepSeconds);
        }
    }

    /// <summary>A smooth, eased path oriented along itself (ADR-0638).</summary>
    [Fact]
    public void ASmoothPath_SoughtBackThenPlayedAgain_GivesTheSamePose()
    {
        using CutscenePreviewSession session = Open(CreateLayer);
        var action = new FollowPathCutsceneActionData
        {
            EntityName = "Sky",
            Shape = FollowPathShape.Smooth,
            Ease = FollowPathEase.InOut,
            TurnSeconds = 0.2f,
            Orient = FollowPathOrientation.Path,
            Points =
            {
                new FollowPathPoint { Time = 0f, Position = Vector3.Zero },
                new FollowPathPoint { Time = 0.4f, Position = new Vector3(2f, 0f, 0f) },
                new FollowPathPoint { Time = 0.8f, Position = new Vector3(2f, 0f, -3f) },
            },
        };
        CutsceneAsset asset = CutsceneWith(action);

        (Vector3 position, Quaternion orientation) = PoseAt(1.0);
        Assert.NotEqual(Vector3.Zero, position);
        Assert.Equal(Vector3.Zero, PoseAt(0.2).Position);
        (Vector3 again, Quaternion turnedAgain) = PoseAt(1.0);

        Assert.Equal(position, again);
        Assert.Equal(orientation, turnedAgain);

        (Vector3 Position, Quaternion Orientation) PoseAt(double seconds)
        {
            SceneComponent root = EntityAt(session, asset, seconds).RootComponent!;
            return (root.Position, root.Orientation);
        }
    }

    private static Entity CreateActor()
    {
        var mesh = new SkinnedMeshComponent();
        mesh.AddTextureFlipbook(new SkinnedMeshTextureFlipbook(
            "Eyes", new Rectangle(0, 0, 4, 4), Array.Empty<TextureFlipbookFrame>(),
            images: new TextureFlipbookImage[] { new("closed", new Point(4, 0)) }));
        return new Entity { Name = "Actor", RootComponent = mesh };
    }

    private static Entity CreateLayer()
    {
        var entity = new Entity { Name = "Sky", RootComponent = new StaticSpriteComponent() };
        entity.AddComponent(new ParallaxLayerComponent { ScrollSpeed = new Vector2(1f, 0f) });
        return entity;
    }

    private static CutsceneAsset CutsceneWith(CutsceneActionData action) => new()
    {
        RootAction = new SequenceCutsceneActionData
        {
            Actions = { new WaitCutsceneActionData { Seconds = ActionSeconds }, action, new WaitCutsceneActionData { Seconds = 1f } },
        },
    };

    // A preview whose world, read again at each launch, holds one new entity.
    private static CutscenePreviewSession Open(Func<Entity> createEntity)
    {
        Guid worldId = Guid.NewGuid();
        HostedEditorGameAdapter runtime = CutscenePreviewRandomSeedTests.CreateRuntime();
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new GameManager(runtime));
        runtime.AssetContentManager.RuntimeContext = new EngineRuntimeContext(
            null, Path.GetTempPath(), id => id == worldId ? new AssetInfo(id) { Name = "preview", FileName = "preview.world" } : null);
        runtime.AssetContentManager.RegisterAssetLoader(typeof(World), new WorldLoader(createEntity));
        var session = new CutscenePreviewSession(runtime);
        Assert.True(session.SetWorld(worldId), session.Error);
        return session;
    }

    private static Entity EntityAt(CutscenePreviewSession session, CutsceneAsset asset, double seconds)
    {
        Assert.True(session.Seek(asset, seconds), session.Error);
        double reached = seconds - CutscenePreviewTransport.StepSeconds / 2.0;
        for (int frame = 0; frame < 600 && session.ElapsedSeconds < reached; frame++)
        {
            session.Tick(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(CutscenePreviewTransport.StepSeconds)));
        }

        Assert.InRange(session.ElapsedSeconds, reached, seconds + CutscenePreviewTransport.StepSeconds);
        return Assert.Single(session.World!.Entities);
    }

    private sealed class WorldLoader(Func<Entity> createEntity) : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var world = new World();
            world.AddEntity(createEntity());
            return world;
        }

        public bool IsFileSupported(string fileName) => true;
    }
}
