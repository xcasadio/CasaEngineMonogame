using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.TileMap;

/// <summary>The collision overlay of the tile map editor shows the volume of a flipped tile where its body is.</summary>
public class TileMapEditorCollisionOverlayTests
{
    [Theory]
    [InlineData(TileCellFlags.None, 2, 3)]
    [InlineData(TileCellFlags.FlipHorizontal, 20, 3)]
    [InlineData(TileCellFlags.FlipVertical, 2, 24)]
    [InlineData(TileCellFlags.FlipHorizontal | TileCellFlags.FlipVertical, 20, 24)]
    [InlineData(TileCellFlags.FlipDiagonal, 2, 3)]
    public void TheRectangle_FollowsTheFlipsOfTheCell(TileCellFlags flags, int left, int top)
    {
        var rectangle = TileMapEditorPanel.GetCollisionRectangle(Shaped(new StaticTileData()), flags, 5, 1, 32, 32);

        Assert.Equal(new Rectangle(5 * 32 + left, 32 + top, 10, 5), rectangle);
    }

    [Fact]
    public void TheRectangleOfAnAutoTile_IgnoresTheFlips()
    {
        var rectangle = TileMapEditorPanel.GetCollisionRectangle(
            Shaped(new AutoTileData()), TileCellFlags.FlipHorizontal, 0, 0, 32, 32);

        Assert.Equal(new Rectangle(2, 3, 10, 5), rectangle);
    }

    private static TileData Shaped(TileData tileData)
    {
        tileData.CollisionShape = new Collision2d { LocalPosition = new Vector2(2f, 3f), Shape = new ShapeRectangle(10f, 5f) };
        return tileData;
    }
}
