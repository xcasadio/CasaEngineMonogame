using CasaEngine.EditorServices;
using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>Format of <c>.directionalAnim2d</c>: round trip through the editor writer, and every set the loading refuses.</summary>
public sealed class DirectionalAnimation2dDataTests : IDisposable
{
    private static readonly Guid Front = new("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Side = new("10000000-0000-0000-0000-000000000002");
    private static readonly Guid SpriteId = new("10000000-0000-0000-0000-000000000003");
    private static readonly Guid Unknown = new("10000000-0000-0000-0000-0000000000ff");

    private readonly string _folder = Directory.CreateTempSubdirectory("directional-anim2d-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void RoundTrip_KeepsOrderAnglesAnimationsAndMirrors()
    {
        var source = new DirectionalAnimation2dData { Name = "walk" };
        for (var index = 0; index < 8; index++)
        {
            source.Directions.Add(new DirectionalAnimation2dDirection
            {
                AngleDegrees = (index * 45f + 90f) % 360f,
                AnimationId = index % 2 == 0 ? Front : Side,
                FlipX = index >= 5,
            });
        }

        var loaded = LoadThroughManager(Serialize(source));

        Assert.Equal(source.Id, loaded.Id);
        Assert.Equal(source.Directions.Select(Describe), loaded.Directions.Select(Describe));
        Assert.Equal(3, loaded.Directions.Count(direction => direction.FlipX));
    }

    [Fact]
    public void Writer_WritesTheMirrorOnlyWhenItIsSet()
    {
        var source = new DirectionalAnimation2dData { Name = "walk" };
        source.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = 0f, AnimationId = Front });
        source.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = 90f, AnimationId = Front, FlipX = true });

        var directions = (JArray)Serialize(source)["directions"]!;

        Assert.Null(directions[0]["flip_x"]);
        Assert.True(directions[1]["flip_x"]!.Value<bool>());
    }

    [Fact]
    public void Load_AcceptsTheSameAnimationOnTwoSides()
    {
        var loaded = LoadThroughManager(Json(Direction("90", Side), Direction("270", Side, "true")));

        Assert.Equal(new[] { false, true }, loaded.Directions.Select(direction => direction.FlipX));
    }

    [Fact]
    public void Load_RefusesAnEmptyList()
        => AssertRefused(Json(), "has no direction");

    [Fact]
    public void Load_RefusesAMissingList()
        => AssertRefused(new JObject { ["id"] = Guid.NewGuid(), ["name"] = "walk" }, "has no direction");

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e300")]
    public void Load_RefusesAnAngleThatIsNotFinite(string angle)
        => AssertRefused(Json(Direction("0", Front), Direction(angle, Side)), "direction 2", "is not a finite number");

    [Theory]
    [InlineData("0", "360")]
    [InlineData("-90", "270")]
    [InlineData("45", "765")]
    public void Load_RefusesTwoEqualAngles(string first, string second)
        => AssertRefused(Json(Direction(first, Front), Direction("10", Front), Direction(second, Side)), "directions 1", "and 3");

    [Fact]
    public void Load_RefusesAnAnimationMissingFromTheCatalog()
        => AssertRefused(Json(Direction("0", Front), Direction("90", Unknown)), "direction 2", Unknown.ToString());

    [Fact]
    public void Load_RefusesAnIdThatIsNotAnAnimation()
        => AssertRefused(Json(Direction("0", SpriteId)), "direction 1", SpriteId.ToString());

    [Theory]
    [InlineData("""{ "animation_id": "10000000-0000-0000-0000-000000000001" }""", "angle_degrees")]
    [InlineData("""{ "angle_degrees": "north", "animation_id": "10000000-0000-0000-0000-000000000001" }""", "angle_degrees")]
    [InlineData("""{ "angle_degrees": 0 }""", "animation_id")]
    [InlineData("""{ "angle_degrees": 0, "animation_id": "front" }""", "animation_id")]
    [InlineData("""{ "angle_degrees": 0, "animation_id": "10000000-0000-0000-0000-000000000001", "flip_x": 1 }""", "flip_x")]
    [InlineData("3", "not an object")]
    public void Load_RefusesAnUnreadableDirection(string direction, string expected)
        => AssertRefused(Json(direction), "direction 1", expected);

    [Fact]
    public void Extension_IsAnEngineAssetFormat()
        => Assert.True(AssetPreviewClassifier.IsEngineAssetExtension(Constants.FileNameExtensions.DirectionalAnimation2d));

    private void AssertRefused(JObject document, params string[] expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => LoadThroughManager(document));

        Assert.Contains("'walk'", exception.Message);
        foreach (var text in expected)
        {
            Assert.Contains(text, exception.Message);
        }
    }

    private DirectionalAnimation2dData LoadThroughManager(JObject document)
    {
        var id = document["id"]!.ToObject<Guid>();
        var fileName = "walk" + Constants.FileNameExtensions.DirectionalAnimation2d;
        File.WriteAllText(Path.Combine(_folder, fileName), document.ToString());

        var catalog = new Dictionary<Guid, AssetInfo>
        {
            [id] = new(id) { Name = "walk", FileName = fileName },
            [Front] = new(Front) { Name = "front", FileName = "front.anim2d" },
            [Side] = new(Side) { Name = "side", FileName = "side.anim2d" },
            [SpriteId] = new(SpriteId) { Name = "sprite", FileName = "sprite.sprite" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), _folder, assetId => catalog.GetValueOrDefault(assetId)!),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        return manager.LoadCopy<DirectionalAnimation2dData>(id);
    }

    private static JObject Serialize(DirectionalAnimation2dData data)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(data, out var root));
        return root;
    }

    private static JObject Json(params string[] directions)
        => JObject.Parse($$"""{ "id": "{{Guid.NewGuid()}}", "name": "walk", "directions": [ {{string.Join(",", directions)}} ] }""");

    private static string Direction(string angle, Guid animationId, string flipX = "false")
        => $$"""{ "angle_degrees": {{angle}}, "animation_id": "{{animationId}}", "flip_x": {{flipX}} }""";

    private static (float, Guid, bool) Describe(DirectionalAnimation2dDirection direction)
        => (direction.AngleDegrees, direction.AnimationId, direction.FlipX);
}
