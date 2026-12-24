using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The collision drawings show a turned rectangle where its body is. The corners are compared in order, from the authored
/// top left one, and at 30 degrees: a reversed sense, a forgotten flip or a lost angle moves them.
/// </summary>
public class CollisionDrawRotationTests
{
    // A 10 by 4 volume at (2, 3), turned 30 degrees clockwise around (7, 5), Y down.
    private static readonly Vector2[] Turned =
    {
        new(3.6699f, 0.7679f), new(12.3301f, 5.7679f), new(10.3301f, 9.2321f), new(1.6699f, 4.2321f),
    };

    [Fact]
    public void TheCorners_TurnClockwiseAroundTheCentre()
    {
        Span<Vector2> corners = stackalloc Vector2[4];

        Collision2d.GetRectangleCorners(2f, 3f, 10f, 4f, 30f, corners);

        AssertCorners(Turned, corners.ToArray());
    }

    [Fact]
    public void TheDebugDrawOfASprite_FollowsTheTurn()
    {
        var game = CreateGame();
        var renderer = new SpriteRendererComponent(game);
        var lines = new Line3dRendererComponent(game);
        typeof(SpriteRendererComponent).GetField("_line3dRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(renderer, lines);

        // Sprite at (100, 50), origin (1, 2), scaled by 2: x = 100 + (x - 1) * 2, y = 50 - (y - 2) * 2.
        typeof(SpriteRendererComponent).GetMethod("DrawCollision", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(renderer, new object[] { Volume(), new Vector2(100f, 50f), 0f, new Point(1, 2), new Vector2(2f, 2f) });

        var starts = Queued(lines, "Start").Select(start => (Vector3)start).Select(start => new Vector2(start.X, start.Y));
        AssertCorners(Turned.Select(c => new Vector2(100f + (c.X - 1f) * 2f, 50f - (c.Y - 2f) * 2f)).ToArray(), starts.ToArray());
    }

    [Fact]
    public void TheScreenSpaceDebugDraw_FollowsTheTurn()
    {
        var game = CreateGame();
        // DrawLine reads the scissor rectangle of the device, and nothing else of it.
        var device = (GraphicsDevice)RuntimeHelpers.GetUninitializedObject(typeof(GraphicsDevice));
        GC.SuppressFinalize(device);
        typeof(Game).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IGraphicsDeviceService))
            .SetValue(game, new DeviceService(device));
        var renderer = new Renderer2DComponent(game);

        renderer.DrawCollision(Volume(), new Vector2(100f, 50f), new Vector2(2f, 2f), 0f);

        AssertCorners(Turned.Select(c => new Vector2(100f, 50f) + c * 2f).ToArray(),
            Queued(renderer, "Start").Cast<Vector2>().ToArray());
    }

    [Fact]
    public void TheSpriteDocumentOverlay_FollowsTheTurn()
    {
        var context = DispatchProxy.Create<IUIDrawContext, StrokeRecorder>();
        var spriteData = new SpriteData { Origin = new Point(1, 2) };
        spriteData.CollisionShapes.Add(Volume());
        using var overlay = new EditorSpriteOverlayRenderer();

        // One pixel per unit and the focus at the middle of a 200 pixel view: a point of the sprite is at 100 + 2 (c - origin).
        overlay.Draw(context, new Rectangle(0, 0, 200, 200), Vector2.Zero, spriteData, Vector3.Zero, new Vector2(2f, 2f), 1f,
            showCollisions: true, showHotspot: false);

        AssertCorners(Turned.Select(c => new Vector2(100f + (c.X - 1f) * 2f, 100f + (c.Y - 2f) * 2f)).ToArray(),
            ((StrokeRecorder)(object)context).Starts.ToArray());
    }

    [Theory]
    // In the sixth cell of the second row of 32 pixel tiles. A flip mirrors the place; a single one reverses the turn too.
    [InlineData(TileCellFlags.None,
        3.6699f, 0.7679f, 12.3301f, 5.7679f, 10.3301f, 9.2321f, 1.6699f, 4.2321f)]
    [InlineData(TileCellFlags.FlipHorizontal,
        19.6699f, 5.7679f, 28.3301f, 0.7679f, 30.3301f, 4.2321f, 21.6699f, 9.2321f)]
    [InlineData(TileCellFlags.FlipVertical,
        1.6699f, 27.7679f, 10.3301f, 22.7679f, 12.3301f, 26.2321f, 3.6699f, 31.2321f)]
    [InlineData(TileCellFlags.FlipHorizontal | TileCellFlags.FlipVertical,
        21.6699f, 22.7679f, 30.3301f, 27.7679f, 28.3301f, 31.2321f, 19.6699f, 26.2321f)]
    public void TheEditorCollisionsOverlay_FollowsTheTurn(TileCellFlags flags, float x0, float y0, float x1, float y1,
        float x2, float y2, float x3, float y3)
    {
        var tile = new StaticTileData { CollisionShape = Volume() };
        Span<Vector2> corners = stackalloc Vector2[4];

        Assert.True(TileMapEditorPanel.TryGetTurnedCollisionCorners(tile, flags, 5, 1, 32, 32, corners));

        var cell = new Vector2(160f, 32f);
        AssertCorners(new[]
        {
            cell + new Vector2(x0, y0), cell + new Vector2(x1, y1), cell + new Vector2(x2, y2), cell + new Vector2(x3, y3),
        }, corners.ToArray());
    }

    private static Collision2d Volume() => new()
    {
        LocalPosition = new Vector2(2f, 3f), Rotation = 30f, Shape = new ShapeRectangle(10f, 4f),
    };

    private static CasaEngineGame CreateGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new GameComponentCollection());
        return game;
    }

    // The member of each line waiting in the _lines list of a renderer.
    private static object[] Queued(object renderer, string member)
    {
        var lines = (IList)renderer.GetType().GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
        return lines.Cast<object>()
            .Select(line => line.GetType().GetProperty(member)?.GetValue(line) ?? line.GetType().GetField(member)!.GetValue(line)!)
            .ToArray();
    }

    private static void AssertCorners(Vector2[] expected, Vector2[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.True(Vector2.Distance(expected[i], actual[i]) < 1e-3f, $"corner {i}: expected {expected[i]}, got {actual[i]}");
        }
    }

    public class StrokeRecorder : DispatchProxy
    {
        public List<Vector2> Starts { get; } = new();

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IUIDrawContext.StrokeLineSegment), targetMethod!.Name);
            Starts.Add((Vector2)args![1]!);
            return null;
        }
    }

    private sealed class DeviceService : IGraphicsDeviceService
    {
        public DeviceService(GraphicsDevice graphicsDevice)
        {
            GraphicsDevice = graphicsDevice;
        }

        public GraphicsDevice GraphicsDevice { get; }

#pragma warning disable CS0067
        public event EventHandler<EventArgs>? DeviceCreated;
        public event EventHandler<EventArgs>? DeviceDisposing;
        public event EventHandler<EventArgs>? DeviceReset;
        public event EventHandler<EventArgs>? DeviceResetting;
#pragma warning restore CS0067
    }
}
