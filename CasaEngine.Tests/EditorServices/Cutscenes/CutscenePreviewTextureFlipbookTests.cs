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

/// <summary>The image a cutscene holds on a texture flipbook (ADR-0648), when the playhead of the preview moves.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutscenePreviewTextureFlipbookTests
{
    [Fact]
    public void SeekingBack_BeforeTheAction_HoldsNoImage_AndSeekingForwardHoldsItAgain()
    {
        Guid worldId = Guid.NewGuid();
        HostedEditorGameAdapter runtime = CutscenePreviewRandomSeedTests.CreateRuntime();
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new GameManager(runtime));
        runtime.AssetContentManager.RuntimeContext = new EngineRuntimeContext(
            null, Path.GetTempPath(), id => id == worldId ? new AssetInfo(id) { Name = "preview", FileName = "preview.world" } : null);
        runtime.AssetContentManager.RegisterAssetLoader(typeof(World), new WorldLoader());
        using var session = new CutscenePreviewSession(runtime);
        Assert.True(session.SetWorld(worldId), session.Error);
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData { Seconds = 0.5f },
                    new SetTextureFlipbookCutsceneActionData { EntityName = "Actor", Texture = "Eyes", Image = "closed" },
                    new WaitCutsceneActionData { Seconds = 1f },
                },
            },
        };

        Assert.True(session.Play(asset), session.Error);
        Assert.Equal("closed", ImageAt(0.8));
        Assert.Null(ImageAt(0.2));
        Assert.Equal("closed", ImageAt(0.8));

        string? ImageAt(double seconds)
        {
            Assert.True(session.Seek(asset, seconds), session.Error);
            double reached = seconds - CutscenePreviewTransport.StepSeconds / 2.0;
            for (int frame = 0; frame < 600 && session.ElapsedSeconds < reached; frame++)
            {
                session.Tick(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(CutscenePreviewTransport.StepSeconds)));
            }

            Assert.InRange(session.ElapsedSeconds, reached, seconds + CutscenePreviewTransport.StepSeconds);
            Entity actor = Assert.Single(session.World!.Entities, entity => entity.Name == "Actor");
            return ((SkinnedMeshComponent)actor.RootComponent!).GetTextureFlipbookImage(0);
        }
    }

    private sealed class WorldLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var mesh = new SkinnedMeshComponent();
            mesh.AddTextureFlipbook(new SkinnedMeshTextureFlipbook(
                "Eyes", new Rectangle(0, 0, 4, 4), Array.Empty<TextureFlipbookFrame>(),
                images: new TextureFlipbookImage[] { new("closed", new Point(4, 0)) }));
            var world = new World();
            world.AddEntity(new Entity { Name = "Actor", RootComponent = mesh });
            return world;
        }

        public bool IsFileSupported(string fileName) => true;
    }
}
