using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The collision drawings show a turned rectangle where its body is.</summary>
public class CollisionDrawRotationTests
{
    // A 10 by 4 volume at (2, 3), a quarter turn around (7, 5): x from 5 to 9, y from 0 to 10, Y down.
    private static readonly Vector2[] QuarterTurned = { new(9f, 0f), new(9f, 10f), new(5f, 10f), new(5f, 0f) };

    [Fact]
    public void TheCorners_TurnClockwiseAroundTheCentre()
    {
        Span<Vector2> corners = stackalloc Vector2[4];

        Collision2d.GetRectangleCorners(2f, 3f, 10f, 4f, 90f, corners);

        AssertCorners(QuarterTurned, corners.ToArray());
    }

    [Fact]
    public void TheDebugDrawOfASprite_FollowsTheTurn()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new GameComponentCollection());
        var renderer = new SpriteRendererComponent(game);
        var lines = new Line3dRendererComponent(game);
        typeof(SpriteRendererComponent).GetField("_line3dRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(renderer, lines);
        var volume = new Collision2d { LocalPosition = new Vector2(2f, 3f), Rotation = 90f, Shape = new ShapeRectangle(10f, 4f) };

        // Sprite at (100, 50), origin (1, 2), scaled by 2: x = 100 + (x - 1) * 2, y = 50 - (y - 2) * 2.
        typeof(SpriteRendererComponent).GetMethod("DrawCollision", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(renderer, new object[] { volume, new Vector2(100f, 50f), 0f, new Point(1, 2), new Vector2(2f, 2f) });

        var queued = (IList)typeof(Line3dRendererComponent).GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(lines)!;
        Assert.Equal(4, queued.Count);
        var starts = queued.Cast<object>()
            .Select(line => (Vector3)line.GetType().GetProperty("Start")!.GetValue(line)!)
            .Select(start => new Vector2(start.X, start.Y))
            .ToArray();
        AssertCorners(QuarterTurned.Select(c => new Vector2(100f + (c.X - 1f) * 2f, 50f - (c.Y - 2f) * 2f)).ToArray(), starts);
    }

    [Theory]
    // In the fifth cell of the second row of 32 pixel tiles; a flip mirrors the place, a single one the turn too.
    [InlineData(TileCellFlags.None, 90f, 2f, 3f)]
    [InlineData(TileCellFlags.FlipHorizontal, -90f, 20f, 3f)]
    [InlineData(TileCellFlags.FlipVertical, -90f, 2f, 25f)]
    [InlineData(TileCellFlags.FlipHorizontal | TileCellFlags.FlipVertical, 90f, 20f, 25f)]
    public void TheEditorCollisionsOverlay_FollowsTheTurn(TileCellFlags flags, float expectedDegrees, float left, float top)
    {
        var tile = new StaticTileData
        {
            CollisionShape = new Collision2d
            {
                LocalPosition = new Vector2(2f, 3f), Rotation = 90f, Shape = new ShapeRectangle(10f, 4f),
            },
        };
        Span<Vector2> corners = stackalloc Vector2[4];

        Assert.True(TileMapEditorPanel.TryGetTurnedCollisionCorners(tile, flags, 5, 1, 32, 32, corners));

        Span<Vector2> expected = stackalloc Vector2[4];
        Collision2d.GetRectangleCorners(5 * 32 + left, 32 + top, 10f, 4f, expectedDegrees, expected);
        AssertCorners(expected.ToArray(), corners.ToArray());
    }

    private static void AssertCorners(Vector2[] expected, Vector2[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        foreach (var corner in expected)
        {
            Assert.Contains(actual, point => Vector2.Distance(point, corner) < 1e-3f);
        }
    }
}
