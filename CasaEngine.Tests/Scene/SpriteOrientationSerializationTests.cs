using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The 'orientation_mode' (ADR-0391) and 'depth_offset' (ADR-0394) keys of the sprite components, in both directions.</summary>
public sealed class SpriteOrientationSerializationTests
{
    [Theory]
    [InlineData(SpriteOrientationMode.World)]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright)]
    public void The_Mode_Of_An_Animated_Sprite_Survives_A_Round_Trip(SpriteOrientationMode mode)
    {
        var node = Save(new AnimatedSpriteComponent { OrientationMode = mode });

        Assert.Equal(mode.ToString(), (string)node["root_component"]!["orientation_mode"]);
        Assert.Equal(mode, Load<AnimatedSpriteComponent>(node).OrientationMode);
    }

    [Theory]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright)]
    public void The_Mode_Of_A_Static_Sprite_Survives_A_Round_Trip(SpriteOrientationMode mode)
    {
        var node = Save(new StaticSpriteComponent { OrientationMode = mode });

        Assert.Equal(mode.ToString(), (string)node["root_component"]!["orientation_mode"]);
        Assert.Equal(mode, Load<StaticSpriteComponent>(node).OrientationMode);
    }

    [Fact]
    public void The_Default_Mode_Is_Not_Written_And_A_File_Without_The_Key_Loads_It()
    {
        var animated = Save(new AnimatedSpriteComponent());
        var fixedSprite = Save(new StaticSpriteComponent());

        Assert.Null(animated["root_component"]!["orientation_mode"]);
        Assert.Null(fixedSprite["root_component"]!["orientation_mode"]);
        Assert.Equal(SpriteOrientationMode.Planar, Load<AnimatedSpriteComponent>(animated).OrientationMode);
        Assert.Equal(SpriteOrientationMode.World, Load<StaticSpriteComponent>(fixedSprite).OrientationMode);
    }

    [Theory]
    [InlineData("\"Sideways\"")]
    [InlineData("\"facecamera\"")]
    [InlineData("2")]
    [InlineData("null")]
    public void An_Unknown_Mode_Fails_The_Load_And_Names_The_Key_And_The_Value(string json)
    {
        AssertRefused<AnimatedSpriteComponent>(Save(new AnimatedSpriteComponent()), json);
        AssertRefused<StaticSpriteComponent>(Save(new StaticSpriteComponent()), json);
    }

    [Fact]
    public void Planar_Fails_The_Load_Of_A_Static_Sprite_Only()
    {
        AssertRefused<StaticSpriteComponent>(Save(new StaticSpriteComponent()), "\"Planar\"");

        var animated = Save(new AnimatedSpriteComponent());
        animated["root_component"]!["orientation_mode"] = "Planar";
        Assert.Equal(SpriteOrientationMode.Planar, Load<AnimatedSpriteComponent>(animated).OrientationMode);
    }

    [Fact]
    public void A_Depth_Offset_Survives_A_Round_Trip()
    {
        var animated = Save(new AnimatedSpriteComponent { DepthOffset = 12.5f });
        var fixedSprite = Save(new StaticSpriteComponent { DepthOffset = 12.5f });

        Assert.Equal(12.5f, (float)animated["root_component"]!["depth_offset"]);
        Assert.Equal(12.5f, (float)fixedSprite["root_component"]!["depth_offset"]);
        Assert.Equal(12.5f, Load<AnimatedSpriteComponent>(animated).DepthOffset);
        Assert.Equal(12.5f, Load<StaticSpriteComponent>(fixedSprite).DepthOffset);
    }

    [Fact]
    public void A_File_Without_A_Depth_Offset_Loads_Zero_And_Is_Written_Back_The_Same()
    {
        var animated = Save(new AnimatedSpriteComponent());
        var fixedSprite = Save(new StaticSpriteComponent());

        Assert.Null(animated["root_component"]!["depth_offset"]);
        Assert.Null(fixedSprite["root_component"]!["depth_offset"]);
        Assert.Equal(0f, Load<AnimatedSpriteComponent>(animated).DepthOffset);
        Assert.Equal(0f, Load<StaticSpriteComponent>(fixedSprite).DepthOffset);
        Assert.True(JToken.DeepEquals(animated["root_component"], Save(Load<AnimatedSpriteComponent>(animated))["root_component"]));
        Assert.True(JToken.DeepEquals(fixedSprite["root_component"], Save(Load<StaticSpriteComponent>(fixedSprite))["root_component"]));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("\"3\"")]
    [InlineData("null")]
    [InlineData("\"NaN\"")]
    [InlineData("1E+300")]
    public void An_Invalid_Depth_Offset_Fails_The_Load_And_Names_The_Key_And_The_Value(string json)
    {
        AssertRefused<AnimatedSpriteComponent>(Save(new AnimatedSpriteComponent()), json, "depth_offset");
        AssertRefused<StaticSpriteComponent>(Save(new StaticSpriteComponent()), json, "depth_offset");
    }

    private static void AssertRefused<T>(JObject node, string json, string key = "orientation_mode")
        where T : SceneComponent
    {
        node["root_component"]![key] = JToken.Parse(json);

        var error = Assert.Throws<InvalidDataException>(() => Load<T>(node));
        Assert.Contains(key, error.Message);
        Assert.Contains(json, error.Message);
        Assert.Contains(typeof(T).Name, error.Message);
    }

    private static JObject Save(SceneComponent component)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = component }, node);
        return node;
    }

    private static T Load<T>(JObject node)
        where T : SceneComponent
    {
        var entity = new Entity();
        entity.Load(node);
        return Assert.IsType<T>(entity.RootComponent);
    }
}
