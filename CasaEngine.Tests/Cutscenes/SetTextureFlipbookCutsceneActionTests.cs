using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

#nullable enable

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The SetTextureFlipbook cutscene action (ADR-0648), without a graphics device.</summary>
public sealed class SetTextureFlipbookCutsceneActionTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void SaveLoad_RoundTripsAnImageAndAPlay()
    {
        foreach (var action in new[] { Show("$actor", "closed"), Resume("$actor") })
        {
            var node = new JObject();
            CutsceneAssetJsonWriter.Save(new CutsceneAsset { Roles = { "actor" }, RootAction = action }, node);
            var loaded = new CutsceneAsset();
            CutsceneAssetJsonSerializer.Load(loaded, node);

            var root = (JObject)node["root_action"]!;
            Assert.Equal(["type", "entity", "texture", action.Play ? "play" : "image"], root.Properties().Select(property => property.Name).ToArray());
            var back = Assert.IsType<SetTextureFlipbookCutsceneActionData>(loaded.RootAction);
            Assert.Equal("$actor", back.EntityName);
            Assert.Equal("Eyes", back.Texture);
            Assert.Equal(action.Image, back.Image);
            Assert.Equal(action.Play, back.Play);
            Assert.True(loaded.Validate().IsValid);
            Assert.Equal("$actor", CutsceneRoles.GetEntityReference(back));
        }
    }

    [Theory]
    [InlineData("""{ "type": "SetTextureFlipbook", "texture": "Eyes", "play": true }""", "SetTextureFlipbook.entity is required.")]
    [InlineData("""{ "type": "SetTextureFlipbook", "entity": "Actor", "play": true }""", "SetTextureFlipbook.texture is required.")]
    [InlineData("""{ "type": "SetTextureFlipbook", "entity": "Actor", "texture": "Eyes" }""", "SetTextureFlipbook needs an image, or play true.")]
    [InlineData("""{ "type": "SetTextureFlipbook", "entity": "Actor", "texture": "Eyes", "play": false }""", "SetTextureFlipbook needs an image, or play true.")]
    [InlineData("""{ "type": "SetTextureFlipbook", "entity": "Actor", "texture": "Eyes", "image": "a", "play": true }""", "SetTextureFlipbook names an image or plays, not both.")]
    [InlineData("""{ "type": "SetTextureFlipbook", "entity": "Actor", "texture": "Eyes", "play": "yes" }""", "SetTextureFlipbook.play must be")]
    public void Validate_NamesWhatIsMissingOrWrong(string json, string message)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);

        Assert.StartsWith(message, Assert.Single(asset.Validate().Messages).Message);
    }

    [Fact]
    public void AShownImage_IsHeld_AndTheNextActionRunsInTheSameUpdate()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        Play(world, new SequenceCutsceneActionData { Actions = { Show("Actor", "closed"), Resume("Actor"), Show("Actor", "wide") } });

        Assert.Equal("wide", mesh.GetTextureFlipbookImage(0));
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ARole_ChangesTheBoundEntityOnly_AndPlayResumesTheSequence()
    {
        World world = new();
        SkinnedMeshComponent bound = AddActor(world, "Actor");
        SkinnedMeshComponent other = AddActor(world, "Other");
        bound.ShowTextureFlipbookImage(0, "closed");
        other.ShowTextureFlipbookImage(0, "closed");
        var asset = new CutsceneAsset { Roles = { "actor" }, RootAction = Resume("$actor") };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = bound.Owner! });
        Start(world);

        Assert.Null(bound.GetTextureFlipbookImage(0));
        Assert.Equal("closed", other.GetTextureFlipbookImage(0));
    }

    [Theory]
    [InlineData("Nobody", "Eyes", "closed", "entity 'Nobody'")]
    [InlineData("Actor", "Nose", "closed", "texture flipbook of texture 'Nose'")]
    [InlineData("Actor", "Eyes", "angry", "has no image 'angry'")]
    public void AnUnknownEntityFlipbookOrImage_FailsThePlayNamingIt_AndChangesNothing(string entity, string texture, string image, string expected)
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        Play(world, new SetTextureFlipbookCutsceneActionData { EntityName = entity, Texture = texture, Image = image });

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains(expected, snapshot.ActiveActionStopReason);
        Assert.Null(mesh.GetTextureFlipbookImage(0));
    }

    [Fact]
    public void AStoppedPlay_LeavesTheImage()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");

        Play(world, new SequenceCutsceneActionData { Actions = { Show("Actor", "closed"), new WaitCutsceneActionData { Seconds = 10f }, Resume("Actor") } });
        Tick(world);
        world.CutsceneDirector.Stop();
        Tick(world);

        Assert.Equal("closed", mesh.GetTextureFlipbookImage(0));
    }

    [Fact]
    public void AnEndlessRepeat_WhoseLapCanPickTheActionAlone_IsRefused()
    {
        var choice = new RandomChoiceCutsceneActionData();
        choice.Actions.Add(Show("Actor", "closed"));
        choice.Actions.Add(new WaitCutsceneActionData { Seconds = 1f });
        var asset = new CutsceneAsset { RootAction = new RepeatCutsceneActionData { Count = 0, Actions = { choice } } };

        Assert.StartsWith("Repeat has no end", Assert.Single(asset.Validate().Messages).Message);
    }

    [Fact]
    public void AGameDrivenClock_PlaysTheAction_AndTheLastOfTwoPlaysWins()
    {
        World world = new();
        SkinnedMeshComponent mesh = AddActor(world, "Actor");
        CutsceneDirector manual = world.RuntimeSystems.CreateCutsceneDirector(60);

        Play(world, Show("Actor", "closed"));
        manual.Play(new CutsceneAsset { RootAction = Show("Actor", "wide") });
        manual.Step();

        Assert.Equal(CutsceneRuntimeState.Completed, manual.GetDebugSnapshot().State);
        Assert.Equal("wide", mesh.GetTextureFlipbookImage(0));
    }

    [Fact]
    public void TheEditor_ListsTheActionAndItsFields_AndShowsItOnTheRowOfTheEntity()
    {
        var action = Show("Actor", "closed");

        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == "SetTextureFlipbook" && kind.Category == CutsceneActionCatalog.AnimationCategory);
        Assert.Equal(["entity", "texture", "image", "play"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
        Assert.Equal("SetTextureFlipbook  Actor Eyes → closed", CutsceneActionSummary.Describe(action));
        Assert.Equal("SetTextureFlipbook  Actor Eyes → play", CutsceneActionSummary.Describe(Resume("Actor")));
        Assert.Equal(0d, Assert.Single(CutsceneTimelineProjection.Build(action).Items).DurationSeconds);
    }

    [Fact]
    public void TheEditor_OffersTheFlipbooksAndTheImagesOfThePreviewEntity()
    {
        World world = new();
        AddActor(world, "Actor");
        var action = Show("Actor", "closed");
        var names = new List<string>();

        CutsceneTextureFlipbookChoices.Collect(world, CutscenePreviewBinding.None, action, CutsceneActionPropertyEditor.FindProperty(action, "texture")!, names);
        Assert.Equal(["Eyes"], names);

        names.Clear();
        CutsceneTextureFlipbookChoices.Collect(world, CutscenePreviewBinding.None, action, CutsceneActionPropertyEditor.FindProperty(action, "image")!, names);
        Assert.Equal(["closed", "wide"], names);
    }

    private static SetTextureFlipbookCutsceneActionData Show(string entity, string image)
        => new() { EntityName = entity, Texture = "Eyes", Image = image };

    private static SetTextureFlipbookCutsceneActionData Resume(string entity)
        => new() { EntityName = entity, Texture = "Eyes", Play = true };

    private static SkinnedMeshComponent AddActor(World world, string name)
    {
        var mesh = new SkinnedMeshComponent();
        mesh.AddTextureFlipbook(new SkinnedMeshTextureFlipbook(
            "Eyes",
            new Rectangle(0, 0, 4, 4),
            Array.Empty<TextureFlipbookFrame>(),
            images: new TextureFlipbookImage[] { new("closed", new Point(4, 0)), new("wide", new Point(8, 0)) }));
        world.Entities.Add(new Entity { Name = name, RootComponent = mesh });
        return mesh;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private void Play(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(new CutsceneAsset { RootAction = action });
        Start(world);
    }

    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private void Tick(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(Step, _frame));
    }
}
