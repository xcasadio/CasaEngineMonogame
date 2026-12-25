using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The circle the sprite editor draws is where the engine puts the body of the volume.</summary>
public class EditorSpriteOverlayCircleTests
{
    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(2f, 3f)]
    public void TheCentreOfACircle_IsTheCentreOfItsBody(float scaleX, float scaleY)
    {
        using var physicsWorld = new PhysicsWorld(useExternalViewManagement: true);
        var collision = new Collision2d { LocalPosition = new Vector2(9f, 6f), Shape = new ShapeCircle { Radius = 8 } };
        var origin = new Point(23, 35);
        var position = new Vector3(4f, -2f, 0f);
        using var body = SpriteCollisionHelper.CreateCollisionBody(
            collision, Vector3.One, Matrix.Identity, physicsWorld, new OverlayCollideable());

        SpriteCollisionHelper.UpdateBodyTransformation(
            position, Quaternion.Identity, new Vector3(scaleX, scaleY, 1f), body, collision, origin, Rectangle.Empty);
        Vector2 drawn = EditorSpriteOverlayRenderer.GetCircleCenter(
            position, new Vector2(scaleX, scaleY), origin, collision.LocalPosition, 8f);

        Assert.Equal(body.WorldTransform.Translation.X, drawn.X, 3);
        Assert.Equal(body.WorldTransform.Translation.Y, drawn.Y, 3);
    }

    private sealed class OverlayCollideable : ICollideableComponent
    {
        public Entity Owner { get; } = new();

        public PhysicsType PhysicsType => PhysicsType.Kinetic;

        public HashSet<Collision> Collisions { get; } = [];
    }
}
