using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>The settings of a parallax layer (ADR-0612 D1): defaults, persistence, copy, invalid values, setup problems.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParallaxLayerComponentTests : IDisposable
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private readonly CapturingLogger _logger = new();

    public ParallaxLayerComponentTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
    }

    [Fact]
    public void ByDefault_TheSpriteStaysWhereItIs()
    {
        var layer = new ParallaxLayerComponent();

        Assert.Equal(Vector2.One, layer.ViewShare);
        Assert.Equal(Vector2.Zero, layer.Offset);
        Assert.Equal(Vector2.Zero, layer.RepeatSize);
        Assert.Equal(Vector2.Zero, layer.ScrollSpeed);
        Assert.True(layer.IsNeutral);
    }

    [Fact]
    public void TheSettings_RoundTripThroughTheEditorWriter()
    {
        var entity = new Entity { Name = "sky", RootComponent = new StaticSpriteComponent() };
        entity.AddComponent(CreateChanged());
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var layerNode = (JObject)node["components"]![0]!;

        Assert.Equal(nameof(ParallaxLayerComponent), (string)layerNode["type"]!);
        Assert.Equal(0.3f, (float)layerNode["view_share"]!["x"]!);
        Assert.Equal(-7f, (float)layerNode["offset"]!["y"]!);
        Assert.Equal(64f, (float)layerNode["repeat_size"]!["x"]!);

        Assert.Equal(5f, (float)layerNode["scroll_speed"]!["x"]!);
        Assert.Null(layerNode["scroll"]);

        var loaded = new Entity();
        loaded.Load(node);
        AssertSame(CreateChanged(), Assert.Single(loaded.Components.OfType<ParallaxLayerComponent>()));
    }

    [Fact]
    public void Clone_KeepsTheSettings() => AssertSame(CreateChanged(), CreateChanged().Clone());

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void AValueThatIsNotFinite_IsRefused(float value)
    {
        ParallaxLayerComponent layer = CreateChanged();
        foreach (Vector2 invalid in new[] { new Vector2(value, 1f), new Vector2(1f, value) })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.ViewShare = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Offset = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.RepeatSize = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.ScrollSpeed = invalid);
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.StartScrollSpeed(invalid, 1f));
        }

        AssertSame(CreateChanged(), layer);
    }

    [Fact]
    public void ALayerAloneOnItsSprite_HasNoProblem()
    {
        var entity = new Entity { Name = "sky", RootComponent = new StaticSpriteComponent() };
        var layer = new ParallaxLayerComponent();
        Assert.Null(layer.FindSetupProblem());
        entity.AddComponent(layer);
        entity.RootComponent.AddChildComponent(new TransformComponent());

        Assert.Null(layer.FindSetupProblem());
    }

    [Fact]
    public void ALayerThatCannotActAsItsSettingsSay_SaysWhy()
    {
        var neutralRoot = new Entity { Name = "group", RootComponent = new TransformComponent() };
        neutralRoot.RootComponent.AddChildComponent(new StaticSpriteComponent());
        Assert.Contains("root", ProblemOf(neutralRoot));

        Assert.Contains("root", ProblemOf(new Entity { Name = "empty" }));

        var childSprite = new Entity { Name = "child", RootComponent = new StaticSpriteComponent() };
        childSprite.RootComponent.AddChildComponent(new TransformComponent());
        childSprite.RootComponent.Children[0].AddChildComponent(new StaticSpriteComponent());
        Assert.Contains("another Static Sprite", ProblemOf(childSprite));

        var listedSprite = new Entity { Name = "listed", RootComponent = new StaticSpriteComponent() };
        listedSprite.AddComponent(new StaticSpriteComponent());
        Assert.Contains("another Static Sprite", ProblemOf(listedSprite));

        var twoLayers = new Entity { Name = "two", RootComponent = new StaticSpriteComponent() };
        twoLayers.AddComponent(new ParallaxLayerComponent());
        Assert.Contains("more than one", ProblemOf(twoLayers));

        static string ProblemOf(Entity entity)
        {
            var layer = new ParallaxLayerComponent();
            entity.AddComponent(layer);
            return layer.FindSetupProblem() ?? string.Empty;
        }
    }

    [Fact]
    public void AProblem_IsLoggedOnceWithTheNameOfTheEntity()
    {
        var world = new World();
        var entity = new Entity { Name = "group", RootComponent = new TransformComponent() };
        entity.AddComponent(new ParallaxLayerComponent());
        world.AddRuntimeEntityImmediate(entity);
        world.Update(0.1f);
        world.Update(0.1f);

        string warning = Assert.Single(_logger.Warnings, message => message.Contains(nameof(ParallaxLayerComponent)));
        Assert.Contains("'group'", warning);
    }

    private static ParallaxLayerComponent CreateChanged() => new()
    {
        ViewShare = new Vector2(0.3f, -0.5f),
        Offset = new Vector2(12f, -7f),
        RepeatSize = new Vector2(64f, 32f),
        ScrollSpeed = new Vector2(5f, -3f),
    };

    private static void AssertSame(ParallaxLayerComponent expected, ParallaxLayerComponent actual)
    {
        Assert.Equal(expected.ViewShare, actual.ViewShare);
        Assert.Equal(expected.Offset, actual.Offset);
        Assert.Equal(expected.RepeatSize, actual.RepeatSize);
        Assert.Equal(expected.ScrollSpeed, actual.ScrollSpeed);
    }
}
