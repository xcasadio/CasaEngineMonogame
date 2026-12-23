using CasaEngine.Core.Math.Geometry;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0403: the camera-facing mode of a static sprite in its data and its bounds: the optional key <c>billboard</c>, its
/// errors, the editor round trip and the copy, and a bounding box that holds the quad in any orientation.
/// </summary>
public sealed class StaticSpriteBillboardTests
{
    [Fact]
    public void AFileWithoutTheKey_LoadsWithoutTheMode_AndTheEditorDoesNotWriteItForNone()
    {
        var node = SaveEntity(new Entity { RootComponent = new StaticSpriteComponent() });
        Assert.Null(node["root_component"]!["billboard"]);

        var loaded = new Entity();
        loaded.Load(node);

        Assert.Equal(SpriteBillboardMode.None, Assert.IsType<StaticSpriteComponent>(loaded.RootComponent).Billboard);
    }

    [Fact]
    public void TheEditor_WritesFaceCamera_AndTheRuntimeAndACopy_ReadItBack()
    {
        var node = SaveEntity(new Entity { RootComponent = new StaticSpriteComponent { Billboard = SpriteBillboardMode.FaceCamera } });
        Assert.Equal("FaceCamera", (string?)node["root_component"]!["billboard"]);

        var loaded = new Entity();
        loaded.Load(node);
        var sprite = Assert.IsType<StaticSpriteComponent>(loaded.RootComponent);

        Assert.Equal(SpriteBillboardMode.FaceCamera, sprite.Billboard);
        Assert.Equal(SpriteBillboardMode.FaceCamera, sprite.Clone().Billboard);
    }

    [Theory]
    [InlineData("\"Facecamera\"")]
    [InlineData("\"Spherical\"")]
    [InlineData("\"1\"")]
    [InlineData("1")]
    [InlineData("true")]
    [InlineData("null")]
    public void AnUnknownValue_FailsTheLoad_NamingTheKeyAndTheValue(string value)
    {
        var node = SaveEntity(new Entity { RootComponent = new StaticSpriteComponent() });
        node["root_component"]!["billboard"] = JToken.Parse(value);

        var error = Assert.Throws<InvalidDataException>(() => new Entity().Load(node));

        Assert.Contains("StaticSpriteComponent", error.Message);
        Assert.Contains("'billboard'", error.Message);
        Assert.Contains(JToken.Parse(value).ToString(Newtonsoft.Json.Formatting.None), error.Message);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(24, 16)]
    [InlineData(48, 32)]
    [InlineData(-10, 50)]
    public void TheBoxOfTheMode_HoldsTheQuad_InAnyOrientation(int originX, int originY)
    {
        var data = new SpriteData { PositionInTexture = new Rectangle(8, 4, 48, 32), Origin = new Point(originX, originY) };
        var local = SpriteDataBoundsCalculator.CalculateLocalBounds(data);
        var world = Matrix.CreateScale(2f, 3f, 1f) * Matrix.CreateFromYawPitchRoll(0.6f, -0.3f, 0.25f) * Matrix.CreateTranslation(40f, -15f, 7f);

        var box = StaticSpriteComponent.GetFaceCameraBounds(local, in world);

        var random = new Random(1234);
        for (int index = 0; index < 500; index++)
        {
            var axis = Vector3.Normalize(new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f));
            var turned = Matrix.CreateScale(2f, 3f, 1f)
                * Matrix.CreateFromAxisAngle(axis, (float)(random.NextDouble() * MathF.Tau))
                * Matrix.CreateTranslation(world.Translation);
            foreach (var corner in local.GetCorners())
            {
                var point = Vector3.Transform(corner, turned);
                Assert.True(box.Contains(point) != ContainmentType.Disjoint, $"corner {point} outside {box}");
            }
        }
    }

    [Fact]
    public void TheComponent_GivesTheBoxOfTheMode_OnlyInTheMode()
    {
        var sprite = new StaticSpriteComponent
        {
            LocalPosition = new Vector3(5f, 6f, 7f),
            LocalScale = new Vector3(4f, 4f, 1f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2),
        };
        _ = new Entity { Name = "Unit", RootComponent = sprite };
        var plain = sprite.GetBoundingBox();

        sprite.Billboard = SpriteBillboardMode.FaceCamera;
        var facing = sprite.GetBoundingBox();

        var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
        var world = sprite.WorldMatrixWithScale;
        Assert.Equal(unit.Transform(world), plain);
        Assert.Equal(StaticSpriteComponent.GetFaceCameraBounds(unit, in world), facing);
        //  Turned a quarter turn about y, the plain box is one unit wide along x; the box of the mode holds the quad turned toward x.
        Assert.True(facing.Max.X - facing.Min.X > plain.Max.X - plain.Min.X);
    }

    private static JObject SaveEntity(Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return node;
    }
}
