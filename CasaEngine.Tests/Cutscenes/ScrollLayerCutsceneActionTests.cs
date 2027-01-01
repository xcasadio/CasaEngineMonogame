using System.Linq;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The ScrollLayer cutscene action (ADR-0612 D7): file, validation, play, clock of the game, editor.</summary>
public sealed class ScrollLayerCutsceneActionTests
{
    private const string Valid = """{"type":"ScrollLayer","entity":"sky","speed":{"x":4,"y":-2.5},"duration":1.5}""";

    [Fact]
    public void TheAction_IsReadAndWrittenBack()
    {
        var action = Assert.IsType<ScrollLayerCutsceneActionData>(Load(JObject.Parse(Valid)).RootAction);
        Assert.Equal("sky", action.EntityName);
        Assert.Equal(new Vector2(4f, -2.5f), action.Speed);
        Assert.Equal(1.5f, action.Duration);

        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        Assert.True(JToken.DeepEquals(JToken.Parse("""{"type":"ScrollLayer","entity":"sky","speed":{"x":4.0,"y":-2.5},"duration":1.5}"""), node["root_action"]),
            node["root_action"]!.ToString());
    }

    [Fact]
    public void WithoutADuration_TheSpeedChangesAtOnce()
    {
        JObject node = JObject.Parse(Valid);
        node.Remove("duration");

        Assert.Empty(Validate(node));
        Assert.Equal(0f, ((ScrollLayerCutsceneActionData)Load(node).RootAction).Duration);
    }

    [Theory]
    [InlineData("entity", null, "ScrollLayer.entity is required.")]
    [InlineData("speed", null, "ScrollLayer.speed is required.")]
    [InlineData("speed", "3", "ScrollLayer.speed must be")]
    [InlineData("speed", """{"x":1}""", "ScrollLayer.speed must be")]
    [InlineData("speed", """{"x":1,"y":"2"}""", "ScrollLayer.speed must be")]
    [InlineData("duration", "-0.1", "ScrollLayer.duration must be greater than or equal to zero.")]
    [InlineData("duration", "\"1\"", "ScrollLayer.duration must be")]
    public void AnInvalidField_IsRefused(string key, string value, string message)
    {
        JObject node = JObject.Parse(Valid);
        Assert.Empty(Validate(node));
        if (value == null)
        {
            node.Remove(key);
        }
        else
        {
            node[key] = JToken.Parse(value);
        }

        Assert.StartsWith(message, Assert.Single(Validate(node)).Message);
    }

    [Fact]
    public void TheAction_StartsTheChange_AndTheSequenceGoesOn()
    {
        var (world, layer) = CreateWorld();
        layer.ScrollSpeed = new Vector2(20f, 0f);

        world.CutsceneDirector.Play(Asset(new ScrollLayerCutsceneActionData { EntityName = "sky", Speed = new Vector2(4f, 0f), Duration = 2f }));
        Step(world, 1);

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        layer.Update(1f);
        Assert.Equal(new Vector2(12f, 0f), layer.ScrollSpeed);
        layer.Update(5f);
        Assert.Equal(new Vector2(4f, 0f), layer.ScrollSpeed);
    }

    [Fact]
    public void ARole_NamesTheEntity()
    {
        var (world, layer) = CreateWorld();
        CutsceneAsset asset = Asset(new ScrollLayerCutsceneActionData { EntityName = "$backdrop", Speed = new Vector2(4f, 1f) });
        asset.Roles.Add("backdrop");

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["backdrop"] = layer.Owner });
        Step(world, 1);

        Assert.Equal(new Vector2(4f, 1f), layer.ScrollSpeed);
    }

    [Theory]
    [InlineData("ghost", "was not found")]
    [InlineData("plain", "has no ParallaxLayerComponent")]
    public void AnEntityWithoutLayer_FailsThePlayWithItsName(string name, string reason)
    {
        var (world, _) = CreateWorld();
        world.Entities.Add(new Entity { Name = "plain", RootComponent = new StaticSpriteComponent() });

        world.CutsceneDirector.Play(Asset(new ScrollLayerCutsceneActionData { EntityName = name, Speed = Vector2.One }));
        Step(world, 1);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains($"'{name}' {reason}", snapshot.ActiveActionStopReason);
    }

    [Fact]
    public void OnAClockDrivenByTheGame_AChangeAtOnceIsAccepted()
    {
        var (world, layer) = CreateWorld();
        CutsceneDirector manual = world.RuntimeSystems.CreateCutsceneDirector(60);

        manual.Play(Asset(new ScrollLayerCutsceneActionData { EntityName = "sky", Speed = new Vector2(4f, 1f) }));
        manual.Step();

        Assert.Equal(CutsceneRuntimeState.Completed, manual.GetDebugSnapshot().State);
        Assert.Equal(new Vector2(4f, 1f), layer.ScrollSpeed);
    }

    [Fact]
    public void AnEndlessLoopThatMayOnlyDrawThisAction_IsRefused()
    {
        JObject loop = JObject.Parse($$"""
            {"type":"Repeat","count":0,"actions":[{"type":"RandomChoice","actions":[{{Valid}},{"type":"Wait","seconds":1}]}]}
            """);
        Assert.Contains(Validate(loop), message => message.Message.Contains("RandomChoice"));

        loop["actions"]![0]!["actions"]![0]!.Remove();
        Assert.Empty(Validate(loop));
    }

    [Fact]
    public void TheEditor_DescribesTheAction()
    {
        var action = new ScrollLayerCutsceneActionData { EntityName = "sky", Speed = new Vector2(4f, -2.5f), Duration = 1.5f };
        Assert.Equal("ScrollLayer  sky → (4, -2.5) over 1.5 s", CutsceneActionSummary.Describe(action));

        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(Asset(action)).RootAction;
        Assert.Equal(["sky", "4, -2.5", "1.5"], node.Properties.Select(property => property.Value));

        CutsceneTimelineItem bar = Assert.Single(CutsceneTimelineProjection.Build(action).Items);
        Assert.Equal(1.5, bar.DurationSeconds);

        CutsceneActionProperty speed = CutsceneActionPropertyEditor.FindProperty(action, "speed")!;
        Assert.True(speed.TryParse("3, 0.5", out object value, out _));
        Assert.Equal(new Vector2(3f, 0.5f), value);
        Assert.False(speed.TryParse("3", out _, out string error));
        Assert.Contains("speed must be x, y", error);
    }

    private static (World World, ParallaxLayerComponent Layer) CreateWorld()
    {
        var world = new World();
        var layer = new ParallaxLayerComponent();
        var entity = new Entity { Name = "sky", RootComponent = new StaticSpriteComponent() };
        entity.AddComponent(layer);
        world.Entities.Add(entity);
        return (world, layer);
    }

    private static CutsceneAsset Asset(CutsceneActionData root) => new() { Name = "Sky", RootAction = root };

    private static void Step(World world, long update) => world.CoroutineManager.Update(new CoroutineUpdateContext(0.1f, 0.1f, 1f, update));

    private static CutsceneAsset Load(JObject action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = action });
        return asset;
    }

    private static IReadOnlyList<CutsceneValidationMessage> Validate(JObject action) => Load(action).Validate().Messages;
}
